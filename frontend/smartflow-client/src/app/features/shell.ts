import { DatePipe } from '@angular/common';
import { BreakpointObserver } from '@angular/cdk/layout';
import { Component, computed, inject, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatBadgeModule } from '@angular/material/badge';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenav, MatSidenavModule } from '@angular/material/sidenav';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { I18n, TranslatePipe } from '../core/i18n';
import { NotificationsService } from '../core/notifications.service';

interface NavItem { path: string; label: string; icon: string; permission: string; }
interface NavGroup { label?: string; items: NavItem[]; }
const NAV: NavGroup[] = [
  { items: [{ path: '/dashboard', label: 'dashboard', icon: 'space_dashboard', permission: 'dashboard.read' }] },
  { label: 'catalog', items: [
    { path: '/products', label: 'products', icon: 'inventory_2', permission: 'products.read' },
    { path: '/categories', label: 'categories', icon: 'category', permission: 'categories.read' },
    { path: '/units', label: 'units', icon: 'straighten', permission: 'units.read' }] },
  { label: 'inventory', items: [
    { path: '/inventory', label: 'stock', icon: 'warehouse', permission: 'inventory.read' },
    { path: '/warehouses', label: 'warehouses', icon: 'home_work', permission: 'warehouses.read' }] },
  { label: 'purchasing', items: [
    { path: '/suppliers', label: 'suppliers', icon: 'local_shipping', permission: 'suppliers.read' },
    { path: '/purchase-orders', label: 'purchaseOrders', icon: 'shopping_cart_checkout', permission: 'purchasing.read' }] },
  { label: 'sales', items: [
    { path: '/customers', label: 'customers', icon: 'groups', permission: 'customers.read' },
    { path: '/sales-orders', label: 'salesOrders', icon: 'receipt_long', permission: 'sales.read' }] },
  { label: 'finance', items: [
    { path: '/invoices', label: 'invoices', icon: 'request_quote', permission: 'invoices.read' },
    { path: '/payments', label: 'payments', icon: 'payments', permission: 'payments.read' },
    { path: '/expenses', label: 'expenses', icon: 'account_balance_wallet', permission: 'expenses.read' },
    { path: '/reports', label: 'reports', icon: 'bar_chart', permission: 'reports.read' }] },
  { label: 'administration', items: [
    { path: '/users', label: 'users', icon: 'manage_accounts', permission: 'users.read' },
    { path: '/audit-logs', label: 'auditLogs', icon: 'history', permission: 'audit.read' }] },
];

@Component({
  selector: 'app-shell',
  imports: [DatePipe, RouterOutlet, RouterLink, RouterLinkActive, MatSidenavModule, MatButtonModule, MatIconModule, MatMenuModule, MatBadgeModule, TranslatePipe],
  template: `
    <mat-sidenav-container>
      <mat-sidenav #nav [mode]="handset() ? 'over' : 'side'" [opened]="!handset()" [attr.aria-label]="'smartflow' | translate">
        <a class="logo" routerLink="/dashboard">SmartFlow</a>
        <nav>
          @for (g of groups(); track $index) {
            @if (g.label) { <p>{{ g.label | translate }}</p> }
            @for (i of g.items; track i.path) {
              <a [routerLink]="i.path" routerLinkActive="active" (click)="handset() && nav.close()"><mat-icon>{{ i.icon }}</mat-icon>{{ i.label | translate }}</a>
            }
          }
        </nav>
      </mat-sidenav>
      <mat-sidenav-content>
        <div class="wip" role="note">Work in progress - this demo runs on sample data and resets when the instance restarts.</div>
        <header class="top">
          @if (handset()) { <button mat-icon-button (click)="nav.toggle()" aria-label="Menu"><mat-icon>menu</mat-icon></button> }
          <span class="spacer"></span>
          <button mat-button (click)="i18n.toggle()">{{ 'language' | translate }}</button>
          <button mat-icon-button [matMenuTriggerFor]="bell" [attr.aria-label]="'notifications' | translate">
            <mat-icon [matBadge]="notes.unread() || null" matBadgeSize="small" matBadgeColor="warn">notifications</mat-icon>
          </button>
          <mat-menu #bell="matMenu" class="notes">
            <div class="notes-head" (click)="$event.stopPropagation()"><b>{{ 'notifications' | translate }}</b>@if (notes.unread()) { <button mat-button (click)="notes.markAllRead()">{{ 'markAllRead' | translate }}</button> }</div>
            @for (n of notes.items(); track n.id) {
              <button mat-menu-item class="note" [class.unread]="!n.isRead" (click)="notes.markRead(n)"><span><b>{{ n.title }}</b><small>{{ n.message }}</small><em>{{ n.createdAt | date: 'short' }}</em></span></button>
            } @empty { <p class="none">{{ 'noNotifications' | translate }}</p> }
          </mat-menu>
          <button mat-button [matMenuTriggerFor]="me" class="me"><mat-icon>account_circle</mat-icon>{{ auth.user()?.fullName }}</button>
          <mat-menu #me="matMenu">
            <div class="role" (click)="$event.stopPropagation()">{{ roleLabel() }}</div>
            <button mat-menu-item (click)="signOut()"><mat-icon>logout</mat-icon>{{ 'signOut' | translate }}</button>
          </mat-menu>
        </header>
        <main><router-outlet /></main>
      </mat-sidenav-content>
    </mat-sidenav-container>`,
  styles: [`
    mat-sidenav-container { block-size: 100dvh; background: #f2f4f4; } mat-sidenav { inline-size: 256px; background: #10292b; color: #cfe0df; border: 0; border-radius: 0; }
    .logo { display: block; padding: 22px 24px 18px; font-size: 21px; font-weight: 600; color: #fff; text-decoration: none; letter-spacing: -0.01em; }
    nav { padding: 0 12px 24px; } nav p { margin: 18px 12px 6px; font-size: 13px; color: #7fa09d; }
    nav a { display: flex; align-items: center; gap: 12px; padding: 9px 12px; border-radius: 6px; color: #cfe0df; text-decoration: none; font-size: 14px; border-inline-start: 3px solid transparent; }
    nav a:hover { background: #17393c; } nav a.active { background: #1a4245; color: #fff; border-inline-start-color: #f2b134; } nav mat-icon { font-size: 20px; inline-size: 20px; block-size: 20px; opacity: .85; }
    .top { display: flex; align-items: center; gap: 4px; block-size: 56px; padding-inline: 16px; background: #fff; border-block-end: 1px solid #dde3e3; position: sticky; inset-block-start: 0; z-index: 2; } .spacer { flex: 1; }
    main { padding: 28px; max-inline-size: 1400px; margin-inline: auto; } .me { max-inline-size: 220px; } .role { padding: 8px 16px; color: #5a6b6b; font-size: 13px; }
    .wip { padding: 6px 16px; background: #fff4d6; color: #7a5a00; font-size: 13px; border-block-end: 1px solid #f0dfae; }
    .notes-head { display: flex; justify-content: space-between; align-items: center; padding: 4px 16px; min-inline-size: 320px; } .note { block-size: auto; padding-block: 8px; white-space: normal; } .note span { display: flex; flex-direction: column; gap: 2px; } .note small { color: #5a6b6b; } .note em { font-size: 12px; color: #8a9999; font-style: normal; } .note.unread { background: #f4f9f8; } .none { padding: 12px 16px; color: #5a6b6b; margin: 0; }
    @media (max-width: 700px) { main { padding: 16px; } .me { display: none; } }`],
})
export class Shell {
  readonly auth = inject(AuthService);
  readonly i18n = inject(I18n);
  readonly notes = inject(NotificationsService);
  private readonly router = inject(Router);
  readonly handset = toSignal(inject(BreakpointObserver).observe('(max-width: 900px)').pipe(map(r => r.matches)), { initialValue: false });
  readonly nav = viewChild(MatSidenav);
  readonly groups = computed(() => NAV.map(g => ({ ...g, items: g.items.filter(i => this.auth.can(i.permission)) })).filter(g => g.items.length));
  readonly roleLabel = computed(() => (this.auth.user()?.roles ?? []).map(r => this.i18n.t(r)).join(', '));

  constructor() { this.notes.start(); }
  signOut(): void { this.notes.stop(); this.auth.logout(); }
}

@Component({
  selector: 'app-message',
  imports: [RouterLink, MatButtonModule, TranslatePipe],
  template: `<div class="msg"><h1>{{ (forbidden ? 'forbidden' : 'notFound') | translate }}</h1><p>{{ (forbidden ? 'forbiddenText' : 'notFoundText') | translate }}</p><a mat-flat-button routerLink="/dashboard">{{ 'goHome' | translate }}</a></div>`,
  styles: [`.msg { padding: 64px 0; } h1 { font-size: 28px; margin: 0 0 8px; } p { color: #5a6b6b; margin: 0 0 20px; }`],
})
export class Message { readonly forbidden = inject(Router).url.startsWith('/forbidden'); }
