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
    <nz-header style="background:#001529;padding:0 24px;display:flex;align-items:center;justify-content:space-between;">
      <div style="display:flex;align-items:center;gap:32px;">
        <a routerLink="/" style="color:#fff;font-size:20px;font-weight:600;text-decoration:none;">
          Nexora Shop
        </a>
        <ul nz-menu nzTheme="dark" nzMode="horizontal" style="line-height:64px;border:none;">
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
            <li nz-menu-item routerLink="/admin/reports" routerLinkActive="ant-menu-item-selected">Reports</li>
            <li nz-menu-item routerLink="/admin/payments" routerLinkActive="ant-menu-item-selected">
              Payments
            </li>
          }
        </ul>
      </div>

      <div>
        @if (isAuthenticated$ | async) {
          <button nz-button nzType="text" style="color:#fff;" nz-dropdown [nzDropdownMenu]="userMenu">
            {{ (user$ | async)?.username || (user$ | async)?.email || 'Account' }}
          </button>
          <nz-dropdown-menu #userMenu="nzDropdownMenu">
            <ul nz-menu>
              <li nz-menu-item routerLink="/profile">My Profile</li>
              <li nz-menu-item (click)="logout()">Logout</li>
            </ul>
          </nz-dropdown-menu>
        } @else {
          <a routerLink="/auth/login">
            <button nz-button nzType="primary">Sign In</button>
          </a>
        }
      </div>
    </nz-header>
  `
})
export class HeaderComponent {
  private readonly store = inject(Store);

  isAuthenticated$ = this.store.select(selectIsAuthenticated);
  user$ = this.store.select(selectCurrentUser);

  logout(): void {
    this.store.dispatch(AuthActions.logout());
  }
}
