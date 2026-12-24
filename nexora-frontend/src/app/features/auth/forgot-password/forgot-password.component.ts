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
    selector: 'app-forgot-password',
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
      <h2 style="text-align:center;margin-bottom:8px;">Reset Password</h2>
      <p style="text-align:center;color:#8c8c8c;margin-bottom:24px;">
        {{ step === 1 ? 'Enter your email to receive OTP' : 'Enter OTP and new password' }}
      </p>

      @if (error) {
        <nz-alert nzType="error" [nzMessage]="error" nzShowIcon style="margin-bottom:16px;"></nz-alert>
      }

      @if (step === 1) {
        <form nz-form [formGroup]="emailForm" (ngSubmit)="sendOtp()">
          <nz-form-item>
            <nz-form-control nzErrorTip="Valid email is required">
              <input nz-input formControlName="email" placeholder="Email" type="email" />
            </nz-form-control>
          </nz-form-item>
          <button nz-button nzType="primary" nzBlock [nzLoading]="loading" [disabled]="emailForm.invalid">
            Send OTP
          </button>
        </form>
      } @else {
        <form nz-form [formGroup]="resetForm" (ngSubmit)="resetPassword()">
          <nz-form-item>
            <nz-form-control>
              <input nz-input formControlName="email" placeholder="Email" readonly />
            </nz-form-control>
          </nz-form-item>
          <nz-form-item>
            <nz-form-control nzErrorTip="OTP is required">
              <input nz-input formControlName="otp" placeholder="OTP Code" />
            </nz-form-control>
          </nz-form-item>
          <nz-form-item>
            <nz-form-control nzErrorTip="Password must be at least 6 characters">
              <input nz-input formControlName="newPassword" placeholder="New Password" type="password" />
            </nz-form-control>
          </nz-form-item>
          <nz-form-item>
            <nz-form-control nzErrorTip="Passwords must match">
              <input nz-input formControlName="confirmPassword" placeholder="Confirm Password" type="password" />
            </nz-form-control>
          </nz-form-item>
          <button nz-button nzType="primary" nzBlock [nzLoading]="loading" [disabled]="resetForm.invalid">
            Reset Password
          </button>
        </form>
      }

      <div style="margin-top:16px;text-align:center;">
        <a routerLink="/auth/login">Back to Login</a>
      </div>
    </div>
  `
})
export class ForgotPasswordComponent {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly message = inject(NzMessageService);

  step = 1;
  loading = false;
  error: string | null = null;

  emailForm = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]]
  });

  resetForm = this.fb.nonNullable.group({
    email: ['', Validators.required],
    otp: ['', [Validators.required, Validators.minLength(6), Validators.maxLength(6)]],
    newPassword: ['', [Validators.required, Validators.minLength(6)]],
    confirmPassword: ['', Validators.required]
  });

  sendOtp(): void {
    if (this.emailForm.invalid) return;
    this.loading = true;
    this.error = null;
    const email = this.emailForm.getRawValue().email;

    this.authService.sendOtpReset({ email }).subscribe({
      next: () => {
        this.message.success('OTP sent to your email');
        this.resetForm.patchValue({ email });
        this.step = 2;
        this.loading = false;
      },
      error: (err) => {
        this.error = err?.error?.message || 'Failed to send OTP';
        this.loading = false;
      }
    });
  }

  resetPassword(): void {
    if (this.resetForm.invalid) return;
    const values = this.resetForm.getRawValue();
    if (values.newPassword !== values.confirmPassword) {
      this.error = 'Passwords do not match';
      return;
    }

    this.loading = true;
    this.error = null;

    this.authService.resetPassword({
      email: values.email,
      otpCode: values.otp,
      newPassword: values.newPassword
    }).subscribe({
      next: () => {
        this.message.success('Password reset successful. Please sign in.');
        this.router.navigate(['/auth/login']);
      },
      error: (err) => {
        this.error = err?.error?.message || 'Password reset failed';
        this.loading = false;
      },
      complete: () => this.loading = false
    });
  }
}
