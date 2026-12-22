import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { Store } from '@ngrx/store';
import { take } from 'rxjs';
import { selectCurrentUser } from '../../store/auth/auth.selectors';
import { AggregatorProfileService } from '../../core/services/aggregator-profile.service';

@Component({
    selector: 'app-profile',
    imports: [FormsModule],
    changeDetection: ChangeDetectionStrategy.Eager,
    template: `
    <section style="max-width:700px;margin:32px auto;padding:24px;background:#fff;border-radius:10px;">
      <h2>My Profile</h2>
      <p>Update your account and customer information.</p>

      @if (loading) {
        <p>Loading profile...</p>
      }

      <form #profileForm="ngForm" novalidate>
        <label>Full Name</label>
        <input name="fullName" [(ngModel)]="form.fullName" required maxlength="100"
          style="display:block;width:100%;padding:10px;margin:6px 0 16px;">

        <label>Email</label>
        <input name="email" type="email" [(ngModel)]="form.email" required email
          style="display:block;width:100%;padding:10px;margin:6px 0 16px;">

        <label>Phone</label>
        <input name="phone" [(ngModel)]="form.phone" required maxlength="15"
          style="display:block;width:100%;padding:10px;margin:6px 0 16px;">

        <label>Address</label>
        <textarea name="address" [(ngModel)]="form.address" maxlength="255" rows="3"
        style="display:block;width:100%;padding:10px;margin:6px 0 16px;"></textarea>

        <h3>Change Password (Optional)</h3>
        <label>Current Password</label>
        <input name="currentPassword" type="password" [(ngModel)]="form.currentPassword"
          autocomplete="current-password"
          style="display:block;width:100%;padding:10px;margin:6px 0 16px;">

        <label>New Password</label>
        <input name="newPassword" type="password" [(ngModel)]="form.newPassword"
          minlength="6" autocomplete="new-password"
          style="display:block;width:100%;padding:10px;margin:6px 0 20px;">

        <button type="button" (click)="submit()" [disabled]="loading || !profileLoaded"
          style="padding:11px 22px;background:#1677ff;color:white;border:0;border-radius:6px;cursor:pointer;">
          {{ loading ? 'Saving...' : 'Save Changes' }}
        </button>
      </form>

      @if (message) {
        <p style="color:green;margin-top:16px;">{{ message }}</p>
      }
      @if (error) {
        <p style="color:#d32f2f;margin-top:16px;">{{ error }}</p>
      }
    </section>
    `
})
export class ProfileComponent implements OnInit {
  private readonly store = inject(Store);
  private readonly profileService = inject(AggregatorProfileService);

  loading = true;
  profileLoaded = false;
  message = '';
  error = '';

  form = {
    fullName: '',
    email: '',
    phone: '',
    address: '',
    currentPassword: '',
    newPassword: ''
  };

  ngOnInit(): void {
    this.store.select(selectCurrentUser).pipe(take(1)).subscribe(user => {
      if (user) {
        this.form.email = user.email ?? '';
        this.form.fullName = user.username ?? '';
      }

      this.profileService.getProfile().subscribe({
        next: response => {
          const customer = response?.data ?? response;
          this.form.fullName = customer?.fullName ?? this.form.fullName;
          this.form.phone = customer?.phone ?? '';
          this.form.address = customer?.address ?? '';
          this.form.email = customer?.email ?? this.form.email;
          this.profileLoaded = true;
          this.loading = false;
        },
        error: err => {
          this.error = err?.error?.message ||
            'Unable to load your customer profile.';
          this.loading = false;
        }
      });
    });
  }

  submit(): void {
    this.message = '';
    this.error = '';

    if (!this.form.fullName.trim() || !this.form.phone.trim()) {
      this.error = 'Full name and phone number are required.';
      return;
    }

    if (!!this.form.currentPassword !== !!this.form.newPassword) {
      this.error = 'Enter both current and new password to change your password.';
      return;
    }

    if (this.form.newPassword && this.form.newPassword.length < 6) {
      this.error = 'New password must contain at least 6 characters.';
      return;
    }

    this.loading = true;

    const payload: any = {
      fullName: this.form.fullName.trim(),
      email: this.form.email.trim(),
      phone: this.form.phone.trim(),
      address: this.form.address.trim()
    };

    if (this.form.currentPassword && this.form.newPassword) {
      payload.currentPassword = this.form.currentPassword;
      payload.newPassword = this.form.newPassword;
    }

    this.profileService.updateProfile(payload).subscribe({
      next: () => {
        this.message = 'Profile updated successfully.';
        this.form.currentPassword = '';
        this.form.newPassword = '';
        this.loading = false;
      },
      error: err => {
        this.error = err?.error?.message || err?.error?.error ||
          'Profile update failed. Check your details and try again.';
        this.loading = false;
      }
    });
  }
}
