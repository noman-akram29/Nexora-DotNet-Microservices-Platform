import { Component, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { Store } from '@ngrx/store';
import { NzLayoutModule } from 'ng-zorro-antd/layout';
import { NzMenuModule } from 'ng-zorro-antd/menu';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDropdownModule } from 'ng-zorro-antd/dropdown';
import { NzIconModule } from 'ng-zorro-antd/icon';
import * as AuthActions from '../../store/auth/auth.actions';
import { selectIsAuthenticated, selectCurrentUser } from '../../store/auth/auth.selectors';

@Component({
    selector: 'app-header',
    imports: [
        CommonModule,
        RouterLink,
        RouterLinkActive,
        NzLayoutModule,
        NzMenuModule,
        NzButtonModule,
        NzDropdownModule,
        NzIconModule
    ],
    changeDetection: ChangeDetectionStrategy.Eager,
    template: `
    <nz-header class="site-header">
      <div class="header-inner">
        <a routerLink="/" class="brand" aria-label="Nexora Shop home">
          <span class="brand-mark" aria-hidden="true">N</span>
          <span>Nexora <span class="brand-light">Shop</span></span>
        </a>
        <nav class="primary-nav" aria-label="Main navigation">
          <ul nz-menu nzTheme="light" nzMode="horizontal">
          <li nz-menu-item routerLink="/" routerLinkActive="ant-menu-item-selected" [routerLinkActiveOptions]="{exact:true}">
            Products
          </li>
          @if (isAuthenticated$ | async) {
            <li nz-menu-item routerLink="/orders" routerLinkActive="ant-menu-item-selected">
              {{ (user$ | async)?.role?.name === 'ADMIN' ? 'Orders' : 'My Orders' }}
            </li>
          }
          @if ((user$ | async)?.role?.name === 'ADMIN') {
            <li nz-menu-item routerLink="/admin/overview" routerLinkActive="ant-menu-item-selected">
              Admin Overview
            </li>
<li nz-menu-item routerLink="/admin/customers" routerLinkActive="ant-menu-item-selected">
              Customers
            </li>
            <li nz-menu-item routerLink="/admin/products" routerLinkActive="ant-menu-item-selected">
              Products
            </li>
            <li nz-menu-item routerLink="/admin/reports" routerLinkActive="ant-menu-item-selected">
              Reports
            </li>
            <li nz-menu-item routerLink="/admin/payments" routerLinkActive="ant-menu-item-selected">
              Payments
            </li>
          }
          </ul>
        </nav>

      <div class="account-actions">
        @if (isAuthenticated$ | async) {
          <button nz-button nzType="default" class="account-trigger"
            nz-dropdown [nzDropdownMenu]="userMenu">
            {{ (user$ | async)?.username || (user$ | async)?.email || 'Account' }}
          </button>
          <nz-dropdown-menu #userMenu="nzDropdownMenu">
            <ul nz-menu>
              <li nz-menu-item routerLink="/profile">My Profile</li>
              <li nz-menu-item (click)="logout()">Logout</li>
            </ul>
          </nz-dropdown-menu>
        } @else {
          <a routerLink="/auth/login" class="sign-in-link">Sign In</a>
        }
      </div>
      </div>
    </nz-header>
  `,
    styles: [`
    .site-header {
      position: sticky;
      top: 0;
      z-index: 100;
      height: auto;
      padding: 0 28px;
      border-bottom: 1px solid #e5e9f0;
      background: rgba(255, 255, 255, .96);
      line-height: normal;
      backdrop-filter: blur(14px);
    }

    .header-inner {
      display: flex;
      width: min(1380px, 100%);
      min-height: 72px;
      margin: 0 auto;
      align-items: center;
      gap: 30px;
    }

    .brand {
      display: inline-flex;
      flex: 0 0 auto;
      align-items: center;
      gap: 10px;
      color: #172033;
      font-size: 17px;
      font-weight: 750;
      letter-spacing: -.04em;
      text-decoration: none;
    }

    .brand-mark {
      display: grid;
      width: 34px;
      height: 34px;
      place-items: center;
      border-radius: 11px;
      background: #4859d8;
      color: white;
      font-size: 17px;
      font-weight: 750;
    }

    .brand-light {
      color: #687386;
      font-weight: 550;
    }

    .primary-nav {
      flex: 1 1 auto;
      min-width: 0;
    }

    .primary-nav ul {
      overflow-x: auto;
      border-bottom: 0;
      background: transparent;
      line-height: 70px;
      scrollbar-width: none;
    }

    .primary-nav ul::-webkit-scrollbar {
      display: none;
    }

    .primary-nav li {
      padding: 0 12px;
      color: #586477;
      font-size: 13px;
      font-weight: 600;
    }

    .primary-nav li::after {
      inset-inline: 12px;
    }

    .account-actions {
      display: flex;
      flex: 0 0 auto;
      align-items: center;
    }

    .account-trigger,
    .sign-in-link {
      display: inline-flex;
      min-height: 40px;
      padding: 0 15px;
      align-items: center;
      justify-content: center;
      border: 1px solid #dce2ed;
      border-radius: 9px;
      background: white;
      color: #354156;
      font-size: 13px;
      font-weight: 650;
      text-decoration: none;
    }

    .account-trigger:hover,
    .sign-in-link:hover {
      border-color: #bbc5dc;
      background: #f8f9fc;
      color: #172033;
    }

    @media (max-width: 900px) {
      .site-header { padding: 0 18px; }
      .header-inner { min-height: 66px; gap: 18px; }
      .primary-nav ul { line-height: 64px; }
      .primary-nav li { padding: 0 8px; }
      .primary-nav li::after { inset-inline: 8px; }
    }

    @media (max-width: 640px) {
      .site-header { padding: 0 12px; }
      .header-inner { min-height: 60px; flex-wrap: wrap; gap: 0 12px; }
      .brand { min-height: 60px; font-size: 15px; }
      .brand-mark { width: 30px; height: 30px; border-radius: 9px; }
      .account-actions { margin-left: auto; }
      .primary-nav { order: 2; flex: 0 0 100%; }
      .primary-nav ul { line-height: 48px; }
      .primary-nav li { padding: 0 10px; }
      .primary-nav li::after { inset-inline: 10px; }
      .account-trigger,
      .sign-in-link { min-height: 36px; padding: 0 11px; }
    }
  `]
})
export class HeaderComponent {
  private readonly store = inject(Store);

  isAuthenticated$ = this.store.select(selectIsAuthenticated);
  user$ = this.store.select(selectCurrentUser);

  logout(): void {
    this.store.dispatch(AuthActions.logout());
  }
}
