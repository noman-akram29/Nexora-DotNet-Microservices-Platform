import { Component, inject, ChangeDetectionStrategy } from '@angular/core';

import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { NzFormModule } from 'ng-zorro-antd/form';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzMessageService } from 'ng-zorro-antd/message';
import { AuthService } from '../../../core/services/auth.service';

@Component({
    selector: 'app-verify-email',
    imports: [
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
      <h2 style="text-align:center;margin-bottom:8px;">Verify Email</h2>
      <p style="text-align:center;color:#8c8c8c;margin-bottom:24px;">
        Enter the OTP sent to your email
      </p>

      @if (error) {
        <nz-alert nzType="error" [nzMessage]="error" nzShowIcon style="margin-bottom:16px;"></nz-alert>
      }

      <form nz-form [formGroup]="form" (ngSubmit)="onSubmit()">
        <nz-form-item>
          <nz-form-control nzErrorTip="Email is required">
            <input nz-input formControlName="email" placeholder="Email" type="email" />
          </nz-form-control>
        </nz-form-item>

        <nz-form-item>
          <nz-form-control nzErrorTip="OTP is required">
            <input nz-input formControlName="otp" placeholder="OTP Code" />
          </nz-form-control>
        </nz-form-item>

        <button nz-button nzType="primary" nzBlock [nzLoading]="loading" [disabled]="form.invalid">
          Verify
        </button>
      </form>

      <div style="margin-top:16px;text-align:center;">
        <a (click)="resendOtp()" style="cursor:pointer;">Resend OTP</a> |
        <a routerLink="/auth/login"> Back to Login</a>
      </div>
    </div>
  `
})
export class VerifyEmailComponent {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly message = inject(NzMessageService);

  loading = false;
  error: string | null = null;

  form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    otp: ['', [Validators.required, Validators.minLength(6), Validators.maxLength(6)]]
  });

  onSubmit(): void {
    if (this.form.invalid) return;
    this.loading = true;
    this.error = null;

    const values = this.form.getRawValue();

    this.authService.verifyEmail({
      email: values.email,
      otpCode: values.otp
    }).subscribe({
      next: () => {
        this.message.success('Email verified successfully. You can now sign in.');
        this.router.navigate(['/auth/login']);
      },
      error: (err) => {
        this.error = err?.error?.message || 'Verification failed';
        this.loading = false;
      },
      complete: () => this.loading = false
    });
  }

  resendOtp(): void {
    const email = this.form.get('email')?.value;
    if (!email) {
      this.error = 'Please enter your email first';
      return;
    }
    this.authService.resendOtp({ email }, 'REGISTER').subscribe({
      next: () => this.message.success('OTP resent successfully'),
      error: (err) => this.error = err?.error?.message || 'Failed to resend OTP'
    });
  }
}
