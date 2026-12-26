import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import {
  FormControl,
  FormGroup,
  FormRecord,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  catchError,
  finalize,
  map,
  Observable,
  of,
  startWith,
  Subscription,
  switchMap,
} from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { EntriesService } from '../../core/data/entries.service';
import { FinancialDefinitionsService } from '../../core/data/financial-definitions.service';
import { FinancialDefinition } from '../../core/data/financial-definition.models';
import { Entry } from '../../core/data/net-worth.models';
import { amountPattern, grosz, PlnPipe } from '../../shared/pln';

type Item = Pick<FinancialDefinition, 'id' | 'name' | 'kind'>;

export function warsawDate(now: Date): string {
  return new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Warsaw' }).format(now);
}

@Component({
  selector: 'app-new-entry-page',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, PlnPipe, DatePipe, TranslatePipe],
  templateUrl: './new-entry.page.html',
  styleUrl: './new-entry.page.scss',
  host: {
    '(window:beforeunload)': 'warnOnClose($event)',
    '(window:focus)': 'refreshToday()',
  },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NewEntryPageComponent {
  private readonly entries = inject(EntriesService);
  private readonly auth = inject(AuthService);
  private readonly definitions = inject(FinancialDefinitionsService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private readonly translate = inject(TranslateService);
  private readonly items = signal<readonly Item[]>([]);
  private loadRequest?: Subscription;
  protected readonly entry = signal<Entry | null>(null);
  protected readonly today = signal(warsawDate(new Date()));
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected readonly existingId = signal<number | null>(null);
  protected readonly date = new FormControl(this.today(), {
    nonNullable: true,
    validators: Validators.required,
  });
  protected readonly form = new FormGroup({
    entryDate: this.date,
    balances: new FormRecord<FormControl<string>>({}),
  });
  private readonly formValue = toSignal(this.form.valueChanges, {
    initialValue: this.form.getRawValue(),
  });
  protected readonly invalidDate = computed(() => {
    const date = this.formValue().entryDate;
    return !date || date > this.today();
  });
  protected readonly groups = computed(() => {
    const balances = this.formValue().balances;
    return (['asset', 'liability'] as const).map((kind) => {
      const items = this.items().filter((item) => item.kind === kind);
      let total = 0n;
      for (const item of items) {
        const value = balances?.[item.id];
        if (!value || !amountPattern.test(value)) {
          return { kind, items, total: null };
        }
        total += grosz(value);
      }
      return { kind, items, total };
    });
  });
  protected readonly netWorth = computed(() => {
    const [assets, debts] = this.groups();
    return assets.total === null || debts.total === null ? null : assets.total - debts.total;
  });
  protected readonly previous = toSignal(
    this.date.valueChanges.pipe(
      switchMap((date) =>
        !this.entry()?.values.length && date && date <= this.today()
          ? this.entries.previous(date).pipe(
              catchError(() => of('failed' as const)),
              startWith(null),
            )
          : of(null),
      ),
    ),
  );
  protected readonly copyable = computed(() => {
    const previous = this.previous();
    if (!previous || previous === 'failed') {
      return [];
    }
    const ids = new Set(this.items().map((item) => item.id));
    return previous.values.filter((value) => ids.has(value.definitionId));
  });

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe(() => this.load());
  }

  canLeave(): boolean {
    return (
      !this.auth.isAuthenticated() ||
      (!this.saving() &&
        (!this.form.dirty || window.confirm(this.translate.instant('entries.discard'))))
    );
  }

  protected warnOnClose(event: BeforeUnloadEvent): void {
    if (this.form.dirty) {
      event.preventDefault();
    }
  }

  protected refreshToday(): void {
    this.today.set(warsawDate(new Date()));
  }

  protected load(preserve = false): void {
    this.loadRequest?.unsubscribe();
    const id = this.route.snapshot.paramMap.get('edit');
    const draft = preserve ? this.form.getRawValue() : null;
    this.loading.set(true);
    this.error.set('');
    this.existingId.set(null);
    const source: Observable<Entry | null> = id === null ? of(null) : this.entries.get(Number(id));
    this.loadRequest = source
      .pipe(
        switchMap((entry) => {
          if (entry?.values.length) {
            const items = entry.values.map((v) => ({
              id: v.definitionId,
              name: v.name,
              kind: v.kind,
            }));
            return of({ entry, items });
          }
          return this.definitions.all().pipe(map((items) => ({ entry, items })));
        }),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.loading.set(false)),
      )
      .subscribe({
        next: ({ entry, items }) => {
          this.entry.set(entry);
          this.items.set(items);
          const controls = new FormRecord<FormControl<string>>({});
          const recorded = new Map(
            entry?.values.map((value) => [value.definitionId, value.amount]),
          );
          for (const item of items) {
            controls.addControl(
              String(item.id),
              new FormControl(draft?.balances[item.id] ?? recorded.get(item.id) ?? '', {
                nonNullable: true,
                validators: [Validators.required, Validators.pattern(amountPattern)],
              }),
              { emitEvent: false },
            );
          }
          this.form.setControl('balances', controls);
          this.date.setValue(draft?.entryDate ?? entry?.entryDate ?? this.today());
          if (!draft) {
            this.form.markAsPristine();
          }
        },
        error: () => this.error.set('load'),
      });
  }

  protected copyPrevious(): void {
    const matching = this.copyable();
    if (matching.length === 0) {
      return;
    }
    const controls = this.form.controls.balances.controls;
    if (
      matching.some((value) => controls[value.definitionId].value !== '') &&
      !window.confirm(this.translate.instant('entries.overwrite'))
    ) {
      return;
    }
    this.form.controls.balances.patchValue(
      Object.fromEntries(matching.map((value) => [value.definitionId, value.amount])),
    );
    this.form.markAsDirty();
  }

  protected save(): void {
    this.refreshToday();
    if (this.saving() || this.form.invalid || this.invalidDate() || !this.items().length) {
      return;
    }
    const entry = this.entry();
    const { entryDate, balances } = this.form.getRawValue();
    const values = this.items().map((item) => ({
      definitionId: item.id,
      amount: balances[item.id].replace(',', '.'),
    }));
    this.saving.set(true);
    this.error.set('');
    this.existingId.set(null);
    this.entries
      .save(entry?.id, { entryDate, values, version: entry?.version })
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.saving.set(false)),
      )
      .subscribe({
        next: (saved) => {
          this.form.markAsPristine();
          this.saving.set(false);
          void this.router.navigate(['/history'], {
            queryParams: { saved: saved.id, to: saved.entryDate },
          });
        },
        error: (response: unknown) => {
          const problem = response instanceof HttpErrorResponse ? response.error : null;
          if (problem?.code === 'duplicate_entry_date' && typeof problem.existingId === 'number') {
            this.existingId.set(problem.existingId);
            this.error.set('duplicate');
          } else if (problem?.code === 'definitions_changed') {
            this.error.set('definitions');
          } else if (problem?.code === 'entry_modified') {
            this.error.set('modified');
          } else {
            this.error.set('save');
          }
        },
      });
  }
}
