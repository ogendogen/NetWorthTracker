import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter, Router } from '@angular/router';
import { provideTranslateService, TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import translations from '../../../../public/i18n/en.json';
import { API_BASE_URL } from '../../app.config';
import { AuthService } from '../../core/auth/auth.service';
import { NewEntryPageComponent, warsawDate } from './new-entry.page';

describe('Entry editor', () => {
  const api = 'https://api.example.test';
  const url = `${api}/net-worth-entries`;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideTranslateService({ lang: 'en' }),
        { provide: API_BASE_URL, useValue: api },
        { provide: AuthService, useValue: { isAuthenticated: () => true } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', translations);
    await firstValueFrom(translate.use('en'));
  });

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  function openNewEntry() {
    const fixture = TestBed.createComponent(NewEntryPageComponent);
    const root: HTMLElement = fixture.nativeElement;
    fixture.detectChanges();
    http
      .expectOne(`${api}/financial-definitions?kind=asset`)
      .flush([{ id: 1, kind: 'asset', name: 'Cash' }]);
    http
      .expectOne(`${api}/financial-definitions?kind=liability`)
      .flush([{ id: 2, kind: 'liability', name: 'Debt' }]);
    http.expectOne(`${url}/previous?date=${warsawDate(new Date())}`).flush({
      entryDate: '2024-01-01',
      values: [
        { definitionId: 1, amount: '0.10' },
        { definitionId: 3, amount: '100.00' },
      ],
    });
    fixture.detectChanges();
    const [cash, debt] = root.querySelectorAll<HTMLInputElement>('input[type="text"]');
    const save = root.querySelector<HTMLButtonElement>('button[type="submit"]')!;
    const copy = root.querySelector<HTMLButtonElement>('button[type="button"]')!;
    return { fixture, root, cash, debt, save, copy };
  }

  function enter(control: HTMLInputElement, value: string) {
    control.value = value;
    control.dispatchEvent(new Event('input', { bubbles: true }));
  }

  it('copies only matching IDs, requires explicit balances and retains exact grosz on save', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const { fixture, root, cash, debt, save, copy } = openNewEntry();
    expect(save.disabled).toBe(true);
    copy.click();
    fixture.detectChanges();
    expect(cash.value).toBe('0.10');
    expect(debt.value).toBe('');
    expect(save.disabled).toBe(true);
    enter(debt, '0.001');
    fixture.detectChanges();
    expect(save.disabled).toBe(true);
    enter(debt, '0,30');
    fixture.detectChanges();
    expect(root.querySelector('.summary')?.textContent).toContain('-0,20 PLN');
    save.click();
    const post = http.expectOne({ method: 'POST', url });
    expect(post.request.body.values).toEqual([
      { definitionId: 1, amount: '0.10' },
      { definitionId: 2, amount: '0.30' },
    ]);
    post.flush({ id: 5, entryDate: '2025-04-01' });
    expect(navigate).toHaveBeenCalledWith(['/history'], {
      queryParams: { saved: 5, to: '2025-04-01' },
    });
  });

  it('preserves edits after a failed save and lets the user decline overwriting them', () => {
    const { fixture, cash, debt, save, copy } = openNewEntry();
    enter(cash, '9007199254740993.25');
    enter(debt, '0');
    fixture.detectChanges();
    save.click();
    http.expectOne(url).flush({}, { status: 500, statusText: 'Error' });
    fixture.detectChanges();
    vi.spyOn(window, 'confirm').mockReturnValue(false);
    copy.click();
    expect(cash.value).toBe('9007199254740993.25');
    expect(fixture.componentInstance.canLeave()).toBe(false);
  });

  it('edits only the original definitions and sends the version it read', () => {
    vi.spyOn(TestBed.inject(ActivatedRoute).snapshot.paramMap, 'get').mockReturnValue('12');
    const fixture = TestBed.createComponent(NewEntryPageComponent);
    const root: HTMLElement = fixture.nativeElement;
    fixture.detectChanges();
    http.expectOne(`${url}/12`).flush({
      id: 12,
      entryDate: '2025-01-01',
      version: 'original',
      values: [{ definitionId: 4, kind: 'asset', name: 'Archived', amount: '1.00' }],
    });
    fixture.detectChanges();
    enter(root.querySelector<HTMLInputElement>('input[type="text"]')!, '0');
    root.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const put = http.expectOne({ method: 'PUT', url: `${url}/12` });
    expect(put.request.body).toEqual({
      entryDate: '2025-01-01',
      version: 'original',
      values: [{ definitionId: 4, amount: '0' }],
    });
    put.flush({ code: 'entry_modified' }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();
    expect(root.textContent).toContain('changed elsewhere');
  });

  it('uses Warsaw midnight in both winter and summer', () => {
    expect(warsawDate(new Date('2025-01-01T22:59:59Z'))).toBe('2025-01-01');
    expect(warsawDate(new Date('2025-07-01T22:00:00Z'))).toBe('2025-07-02');
  });
});
