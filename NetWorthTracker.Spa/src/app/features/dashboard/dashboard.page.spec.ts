import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { API_BASE_URL } from '../../app.config';
import { DashboardPageComponent } from './dashboard.page';

describe('Dashboard', () => {
  const api = 'https://api.example.test';

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: api },
      ],
    });
  });

  it('guides a new user to their first entry instead of presenting zero totals', () => {
    const fixture = TestBed.createComponent(DashboardPageComponent);
    TestBed.inject(HttpTestingController).expectOne(`${api}/data`).flush(null, {
      status: 204,
      statusText: 'No Content',
    });
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    expect(root.querySelector('a[href="/new-entry"]')).not.toBeNull();
    expect(root.textContent).not.toContain('PLN');
  });

  it('shows the financial date and signed PLN total rather than the edit timestamp', () => {
    const fixture = TestBed.createComponent(DashboardPageComponent);
    TestBed.inject(HttpTestingController).expectOne(`${api}/data`).flush({
      entryDate: '2025-01-01',
      updatedAt: '2026-02-02T20:00:00Z',
      assets: '0.01',
      liabilities: '0.10',
      netWorth: '-0.09',
    });
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    expect(root.textContent).toContain('As of 01.01.2025');
    expect(root.textContent).toContain('-0,09 PLN');
  });
});
