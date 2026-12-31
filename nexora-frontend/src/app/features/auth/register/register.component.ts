import { Component, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Store } from '@ngrx/store';
import { NzFormModule } from 'ng-zorro-antd/form';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import * as AuthActions from '../../../store/auth/auth.actions';
import { selectAuthLoading, selectAuthError } from '../../../store/auth/auth.selectors';

@Component({
    selector: 'app-register',
    imports: [
        CommonModule,
        ReactiveFormsModule,
        RouterLink,
        NzFormModule,
        NzInputModule,
        NzButtonModule,
        NzAlertModule
    ],
    changeDetection: ChangeDetectionStrategy.Eager,
    template: `
    <div class="auth-card">
      <h2 style="text-align:center;margin-bottom:24px;">Create Account</h2>

      @if (validationError) {
        <nz-alert nzType="error" [nzMessage]="validationError" nzShowIcon style="margin-bottom:16px;"></nz-alert>
      }

      @if (error$ | async; as error) {
        <nz-alert nzType="error" [nzMessage]="error" nzShowIcon style="margin-bottom:16px;"></nz-alert>
      }

      <form nz-form [formGroup]="form" (ngSubmit)="onSubmit()">
        <nz-form-item>
          <nz-form-control nzErrorTip="Username is required">
            <input nz-input formControlName="username" placeholder="Username" />
          </nz-form-control>
        </nz-form-item>

        <nz-form-item>
          <nz-form-control nzErrorTip="Valid email is required">
            <input nz-input formControlName="email" placeholder="Email" type="email" />
          </nz-form-control>
        </nz-form-item>

        <nz-form-item>
          <nz-form-control nzErrorTip="Password must be at least 6 characters">
            <input nz-input formControlName="password" placeholder="Password" type="password" />
          </nz-form-control>
        </nz-form-item>

        <nz-form-item>
          <nz-form-control nzErrorTip="Please confirm your password">
            <input nz-input formControlName="confirmPassword" placeholder="Confirm Password" type="password" />
          </nz-form-control>
        </nz-form-item>

        <button nz-button nzType="primary" nzBlock [nzLoading]="(loading$ | async) ?? false" [disabled]="form.invalid">
          Register
        </button>
      </form>

      <div style="margin-top:16px;text-align:center;">
        Already have an account? <a routerLink="/auth/login">Sign In</a>
      </div>
    </div>
  `
})
export class RegisterComponent {
  private readonly fb = inject(FormBuilder);
  private readonly store = inject(Store);

  loading$ = this.store.select(selectAuthLoading);
  error$ = this.store.select(selectAuthError);
  validationError: string | null = null;

  form = this.fb.nonNullable.group({
    username: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(6)]],
    confirmPassword: ['', Validators.required]
  });

  onSubmit(): void {
    if (this.form.invalid) return;

    const values = this.form.getRawValue();

    this.validationError = null;

    if (values.password !== values.confirmPassword) {
      this.validationError = 'Passwords do not match';
      return;
    }

    this.store.dispatch(AuthActions.clearError());
    this.store.dispatch(AuthActions.register({
      payload: {
        username: values.username,
        email: values.email,
        password: values.password
      }
    }));
  }
}
