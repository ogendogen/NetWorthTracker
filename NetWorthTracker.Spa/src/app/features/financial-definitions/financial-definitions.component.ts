import { DOCUMENT } from '@angular/common';
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  input,
  OnInit,
  signal,
  TemplateRef,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { TranslatePipe } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import {
  DeletionImpact,
  FinancialDefinition,
  FinancialDefinitionKind,
} from '../../core/data/financial-definition.models';
import { FinancialDefinitionsService } from '../../core/data/financial-definitions.service';
import {
  FinancialDefinitionEditorComponent,
  FinancialDefinitionEditorData,
} from './financial-definition-editor.component';

@Component({
  selector: 'app-financial-definitions',
  imports: [MatButtonModule, MatDialogModule, TranslatePipe],
  templateUrl: './financial-definitions.component.html',
  styleUrl: './financial-definitions.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FinancialDefinitionsComponent implements OnInit {
  private readonly service = inject(FinancialDefinitionsService);
  private readonly dialog = inject(MatDialog);
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly addButton = viewChild.required<unknown, ElementRef<HTMLButtonElement>>(
    'addButton',
    {
      read: ElementRef,
    },
  );
  private readonly archiveConfirmation =
    viewChild.required<TemplateRef<unknown>>('archiveConfirmation');
  private readonly deleteConfirmation =
    viewChild.required<TemplateRef<unknown>>('deleteConfirmation');
  private readonly definitions = signal<readonly FinancialDefinition[]>([]);

  readonly kind = input.required<FinancialDefinitionKind>();

  protected readonly translationPrefix = computed(() => `financialDefinitions.${this.kind()}`);
  protected readonly showArchived = signal(false);
  protected readonly sortedDefinitions = computed(() =>
    this.definitions()
      .filter((item) => this.showArchived() || !item.isArchived)
      .sort((first, second) =>
        first.name.localeCompare(second.name, undefined, { sensitivity: 'base' }),
      ),
  );
  protected readonly loading = signal(true);
  protected readonly loadFailed = signal(false);
  protected readonly deleteFailed = signal(false);
  protected readonly deleting = signal(false);
  protected readonly status = signal('');

  ngOnInit(): void {
    this.loadDefinitions();
  }

  protected loadDefinitions(): void {
    this.loading.set(true);
    this.loadFailed.set(false);
    this.service
      .list(this.kind(), true)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.loading.set(false)),
      )
      .subscribe({
        next: (definitions) => this.definitions.set(definitions),
        error: () => this.loadFailed.set(true),
      });
  }

  protected openEditor(definition?: FinancialDefinition): void {
    if (this.deleting()) {
      return;
    }

    this.clearFeedback();
    const trigger = this.document.activeElement;
    this.dialog
      .open<FinancialDefinitionEditorComponent, FinancialDefinitionEditorData, FinancialDefinition>(
        FinancialDefinitionEditorComponent,
        { data: { kind: this.kind(), definition }, width: '28rem', ariaModal: true },
      )
      .afterClosed()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((saved) => {
        if (saved) {
          this.definitions.update((items) => [
            ...items.filter((item) => item.id !== saved.id),
            saved,
          ]);
          this.status.set('financialDefinitions.saved');
          if (definition && trigger instanceof HTMLButtonElement) {
            // Moving a renamed row can drop the focus restored by the dialog.
            afterNextRender(
              () => {
                if (this.document.activeElement === this.document.body && trigger.isConnected) {
                  trigger.focus();
                }
              },
              { injector: this.injector },
            );
          }
        }
      });
  }

  protected toggleArchived(definition: FinancialDefinition, row: HTMLElement): void {
    if (this.deleting()) {
      return;
    }

    this.dialog
      .open<unknown, FinancialDefinition, boolean>(this.archiveConfirmation(), {
        data: definition,
        role: 'alertdialog',
        ariaModal: true,
        ariaDescribedBy: 'archive-definition-message',
      })
      .afterClosed()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((confirmed) => {
        if (confirmed === true) {
          this.changeArchived(definition, row);
        }
      });
  }

  protected confirmDelete(definition: FinancialDefinition, row: HTMLElement): void {
    if (this.deleting()) {
      return;
    }
    this.clearFeedback();
    this.deleting.set(true);
    this.service
      .deletionImpact(definition.id)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.deleting.set(false)),
      )
      .subscribe({
        next: (impact) => this.openDeleteConfirmation(definition, row, impact),
        error: () => this.deleteFailed.set(true),
      });
  }

  private openDeleteConfirmation(
    definition: FinancialDefinition,
    row: HTMLElement,
    impact: DeletionImpact,
  ): void {
    this.dialog
      .open<unknown, FinancialDefinition & DeletionImpact, 'delete' | 'archive'>(
        this.deleteConfirmation(),
        {
          data: { ...definition, ...impact },
          role: 'alertdialog',
          ariaModal: true,
          ariaDescribedBy: 'delete-definition-message',
        },
      )
      .afterClosed()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((action) => {
        if (action === 'delete') {
          this.deleteDefinition(definition, row, impact.confirmation);
        } else if (action === 'archive') {
          this.changeArchived(definition, row);
        }
      });
  }

  private changeArchived(definition: FinancialDefinition, row: HTMLElement): void {
    const archived = !definition.isArchived;
    this.clearFeedback();
    this.deleting.set(true);
    this.service
      .setArchived(definition.id, archived)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.deleting.set(false)),
      )
      .subscribe({
        next: () => {
          if (archived && !this.showArchived() && row.contains(this.document.activeElement)) {
            this.addButton().nativeElement.focus();
          }
          this.definitions.update((items) =>
            items.map((item) =>
              item.id === definition.id ? { ...item, isArchived: archived } : item,
            ),
          );
          this.status.set(
            archived ? 'financialDefinitions.archived' : 'financialDefinitions.restored',
          );
        },
        error: () => this.deleteFailed.set(true),
      });
  }

  private deleteDefinition(
    definition: FinancialDefinition,
    row: HTMLElement,
    confirmation: string,
  ): void {
    this.deleting.set(true);
    this.service
      .remove(definition.id, confirmation)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.deleting.set(false)),
      )
      .subscribe({
        next: () => {
          if (row.contains(this.document.activeElement)) {
            this.addButton().nativeElement.focus();
          }
          this.definitions.update((items) => items.filter((item) => item.id !== definition.id));
          this.status.set('financialDefinitions.deleted');
        },
        error: () => this.deleteFailed.set(true),
      });
  }

  private clearFeedback(): void {
    this.deleteFailed.set(false);
    this.status.set('');
  }
}
