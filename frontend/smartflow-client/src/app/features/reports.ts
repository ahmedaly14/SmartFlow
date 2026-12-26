import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { ApiService } from '../core/api.service';
import { TranslatePipe } from '../core/i18n';

interface Report { rows: Record<string, any>[]; totals: Record<string, number>; }

@Component({
  selector: 'app-reports-page',
  imports: [DatePipe, DecimalPipe, FormsModule, MatTabsModule, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule, MatProgressBarModule, TranslatePipe],
  template: `
    <header class="page-head"><h1>{{ 'reports' | translate }}</h1></header>
    <section class="panel pad">
      <mat-tab-group (selectedIndexChange)="tab.set($event); load()" animationDuration="0ms">
        <mat-tab [label]="'salesReport' | translate" />
        <mat-tab [label]="'inventoryReport' | translate" />
      </mat-tab-group>
      <div class="bar">
        @if (tab() === 0) {
          <mat-form-field subscriptSizing="dynamic"><mat-label>{{ 'from' | translate }}</mat-label><input matInput type="date" [ngModel]="from()" (ngModelChange)="from.set($event); load()" /></mat-form-field>
          <mat-form-field subscriptSizing="dynamic"><mat-label>{{ 'to' | translate }}</mat-label><input matInput type="date" [ngModel]="to()" (ngModelChange)="to.set($event); load()" /></mat-form-field>
        }
        <span class="spacer"></span>
        <button mat-stroked-button (click)="exportCsv()" [disabled]="!data()?.rows?.length"><mat-icon>download</mat-icon>{{ 'exportCsv' | translate }}</button>
      </div>
      @if (loading()) { <mat-progress-bar mode="indeterminate" /> }
      @if (data(); as d) {
        <div class="scroll">
          <table class="plain">
            <thead><tr>@for (k of keys(); track k) { <th [class.num]="k !== 'date' && k !== 'warehouseName'">{{ k | translate }}</th> }</tr></thead>
            <tbody>
              @for (r of d.rows; track $index) {
                <tr>@for (k of keys(); track k) { <td [class.num]="k !== 'date' && k !== 'warehouseName'">@if (k === 'date') { {{ r[k] | date: 'mediumDate' }} } @else if (k === 'warehouseName') { {{ r[k] }} } @else { {{ r[k] | number: '1.0-2' }} }</td> }</tr>
              }
              @if (d.rows.length === 0) { <tr><td [attr.colspan]="keys().length" class="empty">{{ 'noData' | translate }}</td></tr> }
            </tbody>
            <tfoot><tr>@for (k of keys(); track k; let i = $index) { <td [class.num]="i > 0">@if (i === 0) { {{ 'total' | translate }} } @else { {{ d.totals[k] | number: '1.0-2' }} }</td> }</tr></tfoot>
          </table>
        </div>
      }
    </section>`,
  styles: [`
    .pad { padding: 8px 20px 20px; } .bar { display: flex; gap: 12px; align-items: center; padding-block: 16px; flex-wrap: wrap; } .spacer { flex: 1; }
    table.plain { inline-size: 100%; border-collapse: collapse; } th, td { padding: 10px 8px; text-align: start; border-block-end: 1px solid #e3e9e9; font-variant-numeric: tabular-nums; }
    th { font-weight: 600; color: #3b4d4d; } .num { text-align: end; } tfoot td { font-weight: 600; border-block-end: 0; border-block-start: 2px solid #1c3a3d; } .empty { text-align: center; color: #6b7c7c; padding: 28px; }`],
})
export class ReportsPage {
  private readonly api = inject(ApiService);
  readonly tab = signal(0);
  readonly from = signal('');
  readonly to = signal('');
  readonly data = signal<Report | null>(null);
  readonly loading = signal(false);
  readonly keys = () => (this.tab() === 0 ? ['date', 'orders', 'revenue', 'cost', 'profit'] : ['warehouseName', 'items', 'units', 'value']);

  constructor() { this.load(); }

  load(): void {
    this.loading.set(true);
    this.api.get<Report>(this.tab() === 0 ? 'reports/sales' : 'reports/inventory', { from: this.from(), to: this.to() }).subscribe({
      next: d => { this.data.set(d); this.loading.set(false); }, error: () => this.loading.set(false),
    });
  }

  exportCsv(): void {
    const d = this.data(); if (!d) return;
    const k = this.keys();
    const csv = [k.join(','), ...d.rows.map(r => k.map(x => JSON.stringify(r[x] ?? '')).join(','))].join('\n');
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob(['\ufeff' + csv], { type: 'text/csv;charset=utf-8' }));
    a.download = `${this.tab() === 0 ? 'sales' : 'inventory'}-report.csv`; a.click(); URL.revokeObjectURL(a.href);
  }
}
