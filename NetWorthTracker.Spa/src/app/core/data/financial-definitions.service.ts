import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../app.config';
import {
  FinancialDefinition,
  FinancialDefinitionDetails,
  FinancialDefinitionKind,
} from './financial-definition.models';

@Injectable({ providedIn: 'root' })
export class FinancialDefinitionsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${inject(API_BASE_URL)}/financial-definitions`;

  list(kind: FinancialDefinitionKind): Observable<readonly FinancialDefinition[]> {
    return this.http.get<readonly FinancialDefinition[]>(this.url, { params: { kind } });
  }

  create(
    kind: FinancialDefinitionKind,
    details: FinancialDefinitionDetails,
  ): Observable<FinancialDefinition> {
    return this.http.post<FinancialDefinition>(this.url, { ...details, kind });
  }

  update(id: string, details: FinancialDefinitionDetails): Observable<FinancialDefinition> {
    return this.http.put<FinancialDefinition>(`${this.url}/${id}`, details);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }
}
