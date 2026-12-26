import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { API_BASE_URL } from '../../app.config';
import { Entry, EntryPage, EntryRequest } from './net-worth.models';

@Injectable({ providedIn: 'root' })
export class EntriesService {
  private readonly http = inject(HttpClient);
  private readonly url = `${inject(API_BASE_URL)}/net-worth-entries`;

  history(page: number, from: string, to: string, definitionId: string) {
    return this.http.get<EntryPage>(this.url, {
      params: {
        page,
        ...(from && { from }),
        ...(to && { to }),
        ...(definitionId && { definitionId }),
      },
    });
  }

  get(id: number) {
    return this.http.get<Entry>(`${this.url}/${id}`);
  }

  previous(date: string) {
    return this.http.get<Entry | null>(`${this.url}/previous`, { params: { date } });
  }

  save(id: number | undefined, request: EntryRequest) {
    return id === undefined
      ? this.http.post<Entry>(this.url, request)
      : this.http.put<Entry>(`${this.url}/${id}`, request);
  }

  remove(id: number, version: string) {
    return this.http.delete<void>(`${this.url}/${id}`, { params: { version } });
  }
}
