import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Store } from '@ngrx/store';
import { AggregatorService } from '../../core/services/aggregator.service';
import { selectCurrentUser } from '../../store/auth/auth.selectors';

@Component({
    selector: 'app-admin-overview',
    imports: [CommonModule],
    template: `
    <main class="page admin-overview">
      @if ((user$ | async)?.role?.name === 'ADMIN') {
        <header class="page-header">
          <div>
            <h1>Admin Overview</h1>
            <p>Aggregated management data from Nexora services.</p>
          </div>
          <button class="refresh" (click)="load()">Refresh</button>
        </header>
        @if (loading) {
          <p class="loading">Loading aggregated data...</p>
        }
        @if (error) {
          <p class="error">{{ error }}</p>
        }
        @if (!loading && !error) {
          <section class="grid overview-grid">
            <article class="overview-card">
              <h2>Products</h2>
              <strong>{{ products.total }}</strong>
              <p>Total products</p>
              <ul>
                @for (item of products.items; track item) {
                  <li>
                    {{ item.name || item.productName || item.id }}
                  </li>
                }
              </ul>
            </article>
            <article class="overview-card">
              <h2>Accounts</h2>
              <strong>{{ accounts.total }}</strong>
              <p>Total accounts</p>
              <ul>
                @for (item of accounts.items; track item) {
                  <li>
                    {{ item.username || item.email || item.id }}
                  </li>
                }
              </ul>
            </article>
            <article class="overview-card">
              <h2>Roles</h2>
              <strong>{{ roles.total }}</strong>
              <p>Roles returned</p>
              <ul>
                @for (item of roles.items; track item) {
                  <li>
                    {{ item.name || item.id }}
                  </li>
                }
              </ul>
            </article>
            <article class="overview-card">
              <h2>Permissions</h2>
              <strong>{{ permissions.length }}</strong>
              <p>Permissions returned</p>
              <ul>
                @for (item of permissions.slice(0, 5); track item) {
                  <li>
                    {{ item.name || item.apiPath || item.id }}
                  </li>
                }
              </ul>
            </article>
          </section>
        }
      } @else {
        <section class="denied">
          <h2>Access denied</h2>
          <p>This page is available to administrators only.</p>
        </section>
      }

    </main>
    `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
    .overview-grid {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: 18px;
    }

    .overview-card {
      min-width: 0;
      padding: 24px;
      border: 1px solid #e5e9f0;
      border-radius: 14px;
      background: #fff;
      box-shadow: 0 2px 8px rgb(23 32 51 / 5%);
    }

    .overview-card h2 {
      margin: 0 0 16px;
      font-size: 1.05rem;
      letter-spacing: -.02em;
    }

    .overview-card strong {
      color: #4859d8;
      font-size: 2rem;
      letter-spacing: -.04em;
    }

    .overview-card p {
      margin: 4px 0 16px;
      color: #687386;
    }

    .overview-card ul {
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .overview-card li {
      overflow-wrap: anywhere;
      padding: 9px 0;
      border-top: 1px solid #edf0f5;
    }

    .error {
      padding: 14px 16px;
      border-radius: 10px;
      background: #fff2f0;
      color: #bd3745;
    }

    .loading,
    .denied {
      padding: 48px 24px;
      border: 1px solid #e5e9f0;
      border-radius: 14px;
      background: #fff;
      text-align: center;
    }

    @media (max-width: 650px) {
      .overview-grid { grid-template-columns: 1fr; }
    }
  `]
})
export class AdminOverviewComponent implements OnInit {
  private readonly api = inject(AggregatorService);
  private readonly store = inject(Store);
  readonly user$ = this.store.select(selectCurrentUser);

  products = { total: 0, items: [] as any[] };
  accounts = { total: 0, items: [] as any[] };
  roles = { total: 0, items: [] as any[] };
  permissions: any[] = [];
  loading = false;
  error = '';

  ngOnInit(): void {
    this.load();
  }

  private unwrap(value: any): any {
    return value?.data ?? value;
  }

  private page(value: any): { total: number; items: any[] } {
    const data = this.unwrap(value);
    const result = data?.result ?? data?.items ?? [];
    return {
      total: Number(data?.meta?.total ?? data?.totalCount ?? result.length ?? 0),
      items: Array.isArray(result) ? result : []
    };
  }

  load(): void {
    this.loading = true;
    this.error = '';

    this.api.getAdminOverview().subscribe({
      next: response => {
        const productData = this.unwrap(response.products);
        const accountData = this.unwrap(response.accounts);
        const roleData = this.unwrap(response.roles);

        this.products = this.page(productData?.products ?? productData);
        this.accounts = this.page(accountData?.users ?? accountData);
        this.roles = this.page(roleData?.roles ?? roleData);

        const permissionData = roleData?.permissions;
        this.permissions = Array.isArray(permissionData)
          ? permissionData
          : permissionData?.result ?? [];

        this.loading = false;
      },
      error: err => {
        this.error = err?.error?.message || 'Failed to load aggregated admin data.';
        this.loading = false;
      }
    });
  }
}
