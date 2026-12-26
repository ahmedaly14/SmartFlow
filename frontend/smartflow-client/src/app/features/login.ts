import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, Router } from '@angular/router';
import { environment } from '../../environments/environment';
import { AuthService } from '../core/auth.service';
import { I18n, TranslatePipe } from '../core/i18n';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatProgressBarModule, TranslatePipe],
  template: `
    <main>
      <section class="brand">
        <h1>SmartFlow</h1>
        <p>{{ i18n.lang === 'ar' ? 'من أمر الشراء إلى الفاتورة، كل حركة مخزون في مكانها.' : 'From purchase order to invoice, every stock movement accounted for.' }}</p>
        <p class="wip">Work in progress - demo build on sample data. Sign in with any demo account below.</p>
      </section>
      <section class="card">
        <button class="lang" type="button" (click)="i18n.toggle()">{{ 'language' | translate }}</button>
        <h2>{{ 'signIn' | translate }}</h2>
        @if (busy()) { <mat-progress-bar mode="indeterminate" /> }
        <form [formGroup]="form" (ngSubmit)="submit()">
          <mat-form-field><mat-label>{{ 'email' | translate }}</mat-label><input matInput type="email" autocomplete="username" formControlName="email" />
            @if (form.controls.email.invalid) { <mat-error>{{ 'required' | translate }}</mat-error> }</mat-form-field>
          <mat-form-field><mat-label>{{ 'password' | translate }}</mat-label><input matInput type="password" autocomplete="current-password" formControlName="password" />
            @if (form.controls.password.invalid) { <mat-error>{{ 'required' | translate }}</mat-error> }</mat-form-field>
          @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
          <button mat-flat-button type="submit" [disabled]="busy()">{{ 'signIn' | translate }}</button>
        </form>
        @if (mock) {
          <div class="demo">
            <p>{{ 'demoAccounts' | translate }}</p>
            @for (a of accounts; track a[0]) { <button type="button" (click)="fill(a[0])"><b>{{ a[1] | translate }}</b> {{ a[0] }}</button> }
          </div>
        }
      </section>
    </main>`,
  styles: [`
    main { min-block-size: 100dvh; display: grid; grid-template-columns: 1fr minmax(380px, 460px); background: #10292b; color: #e8f1f0; }
    .brand { padding: 64px; display: flex; flex-direction: column; justify-content: flex-end; } .brand h1 { font-size: clamp(40px, 6vw, 72px); font-weight: 600; letter-spacing: -0.03em; margin: 0 0 16px; } .brand p { font-size: 20px; max-inline-size: 22ch; line-height: 1.35; color: #a9c4c1; margin: 0; }
    .brand .wip { font-size: 13px; color: #f2b134; max-inline-size: 40ch; margin-block-start: 20px; }
    .card { position: relative; background: #fff; color: #17302f; padding: 56px 40px; display: flex; flex-direction: column; justify-content: center; } h2 { margin: 0 0 20px; font-size: 24px; font-weight: 600; } form { display: flex; flex-direction: column; }
    .lang { position: absolute; inset-block-start: 16px; inset-inline-end: 16px; background: none; border: 0; color: #1c5f5a; font: inherit; cursor: pointer; padding: 8px; } .error { color: #b3261e; margin: 0 0 12px; }
    .demo { margin-block-start: 28px; border-block-start: 1px solid #e3e9e9; padding-block-start: 16px; } .demo p { font-size: 13px; color: #5a6b6b; margin: 0 0 8px; }
    .demo button { display: flex; gap: 10px; inline-size: 100%; text-align: start; background: none; border: 0; padding: 7px 8px; border-radius: 6px; cursor: pointer; font: inherit; color: inherit; } .demo button:hover, .demo button:focus-visible { background: #eef3f3; } .demo b { min-inline-size: 130px; }
    @media (max-width: 800px) { main { grid-template-columns: 1fr; } .brand { padding: 32px; } .card { padding: 32px 24px; } }`],
})
export class LoginPage {
  readonly i18n = inject(I18n);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder).nonNullable;
  readonly mock = environment.useMock;
  readonly accounts = [['admin@smartflow.com', 'Admin'], ['manager@smartflow.com', 'Manager'], ['sales@smartflow.com', 'SalesEmployee'], ['inventory@smartflow.com', 'InventoryEmployee'], ['accountant@smartflow.com', 'Accountant']];
  readonly busy = signal(false);
  readonly error = signal('');
  readonly form = this.fb.group({ email: ['', [Validators.required, Validators.email]], password: ['', Validators.required] });

  fill(email: string): void { this.form.setValue({ email, password: 'Pass123!' }); }

  submit(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.busy.set(true); this.error.set('');
    const { email, password } = this.form.getRawValue();
    this.auth.login(email, password).subscribe({
      next: () => this.router.navigateByUrl(this.route.snapshot.queryParamMap.get('returnUrl') ?? '/dashboard'),
      error: e => { this.busy.set(false); this.error.set(e.status === 401 ? this.i18n.t('invalidLogin') : this.i18n.t('loadError')); },
    });
  }
}
