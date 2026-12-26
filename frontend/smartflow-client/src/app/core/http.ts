import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { MatSnackBar } from '@angular/material/snack-bar';
import { catchError, switchMap, throwError } from 'rxjs';
import { environment } from '../../environments/environment';
import { AuthService } from './auth.service';
import { I18n } from './i18n';

/** Adds the JWT, an Idempotency-Key on POSTs (prevents double processing), and refreshes once on 401. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  if (!req.url.startsWith(environment.apiUrl)) return next(req);
  const isAuthCall = /\/auth\/(login|refresh)$/.test(req.url);
  const decorate = (r: HttpRequest<unknown>) => {
    let headers = r.headers;
    const token = auth.accessToken();
    if (token && !isAuthCall) headers = headers.set('Authorization', `Bearer ${token}`);
    if (r.method === 'POST' && !headers.has('Idempotency-Key')) headers = headers.set('Idempotency-Key', crypto.randomUUID());
    return r.clone({ headers });
  };
  return next(decorate(req)).pipe(
    catchError((e: HttpErrorResponse) => {
      if (e.status === 401 && !isAuthCall && auth.refreshToken()) {
        return auth.refresh().pipe(
          switchMap(() => next(decorate(req))),
          catchError(err => { auth.logout(); return throwError(() => err); }),
        );
      }
      return throwError(() => e);
    }),
  );
};

export function problemMessage(e: HttpErrorResponse, i18n: I18n): string {
  if (e.status === 0) return i18n.t('loadError');
  const body = e.error;
  if (body?.errors) return Object.values<string[]>(body.errors).flat().join(' ');
  return body?.detail ?? body?.title ?? e.message;
}

/** Central error toasts. Validation errors (400/422 with `errors`) are left to the form that submitted them. */
export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const snack = inject(MatSnackBar);
  const i18n = inject(I18n);
  return next(req).pipe(
    catchError((e: HttpErrorResponse) => {
      const isValidation = (e.status === 400 || e.status === 422) && !!e.error?.errors;
      if (e.status !== 401 && !isValidation) {
        snack.open(e.status === 403 ? i18n.t('forbiddenText') : problemMessage(e, i18n), i18n.t('close'), { duration: 6000 });
      }
      return throwError(() => e);
    }),
  );
};

export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  return auth.isLoggedIn() ? true : inject(Router).createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};

export const permissionGuard: CanActivateFn = route => {
  const permission = route.data['permission'] as string | undefined;
  return inject(AuthService).can(permission) ? true : inject(Router).createUrlTree(['/forbidden']);
};
