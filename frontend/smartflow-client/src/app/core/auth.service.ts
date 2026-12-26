import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, of, shareReplay, tap } from 'rxjs';
import { environment } from '../../environments/environment';
import { AuthResponse, AuthUser } from './models';

const KEY = 'smartflow.session';
interface Session { accessToken: string; refreshToken: string; user: AuthUser; }

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly session = signal<Session | null>(this.restore());
  private refreshing$: Observable<AuthResponse> | null = null;

  readonly user = computed(() => this.session()?.user ?? null);
  readonly isLoggedIn = computed(() => this.session() !== null);

  accessToken(): string | null { return this.session()?.accessToken ?? null; }
  refreshToken(): string | null { return this.session()?.refreshToken ?? null; }

  /** UI-only convenience. The API enforces every permission again on the server. */
  can(permission?: string): boolean {
    if (!permission) return true;
    const p = this.user()?.permissions ?? [];
    return p.includes('*') || p.includes(permission);
  }

  login(email: string, password: string) {
    return this.http.post<AuthResponse>(`${environment.apiUrl}/auth/login`, { email, password }).pipe(tap(r => this.store(r)));
  }

  refresh(): Observable<AuthResponse> {
    if (!this.refreshing$) {
      this.refreshing$ = this.http
        .post<AuthResponse>(`${environment.apiUrl}/auth/refresh`, { refreshToken: this.refreshToken() })
        .pipe(tap(r => this.store(r)), finalize(() => (this.refreshing$ = null)), shareReplay(1));
    }
    return this.refreshing$;
  }

  logout(): void {
    if (this.session()) {
      this.http.post(`${environment.apiUrl}/auth/logout`, { refreshToken: this.refreshToken() }).pipe(catchError(() => of(null))).subscribe();
    }
    this.session.set(null);
    localStorage.removeItem(KEY);
    this.router.navigate(['/login']);
  }

  private store(r: AuthResponse): void {
    const s: Session = { accessToken: r.accessToken, refreshToken: r.refreshToken, user: r.user };
    this.session.set(s);
    localStorage.setItem(KEY, JSON.stringify(s));
  }

  private restore(): Session | null {
    try { return JSON.parse(localStorage.getItem(KEY) ?? 'null'); } catch { return null; }
  }
}
