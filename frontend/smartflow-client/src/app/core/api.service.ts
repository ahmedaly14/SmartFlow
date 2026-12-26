import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { environment } from '../../environments/environment';
import { ListQuery, Paged } from './models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiUrl;

  list<T = any>(path: string, query: Partial<ListQuery> & Record<string, unknown> = {}) {
    let params = new HttpParams();
    for (const [k, v] of Object.entries(query)) {
      if (v !== undefined && v !== null && v !== '') params = params.set(k, String(v));
    }
    return this.http.get<Paged<T>>(`${this.base}/${path}`, { params });
  }
  get<T = any>(path: string, query: Record<string, unknown> = {}) {
    let params = new HttpParams();
    for (const [k, v] of Object.entries(query)) if (v !== undefined && v !== null && v !== '') params = params.set(k, String(v));
    return this.http.get<T>(`${this.base}/${path}`, { params });
  }
  create<T = any>(path: string, body: unknown) { return this.http.post<T>(`${this.base}/${path}`, body); }
  update<T = any>(path: string, id: string, body: unknown) { return this.http.put<T>(`${this.base}/${path}/${id}`, body); }
  remove(path: string, id: string) { return this.http.delete<void>(`${this.base}/${path}/${id}`); }
  post<T = any>(path: string, body: unknown = {}) { return this.http.post<T>(`${this.base}/${path}`, body); }
}
