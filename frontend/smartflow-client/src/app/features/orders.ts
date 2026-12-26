import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { ActivatedRoute } from '@angular/router';
import { Subject, debounceTime, distinctUntilChanged, map, startWith } from 'rxjs';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { I18n, TranslatePipe } from '../core/i18n';
import { OrderAction, OrdersConfig } from '../core/models';
import { ConfirmDialog, FormDialog, FormDialogData } from '../shared/dialogs';

function totals(lines: { quantity: number | null; price: number | null }[], discount: number | null, tax: number | null) {
  const subtotal = lines.reduce((t, l) => t + (l.quantity ?? 0) * (l.price ?? 0), 0);
  const discountAmount = subtotal * (discount ?? 0) / 100;
  const taxAmount = (subtotal - discountAmount) * (tax ?? 0) / 100;
  return { subtotal, discountAmount, taxAmount, total: subtotal - discountAmount + taxAmount };
}

@Component({
  selector: 'app-order-form',
  imports: [ReactiveFormsModule, DecimalPipe, MatDialogModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule, MatIconModule, MatProgressBarModule, TranslatePipe],
  template: `
    <h2 mat-dialog-title>{{ 'newOrder' | translate }} — {{ cfg.singular | translate }}</h2>
    @if (saving()) { <mat-progress-bar mode="indeterminate" /> }
    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content>
        <mat-form-field class="full">
          <mat-label>{{ cfg.partnerLabel | translate }}</mat-label>
          <mat-select formControlName="partnerId">@for (p of partners(); track p.id) { <mat-option [value]="p.id">{{ p.name }}</mat-option> }</mat-select>
          @if (form.controls.partnerId.invalid && form.controls.partnerId.touched) { <mat-error>{{ 'required' | translate }}</mat-error> }
        </mat-form-field>

        <h3>{{ 'lines' | translate }}</h3>
        <div formArrayName="lines">
          @for (g of lines.controls; track g; let i = $index) {
            <div class="line" [formGroupName]="i">
              <mat-form-field subscriptSizing="dynamic" class="prod">
                <mat-label>{{ 'product' | translate }}</mat-label>
                <mat-select formControlName="productId" (selectionChange)="onProduct(i)">@for (p of products(); track p.id) { <mat-option [value]="p.id">{{ p.sku }} · {{ p.name }}</mat-option> }</mat-select>
              </mat-form-field>
              <mat-form-field subscriptSizing="dynamic"><mat-label>{{ 'quantity' | translate }}</mat-label><input matInput type="number" min="1" formControlName="quantity" /></mat-form-field>
              <mat-form-field subscriptSizing="dynamic"><mat-label>{{ 'price' | translate }}</mat-label><input matInput type="number" min="0" step="any" formControlName="price" /></mat-form-field>
              <button mat-icon-button type="button" [disabled]="lines.length === 1" (click)="lines.removeAt(i)" [attr.aria-label]="'delete' | translate"><mat-icon>close</mat-icon></button>
            </div>
          }
        </div>
        <button mat-button type="button" (click)="addLine()"><mat-icon>add</mat-icon>{{ 'addLine' | translate }}</button>
        @if (linesError()) { <p class="error">{{ linesError() }}</p> }

        <div class="foot">
          <mat-form-field subscriptSizing="dynamic"><mat-label>{{ 'discountPercent' | translate }}</mat-label><input matInput type="number" min="0" max="100" formControlName="discountPercent" /></mat-form-field>
          <mat-form-field subscriptSizing="dynamic"><mat-label>{{ 'taxPercent' | translate }}</mat-label><input matInput type="number" min="0" max="100" formControlName="taxPercent" /></mat-form-field>
          <dl>
            <dt>{{ 'subtotal' | translate }}</dt><dd>{{ sum().subtotal | number: '1.2-2' }}</dd>
            <dt>{{ 'discount' | translate }}</dt><dd>−{{ sum().discountAmount | number: '1.2-2' }}</dd>
            <dt>{{ 'tax' | translate }}</dt><dd>{{ sum().taxAmount | number: '1.2-2' }}</dd>
            <dt class="t">{{ 'total' | translate }}</dt><dd class="t">{{ sum().total | number: '1.2-2' }}</dd>
          </dl>
        </div>
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ 'cancel' | translate }}</button>
        <button mat-flat-button type="submit" [disabled]="saving()">{{ 'save' | translate }}</button>
      </mat-dialog-actions>
    </form>`,
  styles: [`
    .full { inline-size: 100%; } h3 { margin: 8px 0; font-size: 14px; font-weight: 600; }
    .line { display: grid; grid-template-columns: 1fr 96px 120px 40px; gap: 8px; align-items: center; margin-block-end: 8px; }
    .foot { display: grid; grid-template-columns: 140px 140px 1fr; gap: 12px; align-items: start; margin-block-start: 16px; }
    dl { display: grid; grid-template-columns: 1fr auto; gap: 4px 16px; margin: 0; justify-self: end; font-variant-numeric: tabular-nums; } dd { margin: 0; text-align: end; } dt { color: #5a6b6b; }
    .t { font-weight: 600; color: inherit; font-size: 16px; border-block-start: 1px solid #cfd8d8; padding-block-start: 4px; }
    .error { color: #b3261e; font-size: 13px; }
    @media (max-width: 640px) { .line { grid-template-columns: 1fr 1fr 40px; } .prod { grid-column: 1 / -1; } .foot { grid-template-columns: 1fr 1fr; } dl { grid-column: 1 / -1; justify-self: stretch; } }`],
})
export class OrderForm {
  readonly cfg = inject<{ cfg: OrdersConfig }>(MAT_DIALOG_DATA).cfg;
  private readonly ref = inject<MatDialogRef<OrderForm>>(MatDialogRef);
  private readonly api = inject(ApiService);
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly i18n = inject(I18n);

  readonly partners = signal<any[]>([]);
  readonly products = signal<any[]>([]);
  readonly saving = signal(false);
  readonly linesError = signal('');
  readonly form = this.fb.group({
    partnerId: ['', Validators.required],
    discountPercent: [0, [Validators.min(0), Validators.max(100)]],
    taxPercent: [14, [Validators.min(0), Validators.max(100)]],
    lines: this.fb.array([this.newLine()]),
  });
  readonly lines = this.form.controls.lines;
  private readonly value = toSignal(this.form.valueChanges.pipe(startWith(null), map(() => this.form.getRawValue())), { requireSync: true });
  readonly sum = computed(() => { const v = this.value(); return totals(v.lines, v.discountPercent, v.taxPercent); });

  constructor() {
    this.api.list(this.cfg.partnerPath, { pageSize: 500 }).subscribe(p => this.partners.set(p.items));
    this.api.list('products', { pageSize: 500 }).subscribe(p => this.products.set(p.items));
  }

  private newLine() { return this.fb.group({ productId: ['', Validators.required], quantity: [1, [Validators.required, Validators.min(1)]], price: [0, [Validators.required, Validators.min(0)]] }); }
  addLine(): void { this.lines.push(this.newLine()); }
  onProduct(i: number): void {
    const p = this.products().find(x => x.id === this.lines.at(i).controls.productId.value);
    if (p) this.lines.at(i).controls.price.setValue(p[this.cfg.productPriceKey]);
  }

  submit(): void {
    this.linesError.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); this.linesError.set(this.lines.invalid ? this.i18n.t('required') : ''); return; }
    const v = this.form.getRawValue();
    this.saving.set(true);
    this.api.create(this.cfg.path, {
      [this.cfg.partnerField]: v.partnerId, discountPercent: v.discountPercent, taxPercent: v.taxPercent,
      lines: v.lines.map(l => ({ productId: l.productId, quantity: l.quantity, [this.cfg.priceField]: l.price })),
    }).subscribe({
      next: r => this.ref.close(r),
      error: e => { this.saving.set(false); const m = e.error?.errors ? Object.values<string[]>(e.error.errors).flat().join(' ') : ''; this.linesError.set(m); },
    });
  }
}

@Component({
  selector: 'app-order-details',
  imports: [DecimalPipe, DatePipe, MatDialogModule, MatButtonModule, TranslatePipe],
  template: `
    <h2 mat-dialog-title>{{ o.number }} <span class="status" [attr.data-s]="o.status">{{ o.status | translate }}</span></h2>
    <mat-dialog-content>
      <p class="meta">{{ o.partnerName }} · {{ o.orderDate | date: 'mediumDate' }}</p>
      <table>
        <thead><tr><th>{{ 'product' | translate }}</th><th class="n">{{ 'quantity' | translate }}</th><th class="n">{{ 'price' | translate }}</th><th class="n">{{ 'total' | translate }}</th></tr></thead>
        <tbody>@for (l of o.lines; track $index) { <tr><td>{{ l.productName }}</td><td class="n">{{ l.quantity }}</td><td class="n">{{ l[price] | number: '1.2-2' }}</td><td class="n">{{ l.quantity * l[price] | number: '1.2-2' }}</td></tr> }</tbody>
      </table>
      <dl>
        <dt>{{ 'subtotal' | translate }}</dt><dd>{{ o.subtotal | number: '1.2-2' }}</dd>
        <dt>{{ 'discount' | translate }} ({{ o.discountPercent }}%)</dt><dd>−{{ o.discountAmount | number: '1.2-2' }}</dd>
        <dt>{{ 'tax' | translate }} ({{ o.taxPercent }}%)</dt><dd>{{ o.taxAmount | number: '1.2-2' }}</dd>
        <dt class="t">{{ 'total' | translate }}</dt><dd class="t">{{ o.total | number: '1.2-2' }}</dd>
      </dl>
    </mat-dialog-content>
    <mat-dialog-actions align="end"><button mat-button mat-dialog-close>{{ 'close' | translate }}</button></mat-dialog-actions>`,
  styles: [`.meta { color: #5a6b6b; margin-block-start: 0; } table { inline-size: 100%; border-collapse: collapse; } th, td { padding: 8px 6px; border-block-end: 1px solid #e3e9e9; text-align: start; } .n { text-align: end; font-variant-numeric: tabular-nums; } dl { display: grid; grid-template-columns: 1fr auto; gap: 4px 24px; max-inline-size: 320px; margin-inline-start: auto; margin-block-start: 16px; } dd { margin: 0; text-align: end; font-variant-numeric: tabular-nums; } .t { font-weight: 600; }`],
})
export class OrderDetails {
  private readonly d = inject<{ order: any; priceField: string }>(MAT_DIALOG_DATA);
  readonly o = this.d.order; readonly price = this.d.priceField;
}

@Component({
  selector: 'app-orders-page',
  imports: [DatePipe, DecimalPipe, FormsModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule, TranslatePipe],
  template: `
    <header class="page-head">
      <h1>{{ cfg().title | translate }}</h1>
      <div class="tools">
        <mat-form-field subscriptSizing="dynamic" class="filter">
          <mat-select [ngModel]="status()" (ngModelChange)="status.set($event); page.set(1); load()" [aria-label]="'status' | translate">
            <mat-option value="">{{ 'allStatuses' | translate }}</mat-option>
            @for (s of cfg().statuses; track s) { <mat-option [value]="s">{{ s | translate }}</mat-option> }
          </mat-select>
        </mat-form-field>
        <mat-form-field subscriptSizing="dynamic" class="search">
          <mat-icon matPrefix>search</mat-icon>
          <input matInput [placeholder]="'search' | translate" [ngModel]="search()" (ngModelChange)="search$.next($event)" />
        </mat-form-field>
        @if (auth.can(cfg().permission + '.write')) { <button mat-flat-button (click)="create()"><mat-icon>add</mat-icon>{{ 'newOrder' | translate }}</button> }
      </div>
    </header>
    <section class="panel">
      @if (loading()) { <mat-progress-bar mode="indeterminate" /> }
      @if (failed()) { <div class="state"><p>{{ 'loadError' | translate }}</p><button mat-stroked-button (click)="load()">{{ 'retry' | translate }}</button></div> }
      @else {
        <div class="scroll">
          <table mat-table [dataSource]="rows()">
            <ng-container matColumnDef="number"><th mat-header-cell *matHeaderCellDef>{{ 'number' | translate }}</th><td mat-cell *matCellDef="let r"><b>{{ r.number }}</b></td></ng-container>
            <ng-container matColumnDef="partnerName"><th mat-header-cell *matHeaderCellDef>{{ cfg().partnerLabel | translate }}</th><td mat-cell *matCellDef="let r">{{ r.partnerName }}</td></ng-container>
            <ng-container matColumnDef="orderDate"><th mat-header-cell *matHeaderCellDef>{{ 'orderDate' | translate }}</th><td mat-cell *matCellDef="let r">{{ r.orderDate | date: 'mediumDate' }}</td></ng-container>
            <ng-container matColumnDef="total"><th mat-header-cell *matHeaderCellDef class="num">{{ 'total' | translate }}</th><td mat-cell *matCellDef="let r" class="num">{{ r.total | number: '1.2-2' }}</td></ng-container>
            <ng-container matColumnDef="status"><th mat-header-cell *matHeaderCellDef>{{ 'status' | translate }}</th><td mat-cell *matCellDef="let r"><span class="status" [attr.data-s]="r.status">{{ r.status | translate }}</span></td></ng-container>
            <ng-container matColumnDef="actions">
              <th mat-header-cell *matHeaderCellDef></th>
              <td mat-cell *matCellDef="let r" class="actions">
                <button mat-icon-button (click)="view(r)" [attr.aria-label]="'view' | translate"><mat-icon>visibility</mat-icon></button>
                @for (a of actionsFor(r); track a.suffix) { <button mat-button [class.danger-text]="a.danger" (click)="run(r, a)"><mat-icon>{{ a.icon }}</mat-icon>{{ a.label | translate }}</button> }
              </td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="cols"></tr>
            <tr mat-row *matRowDef="let row; columns: cols"></tr>
          </table>
        </div>
        @if (!loading() && rows().length === 0) { <div class="state"><p>{{ 'noData' | translate }}</p></div> }
        <mat-paginator [length]="total()" [pageIndex]="page() - 1" [pageSize]="pageSize()" [pageSizeOptions]="[10, 25, 50]" (page)="onPage($event)" showFirstLastButtons />
      }
    </section>`,
})
export class OrdersPage {
  readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  private readonly dialog = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  private readonly i18n = inject(I18n);

  readonly cfg = toSignal(inject(ActivatedRoute).data.pipe(map(d => d['cfg'] as OrdersConfig)), { requireSync: true });
  readonly cols = ['number', 'partnerName', 'orderDate', 'total', 'status', 'actions'];
  readonly rows = signal<any[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = signal(10);
  readonly search = signal('');
  readonly status = signal('');
  readonly loading = signal(false);
  readonly failed = signal(false);
  readonly search$ = new Subject<string>();

  constructor() {
    this.search$.pipe(debounceTime(300), distinctUntilChanged()).subscribe(v => { this.search.set(v); this.page.set(1); this.load(); });
    this.load();
  }

  load(): void {
    this.loading.set(true); this.failed.set(false);
    this.api.list(this.cfg().path, { pageNumber: this.page(), pageSize: this.pageSize(), search: this.search(), status: this.status(), sortBy: 'orderDate', sortDir: 'desc' }).subscribe({
      next: p => { this.rows.set(p.items); this.total.set(p.totalCount); this.loading.set(false); },
      error: () => { this.failed.set(true); this.loading.set(false); },
    });
  }
  onPage(e: PageEvent): void { this.page.set(e.pageIndex + 1); this.pageSize.set(e.pageSize); this.load(); }
  actionsFor(r: any): OrderAction[] { return this.cfg().actions.filter(a => a.statuses.includes(r.status) && this.auth.can(a.permission)); }

  create(): void {
    this.dialog.open(OrderForm, { data: { cfg: this.cfg() }, width: '780px', maxWidth: '96vw' }).afterClosed().subscribe(r => { if (r) { this.snack.open(this.i18n.t('saved'), undefined, { duration: 2500 }); this.load(); } });
  }
  view(order: any): void { this.dialog.open(OrderDetails, { data: { order, priceField: this.cfg().priceField }, width: '640px', maxWidth: '96vw' }); }

  run(r: any, a: OrderAction): void {
    const call = (body: unknown = {}) => this.api.post(`${this.cfg().path}/${r.id}/${a.suffix}`, body);
    const finish = () => { this.snack.open(this.i18n.t('done'), undefined, { duration: 2500 }); this.load(); };
    if (a.prompt) {
      const data: FormDialogData = { title: `${this.i18n.t(a.label)} — ${r.number}`, fields: a.prompt, submitLabel: a.label, save: v => call(v) };
      this.dialog.open(FormDialog, { data, width: '420px', maxWidth: '95vw' }).afterClosed().subscribe(ok => ok && finish());
    } else if (a.confirm) {
      this.dialog.open(ConfirmDialog, { data: { title: `${this.i18n.t(a.label)} — ${r.number}`, message: `${r.partnerName} · ${r.total}`, confirmLabel: this.i18n.t(a.label), danger: a.danger } })
        .afterClosed().subscribe(ok => ok && call().subscribe(finish));
    } else call().subscribe(finish);
  }
}
