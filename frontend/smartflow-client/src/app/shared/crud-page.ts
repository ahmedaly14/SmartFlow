import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { ActivatedRoute } from '@angular/router';
import { Subject, debounceTime, distinctUntilChanged } from 'rxjs';
import { map } from 'rxjs/operators';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { I18n, TranslatePipe } from '../core/i18n';
import { ResourceConfig } from '../core/models';
import { ConfirmDialog, FormDialog, FormDialogData } from './dialogs';

/** One page component drives every master-data screen from a ResourceConfig (see features/configs.ts). */
@Component({
  selector: 'app-crud-page',
  imports: [DatePipe, DecimalPipe, FormsModule, MatTableModule, MatPaginatorModule, MatSortModule, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule, MatProgressBarModule, TranslatePipe],
  template: `
    <header class="page-head">
      <h1>{{ cfg().title | translate }}</h1>
      <div class="tools">
        <mat-form-field subscriptSizing="dynamic" class="search">
          <mat-icon matPrefix>search</mat-icon>
          <input matInput [placeholder]="'search' | translate" [ngModel]="search()" (ngModelChange)="search$.next($event)" />
        </mat-form-field>
        @if (canCreate()) { <button mat-flat-button (click)="add()"><mat-icon>add</mat-icon>{{ 'add' | translate }}</button> }
      </div>
    </header>

    <section class="panel">
      @if (loading()) { <mat-progress-bar mode="indeterminate" /> }
      @if (failed()) {
        <div class="state"><p>{{ 'loadError' | translate }}</p><button mat-stroked-button (click)="load()">{{ 'retry' | translate }}</button></div>
      } @else {
        <div class="scroll">
          <table mat-table matSort [dataSource]="rows()" (matSortChange)="onSort($event)">
            @for (c of cfg().columns; track c.key) {
              <ng-container [matColumnDef]="c.key">
                <th mat-header-cell *matHeaderCellDef [mat-sort-header]="c.key" [disabled]="c.sortable === false">{{ c.label | translate }}</th>
                <td mat-cell *matCellDef="let row" [class.num]="c.type === 'money' || c.type === 'number'">
                  @switch (c.type) {
                    @case ('money') { {{ row[c.key] | number: '1.2-2' }} }
                    @case ('number') { {{ row[c.key] | number }} }
                    @case ('date') { {{ row[c.key] | date: 'mediumDate' }} }
                    @case ('datetime') { {{ row[c.key] | date: 'medium' }} }
                    @case ('bool') { <mat-icon class="flag" [class.off]="!row[c.key]">{{ row[c.key] ? 'check_circle' : 'remove_circle_outline' }}</mat-icon> }
                    @case ('status') { <span class="status" [attr.data-s]="row[c.key]">{{ row[c.key] | translate }}</span> }
                    @default { {{ display(row[c.key]) }} }
                  }
                </td>
              </ng-container>
            }
            <ng-container matColumnDef="actions">
              <th mat-header-cell *matHeaderCellDef></th>
              <td mat-cell *matCellDef="let row" class="actions">
                @if (canEdit()) { <button mat-icon-button [attr.aria-label]="'edit' | translate" (click)="edit(row)"><mat-icon>edit</mat-icon></button> }
                @if (canDelete()) { <button mat-icon-button [attr.aria-label]="'delete' | translate" (click)="remove(row)"><mat-icon>delete_outline</mat-icon></button> }
              </td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="cols()"></tr>
            <tr mat-row *matRowDef="let row; columns: cols()"></tr>
          </table>
        </div>
        @if (!loading() && rows().length === 0) { <div class="state"><p>{{ 'noData' | translate }}</p></div> }
        <mat-paginator [length]="total()" [pageIndex]="page() - 1" [pageSize]="pageSize()" [pageSizeOptions]="[10, 25, 50]" (page)="onPage($event)" showFirstLastButtons />
      }
    </section>`,
})
export class CrudPage {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private readonly dialog = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  private readonly i18n = inject(I18n);

  readonly cfg = toSignal(inject(ActivatedRoute).data.pipe(map(d => d['cfg'] as ResourceConfig)), { requireSync: true });
  readonly rows = signal<any[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = signal(10);
  readonly search = signal('');
  readonly sort = signal<Sort>({ active: '', direction: '' });
  readonly loading = signal(false);
  readonly failed = signal(false);
  readonly search$ = new Subject<string>();

  readonly canCreate = computed(() => this.cfg().canCreate !== false && this.auth.can(`${this.cfg().permission}.write`));
  readonly canEdit = computed(() => this.cfg().canEdit !== false && this.auth.can(`${this.cfg().permission}.write`));
  readonly canDelete = computed(() => this.cfg().canDelete !== false && this.auth.can(`${this.cfg().permission}.write`));
  readonly cols = computed(() => [...this.cfg().columns.map(c => c.key), ...(this.canEdit() || this.canDelete() ? ['actions'] : [])]);

  constructor() {
    this.search$.pipe(debounceTime(300), distinctUntilChanged()).subscribe(v => { this.search.set(v); this.page.set(1); this.load(); });
    this.load();
  }

  load(): void {
    this.loading.set(true); this.failed.set(false);
    const s = this.sort();
    this.api.list(this.cfg().path, { pageNumber: this.page(), pageSize: this.pageSize(), search: this.search(), sortBy: s.direction ? s.active : undefined, sortDir: s.direction || undefined }).subscribe({
      next: p => { this.rows.set(p.items); this.total.set(p.totalCount); this.loading.set(false); },
      error: () => { this.failed.set(true); this.loading.set(false); },
    });
  }

  onPage(e: PageEvent): void { this.page.set(e.pageIndex + 1); this.pageSize.set(e.pageSize); this.load(); }
  onSort(s: Sort): void { this.sort.set(s); this.page.set(1); this.load(); }
  display(v: unknown): string { return Array.isArray(v) ? v.map(x => this.i18n.t(String(x))).join(', ') : v === null || v === undefined ? '' : String(v); }

  add(): void { this.open(this.i18n.t('add') + ' ' + this.i18n.t(this.cfg().singular).toLowerCase(), undefined, v => this.api.create(this.cfg().path, v)); }
  edit(row: any): void { this.open(this.i18n.t('edit') + ' ' + this.i18n.t(this.cfg().singular).toLowerCase(), row, v => this.api.update(this.cfg().path, row.id, v)); }

  private open(title: string, value: any, save: FormDialogData['save']): void {
    const data: FormDialogData = { title, fields: this.cfg().fields, value, save };
    this.dialog.open(FormDialog, { data, width: '640px', maxWidth: '95vw' }).afterClosed().subscribe(r => {
      if (r) { this.snack.open(this.i18n.t('saved'), undefined, { duration: 2500 }); this.load(); }
    });
  }

  remove(row: any): void {
    this.dialog.open(ConfirmDialog, { data: { title: this.i18n.t('delete'), message: this.i18n.t('deleteMessage', { name: row.name ?? row.number ?? row.description ?? '' }), confirmLabel: this.i18n.t('delete'), danger: true } })
      .afterClosed().subscribe(ok => {
        if (!ok) return;
        this.api.remove(this.cfg().path, row.id).subscribe(() => { this.snack.open(this.i18n.t('deleted'), undefined, { duration: 2500 }); this.load(); });
      });
  }
}
