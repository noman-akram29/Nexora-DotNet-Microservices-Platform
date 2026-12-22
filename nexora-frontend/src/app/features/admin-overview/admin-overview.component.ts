import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Store } from '@ngrx/store';
import { AggregatorService } from '../../core/services/aggregator.service';
import { selectCurrentUser } from '../../store/auth/auth.selectors';

@Component({
    selector: 'app-admin-overview',
    imports: [CommonModule],
    template: `
    <main class="page">
      @if ((user$ | async)?.role?.name === 'ADMIN') {
        <header>
          <div>
            <h1>Admin Overview</h1>
            <p>Aggregated management data from Nexora services.</p>
          </div>
          <button (click)="load()">Refresh</button>
        </header>
        @if (loading) {
          <p class="loading">Loading aggregated data...</p>
        }
        @if (error) {
          <p class="error">{{ error }}</p>
        }
        @if (!loading && !error) {
          <section class="grid">
            <article>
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
            <article>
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
            <article>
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
            <article>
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
    .page{max-width:1200px;margin:32px auto;padding:0 20px;color:#222}
    header{display:flex;justify-content:space-between;align-items:center;margin-bottom:24px}
    h1{margin-bottom:5px}header p{color:#777;margin:0}
    button{padding:9px 16px;border:1px solid #ddd;border-radius:5px;background:white;cursor:pointer}
    .grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:18px}
    article{padding:22px;background:white;border:1px solid #eee;border-radius:8px}
    article h2{margin:0 0 12px;font-size:18px}
    article strong{font-size:30px}
    article p{color:#777}
    li{padding:5px 0;overflow-wrap:anywhere}
    .error{color:#cf1322;padding:15px;background:#fff2f0}
    .loading,.denied{text-align:center;padding:40px}
    @media(max-width:650px){.grid{grid-template-columns:1fr}header{align-items:flex-start}}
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
