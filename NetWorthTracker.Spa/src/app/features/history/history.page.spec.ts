import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideTranslateService, TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import translations from '../../../../public/i18n/en.json';
import { API_BASE_URL } from '../../app.config';
import { HistoryPageComponent } from './history.page';

describe('History', () => {
  const api = 'https://api.example.test';
  const entries = `${api}/net-worth-entries`;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideTranslateService({ lang: 'en' }),
        { provide: API_BASE_URL, useValue: api },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', translations);
    await firstValueFrom(translate.use('en'));
  });

  afterEach(() => http.verify());

  it('tracks an archived item without turning missing amounts into zeros', () => {
    const fixture = TestBed.createComponent(HistoryPageComponent);
    const root: HTMLElement = fixture.nativeElement;
    const row = {
      id: 1,
      entryDate: '2025-04-01',
      assets: '0',
      liabilities: '1.50',
      netWorth: '-1.50',
    };
    const loadDefinitions = () => {
      http
        .expectOne(`${api}/financial-definitions?kind=asset&includeArchived=true`)
        .flush([{ id: 9, kind: 'asset', name: 'Gold', isArchived: true }]);
      http.expectOne(`${api}/financial-definitions?kind=liability&includeArchived=true`).flush([]);
    };
    fixture.detectChanges();
    loadDefinitions();
    http.expectOne(`${entries}?page=1`).flush({ entries: [row], hasMore: false });
    fixture.detectChanges();
    expect(root.querySelector('tbody')?.textContent).toContain('-1,50 PLN');
    const select = root.querySelector('select')!;
    expect(select.textContent).toContain('Gold (archived)');
    select.value = '9';
    select.dispatchEvent(new Event('change'));
    root.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    loadDefinitions();
    http.expectOne(`${entries}?page=1&definitionId=9`).flush({
      entries: [
        { ...row, amount: '0.00' },
        { ...row, id: 2, entryDate: '2025-03-01', amount: null },
      ],
      hasMore: false,
    });
    fixture.detectChanges();
    const rows = root.querySelectorAll('tbody tr');
    expect(rows[0].textContent).toContain('0,00 PLN');
    expect(rows[1].textContent).toContain('No data');
  });
});
