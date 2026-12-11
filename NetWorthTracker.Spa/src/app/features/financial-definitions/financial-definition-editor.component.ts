import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { TranslatePipe } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import {
  DUPLICATE_NAME_ERROR_CODE,
  FINANCIAL_DEFINITION_LIMITS,
  FinancialDefinition,
  FinancialDefinitionKind,
} from '../../core/data/financial-definition.models';
import { FinancialDefinitionsService } from '../../core/data/financial-definitions.service';
import { getValidationMessage } from '../../shared/forms/form-validation.utils';

export interface FinancialDefinitionEditorData {
  readonly kind: FinancialDefinitionKind;
  readonly definition?: FinancialDefinition;
}

const nameValidator: ValidatorFn = (control) => {
  const name: unknown = control.value;
  if (typeof name !== 'string' || !name.trim()) {
    return { required: true };
  }
  return name.trim().length > FINANCIAL_DEFINITION_LIMITS.nameMaxLength ? { maxlength: true } : null;
};

const nameMessages = [
  { error: 'required', translationKey: 'financialDefinitions.errors.nameRequired' },
  { error: 'maxlength', translationKey: 'financialDefinitions.errors.nameTooLong' },
  { error: 'duplicate', translationKey: 'financialDefinitions.errors.duplicate' },
];

function isDuplicateNameError(error: unknown): boolean {
  if (!(error instanceof HttpErrorResponse) || error.status !== 400) {
    return false;
  }

  const body: unknown = error.error;
  return (
    typeof body === 'object' &&
    body !== null &&
    'code' in body &&
    body.code === DUPLICATE_NAME_ERROR_CODE
  );
}

@Component({
  selector: 'app-financial-definition-editor',
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    ReactiveFormsModule,
    TranslatePipe,
  ],
  templateUrl: './financial-definition-editor.component.html',
  styles: `
    mat-form-field {
      width: 100%;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FinancialDefinitionEditorComponent {
  private readonly data = inject<FinancialDefinitionEditorData>(MAT_DIALOG_DATA);
  private readonly dialogRef =
    inject<MatDialogRef<FinancialDefinitionEditorComponent, FinancialDefinition>>(MatDialogRef);
  private readonly service = inject(FinancialDefinitionsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly nameInput = viewChild.required<unknown, ElementRef<HTMLInputElement>>(
    'nameInput',
    {
      read: ElementRef,
    },
  );
  private readonly notesInput = viewChild.required<unknown, ElementRef<HTMLTextAreaElement>>(
    'notesInput',
    {
      read: ElementRef,
    },
  );

  protected readonly titleKey = `financialDefinitions.${this.data.kind}.${this.data.definition ? 'edit' : 'add'}`;
  protected readonly saving = signal(false);
  protected readonly saveFailed = signal(false);
  protected readonly limits = FINANCIAL_DEFINITION_LIMITS;
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: [this.data.definition?.name ?? '', nameValidator],
    notes: [
      this.data.definition?.notes ?? '',
      Validators.maxLength(FINANCIAL_DEFINITION_LIMITS.notesMaxLength),
    ],
  });

  protected get nameError(): string {
    return getValidationMessage(this.form.controls.name, nameMessages);
  }

  protected save(): void {
    if (this.saving()) {
      return;
    }

    this.saveFailed.set(false);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      const invalidField = this.form.controls.name.invalid ? this.nameInput() : this.notesInput();
      invalidField.nativeElement.focus();
      return;
    }

    const { name, notes } = this.form.getRawValue();
    const details = { name: name.trim(), notes: notes.trim() ? notes : null };
    const request = this.data.definition
      ? this.service.update(this.data.definition.id, details)
      : this.service.create(this.data.kind, details);

    this.saving.set(true);
    this.dialogRef.disableClose = true;
    request
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => {
          this.saving.set(false);
          this.dialogRef.disableClose = false;
        }),
      )
      .subscribe({
        next: (definition) => this.dialogRef.close(definition),
        error: (error: unknown) => {
          if (isDuplicateNameError(error)) {
            this.form.controls.name.setErrors({ duplicate: true });
            this.form.controls.name.markAsTouched();
            this.nameInput().nativeElement.focus();
          } else {
            this.saveFailed.set(true);
          }
        },
      });
  }
}
