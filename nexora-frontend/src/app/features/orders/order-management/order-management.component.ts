import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Store } from '@ngrx/store';
import { Order } from '../../../core/models/order.model';
import { OrderService } from '../../../core/services/order.service';
import { selectCurrentUser } from '../../../store/auth/auth.selectors';

@Component({
    selector: 'app-order-management',
    imports: [CommonModule, FormsModule],
    template: `
    <main class="orders-page">
      <header class="page-header">
        <div>
          <h1>{{ (user$ | async)?.role?.name === 'ADMIN' ? 'Order Management' : 'My Orders' }}</h1>
          <p>{{ (user$ | async)?.role?.name === 'ADMIN'
            ? 'Review customer orders and manage their status.'
          : 'View your order history and order details.' }}</p>
        </div>
        <button (click)="load()">Refresh</button>
      </header>

      <div class="toolbar">
        <input [(ngModel)]="search" placeholder="Search customer name or phone"
          (keyup.enter)="page = 1; load()" />
        <select [(ngModel)]="statusFilter" (change)="page = 1; load()">
          <option value="">All statuses</option>
          <option value="0">New</option>
          <option value="1">Processing</option>
          <option value="2">Shipping</option>
          <option value="3">Completed</option>
          <option value="4">Cancelled</option>
        </select>
        <button (click)="page = 1; load()">Search</button>
      </div>

      @if (error) {
        <div class="notice error">{{ error }}</div>
      }
      @if (success) {
        <div class="notice success">{{ success }}</div>
      }
      @if (loading) {
        <div class="loading">Loading orders...</div>
      }

      @if (!loading) {
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Order</th><th>Customer</th><th>Date</th>
                <th>Items</th><th>Total</th><th>Status</th><th>Payment</th><th>Details</th>
              </tr>
            </thead>
            <tbody>
              @for (order of orders; track order) {
                <tr>
                  <td class="order-id">{{ order.id }}</td>
                  <td>{{ order.customerName }}<small>{{ order.customerPhone }}</small></td>
                  <td>{{ order.createdAt | date:'medium' }}</td>
                  <td>{{ order.items.length }}</td>
                  <td>{{ order.totalAmount | currency:'USD' }}</td>
                  <td><span class="status" [attr.data-status]="order.status">
                  {{ order.status }}</span></td>
                  <td>{{ order.paymentMethod }}</td>
                  <td><button (click)="toggleDetails(order.id)">
                    {{ expandedId === order.id ? 'Hide' : 'View' }}
                  </button></td>
                </tr>
                @if (expandedId === order.id) {
                  <tr>
                    <td colspan="8">
                      <section class="details">
                        <p><strong>Shipping address:</strong> {{ order.shippingAddress }}</p>
                        <h3>Order items</h3>
                        @for (item of order.items; track item) {
                          <div class="item">
                            <span>{{ item.productName }} × {{ item.quantity }}</span>
                            <span>{{ item.totalPrice | currency:'USD' }}</span>
                          </div>
                        }
                        <div class="item total">
                          <strong>Total</strong>
                          <strong>{{ order.totalAmount | currency:'USD' }}</strong>
                        </div>
                        @if ((user$ | async)?.role?.name === 'ADMIN') {
                          <div class="status-editor"
                            >
                            <label>Update status
                              <select [(ngModel)]="statusDraft[order.id]">
                                <option [ngValue]="0">New</option>
                                <option [ngValue]="1">Processing</option>
                                <option [ngValue]="2">Shipping</option>
                                <option [ngValue]="3">Completed</option>
                                <option [ngValue]="4">Cancelled</option>
                              </select>
                            </label>
                            <button class="primary" [disabled]="updatingId === order.id"
                              (click)="updateStatus(order)">
                              {{ updatingId === order.id ? 'Updating...' : 'Update status' }}
                            </button>
                          </div>
                        }
                      </section>
                    </td>
                  </tr>
                }
              }
              @if (orders.length === 0) {
                <tr>
                  <td colspan="8" class="empty">No orders found.</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }

      <footer class="pagination">
        <button [disabled]="page <= 1 || loading" (click)="changePage(page - 1)">
          Previous
        </button>
        <span>Page {{ page }} · {{ total }} orders</span>
        <button [disabled]="page * pageSize >= total || loading"
        (click)="changePage(page + 1)">Next</button>
      </footer>
    </main>
    `,
    styles: [`
    .orders-page{max-width:1250px;margin:32px auto;padding:0 20px;color:#222}
    .page-header,.pagination{display:flex;align-items:center;justify-content:space-between;gap:12px}
    h1{margin:0 0 6px}.page-header p{color:#777;margin:0 0 20px}
    button{border:1px solid #d9d9d9;background:white;border-radius:5px;padding:9px 13px;cursor:pointer}
    button:disabled{opacity:.5;cursor:not-allowed}
    .primary{background:#1677ff;color:white;border-color:#1677ff}
    input,select{padding:10px;border:1px solid #d9d9d9;border-radius:5px}
    .toolbar{display:flex;gap:10px;flex-wrap:wrap;margin:20px 0}
    .toolbar input{flex:1;min-width:200px}
    .table-wrap{overflow-x:auto;background:white;border:1px solid #eee;border-radius:8px}
    table{width:100%;border-collapse:collapse;min-width:950px}
    th,td{text-align:left;padding:13px;border-bottom:1px solid #eee}
    th{background:#fafafa;font-weight:600}
    small{display:block;color:#888;margin-top:4px}
    .order-id{font-family:monospace;max-width:150px;overflow-wrap:anywhere}
    .status{background:#f0f0f0;padding:5px 9px;border-radius:12px}
    .status[data-status="Completed"]{background:#f6ffed;color:#389e0d}
    .status[data-status="Cancelled"]{background:#fff1f0;color:#cf1322}
    .status[data-status="Processing"],.status[data-status="Shipping"]{background:#e6f4ff;color:#0958d9}
    .details{padding:12px 18px;background:#fafafa}
    .item{display:flex;justify-content:space-between;padding:8px 0;border-bottom:1px solid #eee}
    .total{border:0}.status-editor{display:flex;align-items:end;gap:12px;margin-top:18px}
    label{display:flex;flex-direction:column;gap:6px}
    .empty{text-align:center;color:#888;padding:30px}
    .pagination{justify-content:flex-end;margin:18px 0}
    .notice{padding:10px;margin:12px 0;border-radius:5px}
    .error{background:#fff2f0;color:#cf1322}.success{background:#f6ffed;color:#389e0d}
    .loading{text-align:center;padding:30px}
    @media(max-width:650px){.page-header{align-items:flex-start;flex-direction:column}}
  `]
})
export class OrderManagementComponent implements OnInit {
  private readonly api = inject(OrderService);
  private readonly store = inject(Store);
  readonly user$ = this.store.select(selectCurrentUser);

  orders: Order[] = [];
  search = '';
  statusFilter = '';
  page = 1;
  pageSize = 10;
  total = 0;
  loading = false;
  error = '';
  success = '';
  expandedId: string | null = null;
  statusDraft: Record<string, number> = {};
  updatingId: string | null = null;

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading = true;
    this.error = '';
    this.api.getOrders({
      pageNumber: this.page,
      pageSize: this.pageSize,
      searchTerm: this.search.trim() || undefined,
      status: this.statusFilter === '' ? undefined : Number(this.statusFilter),
      sortBy: 'createdAt',
      isDescending: true
    }).subscribe({
      next: result => {
        this.orders = result.items;
        this.total = result.totalCount;
        for (const order of this.orders) {
          this.statusDraft[order.id] = this.statusNumber(order.status);
        }
        this.loading = false;
      },
      error: err => {
        this.error = this.message(err);
        this.loading = false;
      }
    });
  }

  changePage(page: number): void {
    this.page = page;
    this.load();
  }

  toggleDetails(id: string): void {
    this.expandedId = this.expandedId === id ? null : id;
  }

  updateStatus(order: Order): void {
    const status = this.statusDraft[order.id];
    if (status === this.statusNumber(order.status)) {
      this.error = 'Choose a different status first.';
      return;
    }

    this.updatingId = order.id;
    this.error = '';
    this.success = '';

    this.api.updateStatus(order.id, status).subscribe({
      next: () => {
        this.updatingId = null;
        this.success = `Order ${order.id} status updated.`;
        this.load();
      },
      error: err => {
        this.updatingId = null;
        this.error = this.message(err);
      }
    });
  }

  private statusNumber(status: string): number {
    const values: Record<string, number> = {
      New: 0, Processing: 1, Shipping: 2, Completed: 3, Cancelled: 4
    };
    return values[status] ?? 0;
  }

  private message(err: any): string {
    return err?.error?.message || err?.error?.title ||
      err?.message || 'The operation failed. Please try again.';
  }
}
