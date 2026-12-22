import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Store } from '@ngrx/store';
import { selectCurrentUser } from '../../store/auth/auth.selectors';
import {
  ReportService,
  ReportDashboard,
  RevenueReport,
  StockSnapshot
} from '../../core/services/report.service';
import { PagedResult } from '../../core/models/api-response.model';

@Component({
    selector: 'app-reports',
    imports: [CommonModule, FormsModule, DatePipe, DecimalPipe],
    template: `
    <main class="page">
      @if ((user$ | async)?.role?.name === 'ADMIN') {
        <header class="page-header">
          <div>
            <h1>Reports & Analytics</h1>
            <p>Revenue performance and inventory insights</p>
          </div>
          <button class="refresh" (click)="refresh()">Refresh data</button>
        </header>
        <section class="kpis">
          <article class="kpi">
            <span>Today's Revenue</span>
            <strong>{{ dashboard?.todayRevenue ?? 0 | number:'1.2-2' }}</strong>
          </article>
          <article class="kpi">
            <span>This Month's Revenue</span>
            <strong>{{ dashboard?.thisMonthRevenue ?? 0 | number:'1.2-2' }}</strong>
          </article>
          <article class="kpi">
            <span>Today's Orders</span>
            <strong>{{ dashboard?.todayOrders ?? 0 }}</strong>
          </article>
          <article class="kpi warning">
            <span>Low-stock Products</span>
            <strong>{{ dashboard?.lowStockProductCount ?? 0 }}</strong>
          </article>
        </section>
        @if (dashboardError) {
          <p class="error">{{ dashboardError }}</p>
        }
        <section class="panel">
          <div class="section-header">
            <div>
              <h2>Revenue Reports</h2>
              <p>Aggregated revenue, costs and gross profit</p>
            </div>
            <div class="filters">
              <select [(ngModel)]="period" (change)="loadRevenue()">
                <option [ngValue]="0">Daily</option>
                <option [ngValue]="1">Monthly</option>
                <option [ngValue]="2">Yearly</option>
              </select>
              @if (period !== 2) {
                <input
                  [(ngModel)]="periodLabel"
                  [placeholder]="period === 1 ? 'YYYY-MM (optional)' : 'YYYY-MM-DD (optional)'"
                  />
              }
              <button (click)="loadRevenue()">Apply</button>
            </div>
          </div>
          @if (revenueLoading) {
            <p class="loading">Loading revenue reports...</p>
          }
          @if (revenueError) {
            <p class="error">{{ revenueError }}</p>
          }
          @if (!revenueLoading && !revenueError) {
            <div class="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Period</th>
                    <th>Revenue</th>
                    <th>Cost</th>
                    <th>Gross Profit</th>
                    <th>Orders</th>
                    <th>Items Sold</th>
                    <th>Updated</th>
                  </tr>
                </thead>
                <tbody>
                  @for (item of revenue.items; track item) {
                    <tr>
                      <td>{{ item.periodLabel }}</td>
                      <td>{{ item.totalRevenue | number:'1.2-2' }}</td>
                      <td>{{ item.totalCost | number:'1.2-2' }}</td>
                      <td [class.positive]="item.grossProfit >= 0"
                        [class.negative]="item.grossProfit < 0">
                        {{ item.grossProfit | number:'1.2-2' }}
                      </td>
                      <td>{{ item.totalOrders }}</td>
                      <td>{{ item.totalItemsSold }}</td>
                      <td>{{ item.lastUpdatedAt | date:'short' }}</td>
                    </tr>
                  }
                  @if (revenue.items.length === 0) {
                    <tr>
                      <td colspan="7" class="empty">No revenue records found.</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
          @if (revenue.totalPages > 0) {
            <div class="pagination">
              <span>{{ revenue.totalCount }} records · Page {{ revenue.pageNumber }} of {{ revenue.totalPages }}</span>
              <div>
                <button [disabled]="!revenue.hasPreviousPage" (click)="changeRevenuePage(-1)">Previous</button>
                <button [disabled]="!revenue.hasNextPage" (click)="changeRevenuePage(1)">Next</button>
              </div>
            </div>
          }
        </section>
        <section class="panel">
          <div class="section-header">
            <div>
              <h2>Inventory & Stock Snapshots</h2>
              <p>Current stock levels and last 30 days of sales</p>
            </div>
            <div class="filters">
              <button [class.active]="stockMode === 'all'" (click)="setStockMode('all')">All stock</button>
              <button [class.active]="stockMode === 'low'" (click)="setStockMode('low')">Low stock</button>
              <button [class.active]="stockMode === 'top'" (click)="setStockMode('top')">Top selling</button>
            </div>
          </div>
          @if (stockMode === 'all') {
            <div class="stock-filters">
              <input [(ngModel)]="searchTerm" placeholder="Search product or SKU" />
              <input [(ngModel)]="categoryName" placeholder="Category name" />
              <button (click)="applyStockFilters()">Search</button>
              <button class="secondary" (click)="clearStockFilters()">Clear</button>
            </div>
          }
          @if (stockLoading) {
            <p class="loading">Loading inventory snapshots...</p>
          }
          @if (stockError) {
            <p class="error">{{ stockError }}</p>
          }
          @if (!stockLoading && !stockError) {
            <div class="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Product</th>
                    <th>SKU</th>
                    <th>Category</th>
                    <th>Stock</th>
                    <th>Low-stock Threshold</th>
                    <th>Sold (30 days)</th>
                    <th>Last Sold</th>
                    <th>Status</th>
                  </tr>
                </thead>
                <tbody>
                  @for (item of stock.items; track item) {
                    <tr>
                      <td>{{ item.productName }}</td>
                      <td>{{ item.sku }}</td>
                      <td>{{ item.categoryName }}</td>
                      <td>{{ item.stockQuantity }}</td>
                      <td>{{ item.lowStockThreshold }}</td>
                      <td>{{ item.soldLast30Days }}</td>
                      <td>{{ item.lastSoldAt ? (item.lastSoldAt | date:'short') : '—' }}</td>
                      <td>
                        <span class="status" [class.low]="item.isLowStock">
                          {{ item.isLowStock ? 'Low stock' : 'In stock' }}
                        </span>
                      </td>
                    </tr>
                  }
                  @if (stock.items.length === 0) {
                    <tr>
                      <td colspan="8" class="empty">No inventory snapshots found.</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
          @if (stock.totalPages > 0) {
            <div class="pagination">
              <span>{{ stock.totalCount }} products · Page {{ stock.pageNumber }} of {{ stock.totalPages }}</span>
              <div>
                <button [disabled]="!stock.hasPreviousPage" (click)="changeStockPage(-1)">Previous</button>
                <button [disabled]="!stock.hasNextPage" (click)="changeStockPage(1)">Next</button>
              </div>
            </div>
          }
        </section>
        <section class="panel">
          <div class="section-header">
            <div>
              <h2>Top 5 Selling Products</h2>
              <p>Dashboard summary · Last 30 days</p>
            </div>
          </div>
          @if (dashboardLoading) {
            <p class="loading">Loading dashboard...</p>
          }
          @if (!dashboardLoading) {
            <div class="table-wrap">
              <table>
                <thead>
                  <tr><th>Product</th><th>SKU</th><th>Stock</th><th>Sold (30 days)</th></tr>
                </thead>
                <tbody>
                  @for (item of dashboard?.topSellingProducts ?? []; track item) {
                    <tr>
                      <td>{{ item.productName }}</td>
                      <td>{{ item.sku }}</td>
                      <td>{{ item.stockQuantity }}</td>
                      <td>{{ item.soldLast30Days }}</td>
                    </tr>
                  }
                  @if (!dashboard?.topSellingProducts?.length) {
                    <tr>
                      <td colspan="4" class="empty">No top-selling data available.</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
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
    .page{max-width:1400px;margin:30px auto;padding:0 20px;color:#222}
    .page-header,.section-header{display:flex;justify-content:space-between;align-items:center;gap:16px}
    .page-header{margin-bottom:24px}
    h1{font-size:28px;margin:0 0 5px}
    h2{font-size:19px;margin:0 0 5px}
    p{color:#777;margin:0}
    button,select,input{font:inherit;border:1px solid #d9d9d9;border-radius:5px;padding:9px 12px;background:#fff}
    button{cursor:pointer}
    button:disabled{opacity:.45;cursor:not-allowed}
    button.active{background:#1677ff;color:#fff;border-color:#1677ff}
    .refresh,.filters button:last-child,.stock-filters button{background:#1677ff;color:#fff;border-color:#1677ff}
    .secondary{background:#fff!important;color:#333!important;border-color:#d9d9d9!important}
    .kpis{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:16px;margin-bottom:22px}
    .kpi,.panel{background:#fff;border:1px solid #eee;border-radius:9px;padding:20px}
    .kpi span{display:block;color:#777;margin-bottom:12px}
    .kpi strong{font-size:27px}
    .kpi.warning strong{color:#cf8b00}
    .panel{margin-bottom:22px}
    .section-header{margin-bottom:18px}
    .filters,.stock-filters{display:flex;gap:8px;flex-wrap:wrap}
    .filters input{width:190px}
    .stock-filters{margin:0 0 16px}
    .stock-filters input{min-width:190px}
    .table-wrap{overflow-x:auto}
    table{width:100%;border-collapse:collapse;white-space:nowrap}
    th,td{text-align:left;padding:12px 10px;border-bottom:1px solid #eee}
    th{background:#fafafa;color:#555;font-weight:600}
    .status{display:inline-block;padding:4px 9px;border-radius:20px;background:#f6ffed;color:#389e0d}
    .status.low{background:#fff2f0;color:#cf1322}
    .positive{color:#389e0d}.negative{color:#cf1322}
    .pagination{display:flex;justify-content:space-between;align-items:center;gap:12px;margin-top:16px;color:#777}
    .pagination div{display:flex;gap:8px}
    .loading,.empty,.denied{text-align:center;padding:24px;color:#777}
    .error{color:#cf1322;background:#fff2f0;padding:12px;border-radius:5px;margin:12px 0}
    @media(max-width:900px){.kpis{grid-template-columns:repeat(2,minmax(0,1fr))}.section-header{align-items:flex-start;flex-direction:column}}
    @media(max-width:600px){.kpis{grid-template-columns:1fr}.page-header{align-items:flex-start;flex-direction:column}.pagination{align-items:flex-start;flex-direction:column}}
  `]
})
export class ReportsComponent implements OnInit {
  private readonly api = inject(ReportService);
  private readonly store = inject(Store);

  readonly user$ = this.store.select(selectCurrentUser);

  dashboard: ReportDashboard | null = null;
  revenue: PagedResult<RevenueReport> = this.emptyPage();
  stock: PagedResult<StockSnapshot> = this.emptyPage();

  period = 0;
  periodLabel = '';
  stockMode: 'all' | 'low' | 'top' = 'all';
  searchTerm = '';
  categoryName = '';

  dashboardLoading = false;
  revenueLoading = false;
  stockLoading = false;

  dashboardError = '';
  revenueError = '';
  stockError = '';

  ngOnInit(): void {
    this.loadDashboard();
    this.loadRevenue();
    this.loadStock();
  }

  refresh(): void {
    this.loadDashboard();
    this.loadRevenue();
    this.loadStock();
  }

  loadDashboard(): void {
    this.dashboardLoading = true;
    this.dashboardError = '';

    this.api.getDashboard().subscribe({
      next: result => {
        this.dashboard = result;
        this.dashboardLoading = false;
      },
      error: error => {
        this.dashboardError = this.errorMessage(error, 'Failed to load dashboard.');
        this.dashboardLoading = false;
      }
    });
  }

  loadRevenue(pageNumber = 1): void {
    this.revenueLoading = true;
    this.revenueError = '';

    this.api.getRevenue({
      pageNumber,
      pageSize: 20,
      period: this.period,
      periodLabel: this.periodLabel.trim() || undefined,
      sortBy: 'periodlabel',
      isDescending: true
    }).subscribe({
      next: result => {
        this.revenue = result;
        this.revenueLoading = false;
      },
      error: error => {
        this.revenueError = this.errorMessage(error, 'Failed to load revenue reports.');
        this.revenueLoading = false;
      }
    });
  }

  loadStock(pageNumber = 1): void {
    this.stockLoading = true;
    this.stockError = '';

    let request;
    if (this.stockMode === 'low') {
      request = this.api.getLowStock(20);
    } else if (this.stockMode === 'top') {
      request = this.api.getTopSelling(20);
    } else {
      request = this.api.getStockSnapshots({
        pageNumber,
        pageSize: 20,
        searchTerm: this.searchTerm.trim() || undefined,
        categoryName: this.categoryName.trim() || undefined,
        sortBy: 'soldlast30days',
        isDescending: true
      });
    }

    request.subscribe({
      next: result => {
        this.stock = result;
        this.stockLoading = false;
      },
      error: error => {
        this.stockError = this.errorMessage(error, 'Failed to load inventory snapshots.');
        this.stockLoading = false;
      }
    });
  }

  setStockMode(mode: 'all' | 'low' | 'top'): void {
    this.stockMode = mode;
    this.loadStock();
  }

  applyStockFilters(): void {
    this.loadStock();
  }

  clearStockFilters(): void {
    this.searchTerm = '';
    this.categoryName = '';
    this.loadStock();
  }

  changeRevenuePage(direction: number): void {
    this.loadRevenue(this.revenue.pageNumber + direction);
  }

  changeStockPage(direction: number): void {
    this.loadStock(this.stock.pageNumber + direction);
  }

  private errorMessage(error: any, fallback: string): string {
    return error?.error?.message || error?.message || fallback;
  }

  private emptyPage<T>(): PagedResult<T> {
    return {
      items: [],
      pageNumber: 1,
      pageSize: 20,
      totalCount: 0,
      totalPages: 0,
      hasPreviousPage: false,
      hasNextPage: false
    };
  }
}
