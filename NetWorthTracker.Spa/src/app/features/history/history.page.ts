import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  signal,
  TemplateRef,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { finalize, forkJoin } from 'rxjs';
import { EntriesService } from '../../core/data/entries.service';
import { FinancialDefinition } from '../../core/data/financial-definition.models';
import { FinancialDefinitionsService } from '../../core/data/financial-definitions.service';
import { EntryPage, NetWorthSummary } from '../../core/data/net-worth.models';
import { PlnPipe } from '../../shared/pln';

@Component({
  selector: 'app-history-page',
  imports: [
    DatePipe,
    MatButtonModule,
    MatDialogModule,
    RouterLink,
    ReactiveFormsModule,
    PlnPipe,
    TranslatePipe,
  ],
  templateUrl: './history.page.html',
  styleUrl: './history.page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HistoryPageComponent {
  private readonly entries = inject(EntriesService);
  private readonly definitions = inject(FinancialDefinitionsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly dialog = inject(MatDialog);
  private readonly details = viewChild.required<TemplateRef<unknown>>('details');
  private readonly translate = inject(TranslateService);
  private readonly params = inject(ActivatedRoute).snapshot.queryParamMap;
  protected readonly savedId = Number(this.params.get('saved'));
  protected readonly filters = inject(NonNullableFormBuilder).group({
    from: '',
    to: this.params.get('to') ?? '',
    definitionId: '',
  });
  private applied = this.filters.getRawValue();
  protected readonly selected = signal<FinancialDefinition | undefined>(undefined);
  protected readonly items = signal<readonly FinancialDefinition[]>([]);
  protected readonly history = signal<EntryPage | null>(null);
  protected readonly page = signal(1);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly deleted = signal(false);

  constructor() {
    this.load(1);
  }

  protected apply(): void {
    const filters = this.filters.getRawValue();
    if (filters.from && filters.to && filters.from > filters.to) {
      this.error.set('range');
      return;
    }
    this.applied = filters;
    this.load(1);
  }

  protected load(page: number): void {
    this.busy.set(true);
    this.error.set('');
    const { from, to, definitionId } = this.applied;
    forkJoin({
      items: this.definitions.all(true),
      history: this.entries.history(page, from, to, definitionId),
    })
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: ({ items, history }) => {
          this.items.set(items);
          this.selected.set(items.find((item) => String(item.id) === definitionId));
          this.page.set(page);
          this.history.set(history);
        },
        error: () => this.error.set('load'),
      });
  }

  protected show(id: number): void {
    this.busy.set(true);
    this.error.set('');
    this.entries
      .get(id)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (entry) =>
          this.dialog.open(this.details(), { data: entry, width: '36rem', ariaModal: true }),
        error: () => this.error.set('load'),
      });
  }

  protected remove(entry: NetWorthSummary): void {
    if (
      !window.confirm(this.translate.instant('entries.deletePrompt', { date: entry.entryDate }))
    ) {
      return;
    }
    this.busy.set(true);
    this.error.set('');
    this.entries
      .remove(entry.id, entry.version)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.deleted.set(true);
          const lastRow = this.history()?.entries.length === 1;
          this.history.set(null);
          this.load(lastRow && this.page() > 1 ? this.page() - 1 : this.page());
        },
        error: () => {
          this.busy.set(false);
          this.error.set('delete');
        },
      });
  }
}
