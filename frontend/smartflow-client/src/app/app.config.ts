import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { authInterceptor, errorInterceptor } from './core/http';
import { mockInterceptor } from './core/mock.interceptor';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    // Order matters: auth decorates the request, errors surface toasts, the mock (when enabled) plays the API.
    provideHttpClient(withInterceptors([authInterceptor, errorInterceptor, mockInterceptor])),
  ],
};
