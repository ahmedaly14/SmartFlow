import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Observable } from 'rxjs';
import { ApiService } from '../core/api.service';
import { I18n, TranslatePipe } from '../core/i18n';
import { Field, Option } from '../core/models';

export interface ConfirmData { title: string; message: string; confirmLabel: string; danger?: boolean; }

@Component({
  selector: 'app-confirm-dialog',
  imports: [MatDialogModule, MatButtonModule, TranslatePipe],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>{{ data.message }}</mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>{{ 'cancel' | translate }}</button>
      <button mat-flat-button [mat-dialog-close]="true" [class.danger]="data.danger">{{ data.confirmLabel }}</button>
    </mat-dialog-actions>`,
  styles: [`.danger { --mat-button-filled-container-color: #b3261e; --mat-button-filled-label-text-color: #fff; }`],
})
export class ConfirmDialog { readonly data = inject<ConfirmData>(MAT_DIALOG_DATA); }

export interface FormDialogData {
  title: string; fields: Field[]; value?: Record<string, any>;
  save: (value: Record<string, any>) => Observable<unknown>; submitLabel?: string;
}

@Component({
  selector: 'app-form-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule, MatButtonModule, MatProgressBarModule, TranslatePipe],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    @if (saving()) { <mat-progress-bar mode="indeterminate" /> }
    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="grid">
        @for (f of data.fields; track f.key) {
          @switch (f.type) {
            @case ('checkbox') { <mat-checkbox [formControlName]="f.key">{{ f.label | translate }}</mat-checkbox> }
            @case ('select') {
              <mat-form-field>
                <mat-label>{{ f.label | translate }}</mat-label>
                <mat-select [formControlName]="f.key">
                  @for (o of optionsFor(f); track o.value) { <mat-option [value]="o.value">{{ o.label | translate }}</mat-option> }
                </mat-select>
                <mat-error>{{ err(f) }}</mat-error>
              </mat-form-field>
            }
            @case ('textarea') {
              <mat-form-field class="wide">
                <mat-label>{{ f.label | translate }}</mat-label>
                <textarea matInput rows="3" [formControlName]="f.key"></textarea>
                <mat-error>{{ err(f) }}</mat-error>
              </mat-form-field>
            }
            @default {
              <mat-form-field>
                <mat-label>{{ f.label | translate }}</mat-label>
                <input matInput [type]="f.type" [attr.step]="f.step ?? (f.type === 'number' ? 'any' : null)" [formControlName]="f.key" />
                <mat-error>{{ err(f) }}</mat-error>
              </mat-form-field>
            }
          }
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ 'cancel' | translate }}</button>
        <button mat-flat-button type="submit" [disabled]="saving()">{{ (data.submitLabel ?? 'save') | translate }}</button>
      </mat-dialog-actions>
    </form>`,
  styles: [`.grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); column-gap: 16px; padding-top: 8px !important; } .wide { grid-column: 1 / -1; } mat-checkbox { grid-column: 1 / -1; margin-block-end: 12px; } @media (max-width: 600px) { .grid { grid-template-columns: 1fr; } }`],
})
export class FormDialog {
  readonly data = inject<FormDialogData>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<FormDialog>>(MatDialogRef);
  private readonly api = inject(ApiService);
  private readonly i18n = inject(I18n);
  readonly saving = signal(false);
  readonly lookups = signal<Record<string, Option[]>>({});
  readonly form = new FormGroup<Record<string, FormControl<any>>>({});

  constructor() {
    for (const f of this.data.fields) {
      const v: ValidatorFn[] = [];
      if (f.required) v.push(f.type === 'checkbox' ? Validators.requiredTrue : Validators.required);
      if (f.min !== undefined) v.push(Validators.min(f.min));
      if (f.max !== undefined) v.push(Validators.max(f.max));
      if (f.maxLength) v.push(Validators.maxLength(f.maxLength));
      const initial = this.data.value?.[f.key] ?? f.default ?? (f.type === 'checkbox' ? false : f.type === 'number' ? null : '');
      this.form.addControl(f.key, new FormControl(initial, v));
      if (f.lookup) {
        const label = f.lookup.label ?? 'name';
        this.api.list(f.lookup.path, { pageSize: 500 }).subscribe(p =>
          this.lookups.update(o => ({ ...o, [f.key]: p.items.map(i => ({ value: i.id, label: String(i[label]) })) })));
      }
    }
  }

  optionsFor(f: Field): Option[] { return f.options ?? this.lookups()[f.key] ?? []; }

  err(f: Field): string {
    const e = this.form.get(f.key)?.errors;
    if (!e) return '';
    if (e['server']) return e['server'];
    if (e['required']) return this.i18n.t('required');
    if (e['min']) return this.i18n.t('minValue', { min: e['min'].min });
    if (e['maxlength']) return this.i18n.t('maxLength', { max: e['maxlength'].requiredLength });
    return '';
  }

  /** Empty selects, numbers and dates are sent as null so the API can bind them to Guid? / decimal? / DateTime?. */
  private payload(): Record<string, any> {
    const v = this.form.getRawValue();
    for (const f of this.data.fields) if (v[f.key] === '' && f.type !== 'text' && f.type !== 'textarea') v[f.key] = null;
    return v;
  }

  submit(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.saving.set(true);
    this.data.save(this.payload()).subscribe({
      next: r => this.ref.close(r ?? true),
      error: (e: HttpErrorResponse) => {
        this.saving.set(false);
        for (const [k, msgs] of Object.entries<string[]>(e.error?.errors ?? {})) {
          const key = Object.keys(this.form.controls).find(c => c.toLowerCase() === k.toLowerCase());
          if (key) { this.form.controls[key].setErrors({ server: msgs.join(' ') }); this.form.controls[key].markAsTouched(); }
        }
      },
    });
  }
}

