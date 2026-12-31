import { Component, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Store } from '@ngrx/store';
import { NzFormModule } from 'ng-zorro-antd/form';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import * as AuthActions from '../../../store/auth/auth.actions';
import { selectAuthLoading, selectAuthError } from '../../../store/auth/auth.selectors';

@Component({
    selector: 'app-login',
    imports: [
        CommonModule,
        ReactiveFormsModule,
        RouterLink,
        NzFormModule,
        NzInputModule,
        NzButtonModule,
        NzAlertModule,
        NzSpinModule
    ],
    changeDetection: ChangeDetectionStrategy.Eager,
    template: `
    <div class="auth-card">
      <h2 style="text-align:center;margin-bottom:24px;">Sign In</h2>

      @if (error$ | async; as error) {
        <nz-alert nzType="error" [nzMessage]="error" nzShowIcon style="margin-bottom:16px;"></nz-alert>
      }

      <form nz-form [formGroup]="form" (ngSubmit)="onSubmit()">
        <nz-form-item>
          <nz-form-control nzErrorTip="Please enter a valid email">
            <input nz-input formControlName="email" placeholder="Email" type="email" />
          </nz-form-control>
        </nz-form-item>

        <nz-form-item>
          <nz-form-control nzErrorTip="Password is required">
            <input nz-input formControlName="password" placeholder="Password" type="password" />
          </nz-form-control>
        </nz-form-item>

        <button nz-button nzType="primary" nzBlock [nzLoading]="(loading$ | async) ?? false" [disabled]="form.invalid">
          Sign In
        </button>
      </form>

      <div style="margin-top:16px;text-align:center;">
        <a routerLink="/auth/register">Create account</a> |
        <a routerLink="/auth/forgot-password">Forgot password?</a>
      </div>
    </div>
  `
})
export class LoginComponent {
  private readonly fb = inject(FormBuilder);
  private readonly store = inject(Store);

  loading$ = this.store.select(selectAuthLoading);
  error$ = this.store.select(selectAuthError);

  form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(6)]]
  });

  onSubmit(): void {
    if (this.form.invalid) return;
    this.store.dispatch(AuthActions.clearError());
    const values = this.form.getRawValue();
    this.store.dispatch(AuthActions.login({
      payload: {
        username: values.email,
        password: values.password
      }
    }));
  }
}
