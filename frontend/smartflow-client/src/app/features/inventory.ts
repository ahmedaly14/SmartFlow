import { DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { Subject, debounceTime, distinctUntilChanged } from 'rxjs';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { I18n, TranslatePipe } from '../core/i18n';
import { Field, Option } from '../core/models';
import { FormDialog, FormDialogData } from '../shared/dialogs';
import { StockBar } from '../shared/stock-bar';

const product: Field = { key: 'productId', label: 'productId', type: 'select', required: true, lookup: { path: 'products' } };
const wh = (key: string): Field => ({ key, label: key, type: 'select', required: true, lookup: { path: 'warehouses' } });

@Component({
  selector: 'app-inventory-page',
  imports: [DecimalPipe, FormsModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule, MatProgressBarModule, StockBar, TranslatePipe],
  template: `
    <header class="page-head">
      <h1>{{ 'stock' | translate }}</h1>
      <div class="tools">
        <mat-form-field subscriptSizing="dynamic" class="filter">
          <mat-select [ngModel]="warehouseId()" (ngModelChange)="warehouseId.set($event); page.set(1); load()" [aria-label]="'warehouse' | translate">
            <mat-option value="">{{ 'allWarehouses' | translate }}</mat-option>
            @for (w of warehouses(); track w.value) { <mat-option [value]="w.value">{{ w.label }}</mat-option> }
          </mat-select>
        </mat-form-field>
        <mat-checkbox [ngModel]="lowOnly()" (ngModelChange)="lowOnly.set($event); page.set(1); load()">{{ 'lowOnly' | translate }}</mat-checkbox>
        <mat-form-field subscriptSizing="dynamic" class="search">
          <mat-icon matPrefix>search</mat-icon>
          <input matInput [placeholder]="'search' | translate" [ngModel]="search()" (ngModelChange)="search$.next($event)" />
        </mat-form-field>
        @if (auth.can('inventory.write')) {
          <button mat-stroked-button (click)="transfer()"><mat-icon>swap_horiz</mat-icon>{{ 'transfer' | translate }}</button>
          <button mat-flat-button (click)="adjust()"><mat-icon>tune</mat-icon>{{ 'adjustStock' | translate }}</button>
        }
      </div>
    </header>
    <section class="panel">
      @if (loading()) { <mat-progress-bar mode="indeterminate" /> }
      @if (failed()) { <div class="state"><p>{{ 'loadError' | translate }}</p><button mat-stroked-button (click)="load()">{{ 'retry' | translate }}</button></div> }
      @else {
        <div class="scroll">
          <table mat-table [dataSource]="rows()">
            <ng-container matColumnDef="sku"><th mat-header-cell *matHeaderCellDef>SKU</th><td mat-cell *matCellDef="let r">{{ r.sku }}</td></ng-container>
            <ng-container matColumnDef="productName"><th mat-header-cell *matHeaderCellDef>{{ 'product' | translate }}</th><td mat-cell *matCellDef="let r">{{ r.productName }}</td></ng-container>
            <ng-container matColumnDef="warehouseName"><th mat-header-cell *matHeaderCellDef>{{ 'warehouse' | translate }}</th><td mat-cell *matCellDef="let r">{{ r.warehouseName }}</td></ng-container>
            <ng-container matColumnDef="quantity"><th mat-header-cell *matHeaderCellDef class="num">{{ 'quantity' | translate }}</th><td mat-cell *matCellDef="let r" class="num">{{ r.quantity | number }}</td></ng-container>
            <ng-container matColumnDef="reservedQuantity"><th mat-header-cell *matHeaderCellDef class="num">{{ 'reservedQuantity' | translate }}</th><td mat-cell *matCellDef="let r" class="num">{{ r.reservedQuantity | number }}</td></ng-container>
            <ng-container matColumnDef="available"><th mat-header-cell *matHeaderCellDef>{{ 'available' | translate }}</th><td mat-cell *matCellDef="let r"><app-stock-bar [available]="r.available" [minimum]="r.minimumStock" /></td></ng-container>
            <ng-container matColumnDef="minimumStock"><th mat-header-cell *matHeaderCellDef class="num">{{ 'minimum' | translate }}</th><td mat-cell *matCellDef="let r" class="num">{{ r.minimumStock }}</td></ng-container>
            <tr mat-header-row *matHeaderRowDef="cols"></tr>
            <tr mat-row *matRowDef="let row; columns: cols"></tr>
          </table>
        </div>
        @if (!loading() && rows().length === 0) { <div class="state"><p>{{ 'noData' | translate }}</p></div> }
        <mat-paginator [length]="total()" [pageIndex]="page() - 1" [pageSize]="pageSize()" [pageSizeOptions]="[10, 25, 50]" (page)="onPage($event)" showFirstLastButtons />
      }
    </section>`,
})
export class InventoryPage {
  readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  private readonly dialog = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  private readonly i18n = inject(I18n);

  readonly cols = ['sku', 'productName', 'warehouseName', 'quantity', 'reservedQuantity', 'available', 'minimumStock'];
  readonly rows = signal<any[]>([]);
  readonly warehouses = signal<Option[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = signal(10);
  readonly search = signal('');
  readonly warehouseId = signal('');
  readonly lowOnly = signal(false);
  readonly loading = signal(false);
  readonly failed = signal(false);
  readonly search$ = new Subject<string>();

  constructor() {
    this.search$.pipe(debounceTime(300), distinctUntilChanged()).subscribe(v => { this.search.set(v); this.page.set(1); this.load(); });
    this.api.list('warehouses', { pageSize: 100 }).subscribe({ next: p => this.warehouses.set(p.items.map(w => ({ value: w.id, label: w.name }))), error: () => undefined });
    this.load();
  }

  load(): void {
    this.loading.set(true); this.failed.set(false);
    this.api.list('inventory/stock', { pageNumber: this.page(), pageSize: this.pageSize(), search: this.search(), warehouseId: this.warehouseId(), lowOnly: this.lowOnly() || '' }).subscribe({
      next: p => { this.rows.set(p.items); this.total.set(p.totalCount); this.loading.set(false); },
      error: () => { this.failed.set(true); this.loading.set(false); },
    });
  }
  onPage(e: PageEvent): void { this.page.set(e.pageIndex + 1); this.pageSize.set(e.pageSize); this.load(); }

  adjust(): void {
    this.open('adjustStock', [wh('warehouseId'), product, { key: 'quantity', label: 'quantity', type: 'number', required: true }, { key: 'reason', label: 'reason', type: 'textarea', required: true }], v => this.api.post('inventory/adjustments', v));
  }
  transfer(): void {
    this.open('transfer', [wh('fromWarehouseId'), wh('toWarehouseId'), product, { key: 'quantity', label: 'quantity', type: 'number', required: true, min: 1 }], v => this.api.post('inventory/transfers', v));
  }
  private open(title: string, fields: Field[], save: FormDialogData['save']): void {
    const data: FormDialogData = { title: this.i18n.t(title), fields, save };
    this.dialog.open(FormDialog, { data, width: '640px', maxWidth: '95vw' }).afterClosed().subscribe(ok => { if (ok) { this.snack.open(this.i18n.t('done'), undefined, { duration: 2500 }); this.load(); } });
  }
}
