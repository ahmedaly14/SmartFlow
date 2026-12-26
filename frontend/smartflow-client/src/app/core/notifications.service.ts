import { Injectable, computed, inject, signal } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { environment } from '../../environments/environment';
import { ApiService } from './api.service';
import { AuthService } from './auth.service';
import { AppNotification } from './models';

@Injectable({ providedIn: 'root' })
export class NotificationsService {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private connection?: signalR.HubConnection;

  readonly items = signal<AppNotification[]>([]);
  readonly unread = computed(() => this.items().filter(n => !n.isRead).length);

  start(): void {
    this.api.list<AppNotification>('notifications', { pageSize: 15, sortBy: 'createdAt', sortDir: 'desc' }).subscribe({
      next: p => this.items.set(p.items), error: () => undefined,
    });
    if (environment.useMock || this.connection) return;
    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(environment.hubUrl, { accessTokenFactory: () => this.auth.accessToken() ?? '' })
      .withAutomaticReconnect()
      .build();
    this.connection.on('ReceiveNotification', (n: AppNotification) => this.items.update(list => [n, ...list]));
    this.connection.start().catch(() => undefined);
  }

  stop(): void { this.connection?.stop(); this.connection = undefined; this.items.set([]); }

  markRead(n: AppNotification): void {
    if (n.isRead) return;
    this.items.update(l => l.map(x => (x.id === n.id ? { ...x, isRead: true } : x)));
    this.api.post(`notifications/${n.id}/read`).subscribe({ error: () => undefined });
  }

  markAllRead(): void {
    this.items.update(l => l.map(x => ({ ...x, isRead: true })));
    this.api.post('notifications/read-all').subscribe({ error: () => undefined });
  }
}
