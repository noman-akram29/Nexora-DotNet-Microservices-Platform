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
    <section class="page-container">
      <div class="profile-card">
        <header class="profile-heading">
          <h1>My Profile</h1>
          <p>Update your account and customer information.</p>
        </header>

        @if (loading) {
          <p>Loading profile...</p>
        }

        <form #profileForm="ngForm" novalidate>
          <label for="profile-full-name">Full Name</label>
          <input id="profile-full-name" name="fullName" [(ngModel)]="form.fullName"
            required maxlength="100">

          <label for="profile-email">Email</label>
          <input id="profile-email" name="email" type="email" [(ngModel)]="form.email"
            required email>

          <label for="profile-phone">Phone</label>
          <input id="profile-phone" name="phone" [(ngModel)]="form.phone"
            required maxlength="15">

          <label for="profile-address">Address</label>
          <textarea id="profile-address" name="address" [(ngModel)]="form.address"
            maxlength="255" rows="3"></textarea>

          <h2>Change Password <span>(Optional)</span></h2>
          <label for="profile-current-password">Current Password</label>
          <input id="profile-current-password" name="currentPassword" type="password"
            [(ngModel)]="form.currentPassword" autocomplete="current-password">

          <label for="profile-new-password">New Password</label>
          <input id="profile-new-password" name="newPassword" type="password"
            [(ngModel)]="form.newPassword" minlength="6" autocomplete="new-password">

          <button type="button" class="save-profile" (click)="submit()"
            [disabled]="loading || !profileLoaded">
            {{ loading ? 'Saving...' : 'Save Changes' }}
          </button>
        </form>

        @if (message) {
          <p class="profile-message">{{ message }}</p>
        }
        @if (error) {
          <p class="profile-error">{{ error }}</p>
        }
      </div>
    </section>
    `,
    styles: [`
    .profile-card {
      width: min(760px, 100%);
      margin: 0 auto;
      padding: clamp(22px, 4vw, 38px);
      border: 1px solid #e5e9f0;
      border-radius: 18px;
      background: #fff;
      box-shadow: 0 2px 8px rgb(23 32 51 / 5%);
    }

    .profile-heading {
      margin-bottom: 26px;
      padding-bottom: 20px;
      border-bottom: 1px solid #edf0f5;
    }

    .profile-heading h1 {
      margin: 0 0 6px;
      font-size: 1.8rem;
    }

    .profile-heading p {
      margin: 0;
      color: #687386;
    }

    .profile-card form {
      display: grid;
      grid-template-columns: 1fr;
    }

    .profile-card label {
      margin: 0 0 6px;
      color: #354156;
      font-size: .88rem;
      font-weight: 650;
    }

    .profile-card input,
    .profile-card textarea {
      width: 100%;
      margin-bottom: 18px;
      padding: 11px 12px;
      border: 1px solid #dce2ed;
      border-radius: 9px;
      background: #fff;
    }

    .profile-card textarea {
      resize: vertical;
    }

    .profile-card h2 {
      margin: 10px 0 16px;
      padding-top: 20px;
      border-top: 1px solid #edf0f5;
      font-size: 1.1rem;
    }

    .profile-card h2 span {
      color: #687386;
      font-size: .85rem;
      font-weight: 500;
    }

    .save-profile {
      justify-self: start;
      min-height: 44px;
      padding: 0 18px;
      border: 0;
      border-radius: 9px;
      background: #4859d8;
      color: #fff;
      font-weight: 650;
      cursor: pointer;
    }

    .save-profile:disabled {
      cursor: not-allowed;
      opacity: .6;
    }

    .profile-message,
    .profile-error {
      margin: 18px 0 0;
      font-weight: 600;
    }

    .profile-message { color: #18794e; }
    .profile-error { color: #bd3745; }
  `]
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
