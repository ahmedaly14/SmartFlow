import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { TranslatePipe } from '../core/i18n';
import { StockBar } from '../shared/stock-bar';

interface Dashboard {
  totalRevenue: number; totalPurchases: number; grossProfit: number; pendingApprovals: number; lowStockCount: number; outstanding: number;
  monthly: { month: string; revenue: number; purchases: number }[];
  lowStock: { productName: string; warehouseName: string; available: number; minimumStock: number }[];
  recentActivity: { userName: string; action: string; entityName: string; createdAt: string }[];
}

@Component({
  selector: 'app-dashboard',
  imports: [DecimalPipe, DatePipe, RouterLink, MatButtonModule, MatProgressBarModule, StockBar, TranslatePipe],
  template: `
    <header class="page-head"><h1>{{ 'welcome' | translate }}, {{ auth.user()?.fullName }}</h1></header>
    @if (loading()) { <mat-progress-bar mode="indeterminate" /> }
    @if (failed()) { <div class="panel state"><p>{{ 'loadError' | translate }}</p><button mat-stroked-button (click)="load()">{{ 'retry' | translate }}</button></div> }
    @if (d(); as d) {
      <section class="panel ledger">
        <div><span>{{ 'totalRevenue' | translate }}</span><b>{{ d.totalRevenue | number: '1.0-0' }}</b></div>
        <div><span>{{ 'totalPurchases' | translate }}</span><b>{{ d.totalPurchases | number: '1.0-0' }}</b></div>
        <div><span>{{ 'grossProfit' | translate }}</span><b>{{ d.grossProfit | number: '1.0-0' }}</b></div>
        <div><span>{{ 'outstanding' | translate }}</span><b>{{ d.outstanding | number: '1.0-0' }}</b></div>
        <div class="alert"><span>{{ 'pendingApprovals' | translate }}</span><b>{{ d.pendingApprovals }}</b></div>
        <div class="alert"><span>{{ 'lowStock' | translate }}</span><b>{{ d.lowStockCount }}</b></div>
      </section>

      <div class="grid">
        <section class="panel pad">
          <h2>{{ 'monthlyTrend' | translate }}</h2>
          <div class="chart" role="img" [attr.aria-label]="'monthlyTrend' | translate">
            @for (m of d.monthly; track m.month) {
              <div class="col">
                <div class="pair">
                  <i class="rev" [style.block-size.%]="h(m.revenue)" [title]="'revenue' | translate"></i>
                  <i class="pur" [style.block-size.%]="h(m.purchases)" [title]="'purchases' | translate"></i>
                </div>
                <small>{{ m.month }}</small>
              </div>
            }
          </div>
          <p class="legend"><span class="rev"></span>{{ 'revenue' | translate }} <span class="pur"></span>{{ 'purchases' | translate }}</p>
        </section>

        <section class="panel pad">
          <h2>{{ 'lowStock' | translate }}</h2>
          @for (r of d.lowStock; track $index) {
            <div class="low"><div><b>{{ r.productName }}</b><small>{{ r.warehouseName }} · {{ 'minimum' | translate }} {{ r.minimumStock }}</small></div><app-stock-bar [available]="r.available" [minimum]="r.minimumStock" /></div>
          } @empty { <p class="muted">{{ 'allGood' | translate }}</p> }
          @if (auth.can('inventory.read')) { <a mat-button routerLink="/inventory">{{ 'stock' | translate }}</a> }
        </section>

        <section class="panel pad wide">
          <h2>{{ 'recentActivity' | translate }}</h2>
          <ul class="activity">
            @for (a of d.recentActivity; track $index) { <li><b>{{ a.userName }}</b> {{ a.action }} · {{ a.entityName }}<time>{{ a.createdAt | date: 'short' }}</time></li> }
          </ul>
        </section>
      </div>
    }`,
  styles: [`
    .ledger { display: grid; grid-template-columns: repeat(6, 1fr); margin-block-end: 20px; } .ledger > div { padding: 18px 20px; border-inline-start: 1px solid #e3e9e9; display: flex; flex-direction: column; gap: 6px; } .ledger > div:first-child { border-inline-start: 0; }
    .ledger span { font-size: 13px; color: #5a6b6b; } .ledger b { font-size: 26px; font-weight: 600; font-variant-numeric: tabular-nums; letter-spacing: -0.01em; } .ledger .alert b { color: #a8650b; }
    .grid { display: grid; grid-template-columns: 3fr 2fr; gap: 20px; } .wide { grid-column: 1 / -1; } .pad { padding: 20px; } h2 { font-size: 15px; font-weight: 600; margin: 0 0 16px; }
    .chart { display: flex; gap: 18px; align-items: flex-end; block-size: 220px; border-block-end: 1px solid #cfd8d8; } .col { flex: 1; block-size: 100%; display: flex; flex-direction: column; justify-content: flex-end; align-items: center; gap: 6px; }
    .pair { display: flex; gap: 4px; align-items: flex-end; block-size: calc(100% - 22px); inline-size: 100%; justify-content: center; } .pair i { inline-size: 36%; max-inline-size: 28px; border-radius: 3px 3px 0 0; }
    .rev { background: #1c3a3d; } .pur { background: #e0a21b; } small { color: #5a6b6b; }
    .legend { display: flex; gap: 8px; align-items: center; font-size: 13px; color: #3b4d4d; margin: 12px 0 0; } .legend span { inline-size: 10px; block-size: 10px; border-radius: 2px; margin-inline-start: 12px; } .legend span:first-child { margin-inline-start: 0; }
    .low { display: flex; justify-content: space-between; align-items: center; gap: 12px; padding-block: 10px; border-block-end: 1px solid #edf1f1; } .low div:first-child { display: flex; flex-direction: column; } .low small { font-weight: 400; }
    .muted { color: #5a6b6b; } .activity { list-style: none; margin: 0; padding: 0; } .activity li { display: flex; gap: 6px; padding-block: 9px; border-block-end: 1px solid #edf1f1; } time { margin-inline-start: auto; color: #5a6b6b; font-size: 13px; }
    @media (max-width: 1100px) { .ledger { grid-template-columns: repeat(3, 1fr); } .ledger > div:nth-child(4) { border-inline-start: 0; } .grid { grid-template-columns: 1fr; } } @media (max-width: 600px) { .ledger { grid-template-columns: repeat(2, 1fr); } .ledger > div:nth-child(odd) { border-inline-start: 0; } .ledger > div:nth-child(4) { border-inline-start: 1px solid #e3e9e9; } }`],
})
export class DashboardPage {
  readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  readonly d = signal<Dashboard | null>(null);
  readonly loading = signal(true);
  readonly failed = signal(false);
  private readonly max = computed(() => Math.max(1, ...(this.d()?.monthly.flatMap(m => [m.revenue, m.purchases]) ?? [1])));

  constructor() { this.load(); }
  h(v: number): number { return Math.max(3, (v / this.max()) * 100); }
  load(): void {
    this.loading.set(true); this.failed.set(false);
    this.api.get<Dashboard>('dashboard').subscribe({ next: d => { this.d.set(d); this.loading.set(false); }, error: () => { this.failed.set(true); this.loading.set(false); } });
  }
}
