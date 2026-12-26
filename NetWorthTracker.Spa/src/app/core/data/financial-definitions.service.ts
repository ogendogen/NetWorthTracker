import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { forkJoin, map, Observable } from 'rxjs';
import { API_BASE_URL } from '../../app.config';
import {
  DeletionImpact,
  FinancialDefinition,
  FinancialDefinitionDetails,
  FinancialDefinitionKind,
} from './financial-definition.models';

@Injectable({ providedIn: 'root' })
export class FinancialDefinitionsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${inject(API_BASE_URL)}/financial-definitions`;

  list(
    kind: FinancialDefinitionKind,
    includeArchived = false,
  ): Observable<readonly FinancialDefinition[]> {
    const params = { kind, ...(includeArchived && { includeArchived }) };
    return this.http.get<readonly FinancialDefinition[]>(this.url, { params });
  }

  all(includeArchived = false) {
    return forkJoin([
      this.list('asset', includeArchived),
      this.list('liability', includeArchived),
    ]).pipe(map(([assets, liabilities]) => [...assets, ...liabilities]));
  }

  create(
    kind: FinancialDefinitionKind,
    details: FinancialDefinitionDetails,
  ): Observable<FinancialDefinition> {
    return this.http.post<FinancialDefinition>(this.url, { ...details, kind });
  }

  update(id: number, details: FinancialDefinitionDetails): Observable<FinancialDefinition> {
    return this.http.put<FinancialDefinition>(`${this.url}/${id}`, details);
  }

  setArchived(id: number, archived: boolean): Observable<void> {
    return this.http.post<void>(`${this.url}/${id}/${archived ? 'archive' : 'restore'}`, null);
  }

  deletionImpact(id: number): Observable<DeletionImpact> {
    return this.http.get<DeletionImpact>(`${this.url}/${id}/deletion-impact`);
  }

  remove(id: number, confirmation: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`, { params: { confirmation } });
  }
}
