import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Store } from '@ngrx/store';
import { Payment, PaymentFilter } from '../../../core/models/payment.model';
import { PaymentService } from '../../../core/services/payment.service';
import { selectCurrentUser } from '../../../store/auth/auth.selectors';

@Component({
    selector: 'app-payment-management',
    imports: [CommonModule, FormsModule],
    template: `
    @if ((user$ | async)?.role?.name === 'ADMIN') {
      <main class="payments-page">
        <header class="page-header">
          <div>
            <h1>Payment Management</h1>
            <p>Review transactions, confirm manual payments, and process refunds.</p>
          </div>
          <button (click)="load()">Refresh</button>
        </header>
        <div class="toolbar">
          <input [(ngModel)]="orderId" placeholder="Filter by Order ID" />
          <select [(ngModel)]="method">
            <option value="">All methods</option>
            <option value="0">COD</option>
            <option value="1">Bank Transfer</option>
            <option value="2">VNPay</option>
            <option value="3">Momo</option>
          </select>
          <select [(ngModel)]="status">
            <option value="">All statuses</option>
            <option value="0">Pending</option>
            <option value="1">Success</option>
            <option value="2">Failed</option>
            <option value="3">Refunded</option>
            <option value="4">Cancelled</option>
          </select>
          <button class="primary" (click)="page = 1; load()">Apply filters</button>
          <button (click)="clearFilters()">Clear</button>
        </div>
        @if (error) {
          <div class="notice error">{{ error }}</div>
        }
        @if (success) {
          <div class="notice success">{{ success }}</div>
        }
        @if (loading) {
          <div class="loading">Loading payments...</div>
        }
        @if (!loading) {
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Transaction</th><th>Order</th><th>Method</th>
                  <th>Amount</th><th>Refunded</th><th>Status</th>
                  <th>Date</th><th>Actions</th>
                </tr>
              </thead>
              <tbody>
                @for (payment of payments; track payment) {
                  <tr>
                    <td class="id">{{ payment.id }}</td>
                    <td class="id">{{ payment.orderId }}</td>
                    <td>{{ methodName(payment.method) }}</td>
                    <td>{{ payment.amount | currency:'USD' }}</td>
                    <td>{{ payment.refundedAmount | currency:'USD' }}</td>
                    <td><span class="status" [attr.data-status]="payment.status">
                    {{ payment.status }}</span></td>
                    <td>{{ payment.createdAt | date:'short' }}</td>
                    <td class="actions">
                      <button (click)="toggleDetails(payment)">Details</button>
                      @if (payment.status === 'Pending' &&
                        (payment.method === 'COD' || payment.method === 'BankTransfer')) {
                        <button class="primary"
                          [disabled]="busyId === payment.id"
                        (click)="confirm(payment)">Confirm</button>
                      }
                    </td>
                  </tr>
                  @if (expandedId === payment.id) {
                    <tr>
                      <td colspan="8">
                        <section class="details">
                          <p><strong>Customer:</strong> {{ payment.customerId || 'N/A' }}</p>
                          <p><strong>Gateway transaction:</strong>
                        {{ payment.gatewayTransactionId || 'N/A' }}</p>
                        <p><strong>Paid at:</strong>
                      {{ payment.paidAt ? (payment.paidAt | date:'medium') : 'N/A' }}</p>
                      <p><strong>Refunded at:</strong>
                    {{ payment.refundedAt ? (payment.refundedAt | date:'medium') : 'N/A' }}</p>
                    @if (payment.failureReason) {
                      <p>
                        <strong>Note / reason:</strong> {{ payment.failureReason }}
                      </p>
                    }
                    @if (payment.status === 'Success' &&
                      payment.amount > payment.refundedAmount) {
                      <div class="refund"
                        >
                        <label>
                          Refund amount
                          <input type="number" min="0.01" step="0.01"
                            [max]="payment.amount - payment.refundedAmount"
                            [(ngModel)]="refundAmounts[payment.id]" />
                        </label>
                        <label>
                          Note
                          <input [(ngModel)]="refundNotes[payment.id]"
                            placeholder="Optional refund note" />
                        </label>
                        <span>Remaining:
                        {{ payment.amount - payment.refundedAmount | currency:'USD' }}</span>
                        <button class="danger" [disabled]="busyId === payment.id"
                          (click)="refund(payment)">
                          Process refund
                        </button>
                      </div>
                    }
                  </section>
                </td>
              </tr>
            }
          }
          @if (payments.length === 0) {
            <tr>
              <td colspan="8" class="empty">No payments found.</td>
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
      <span>Page {{ page }} · {{ total }} payments</span>
      <button [disabled]="page * pageSize >= total || loading"
      (click)="changePage(page + 1)">Next</button>
    </footer>
    </main>
    } @else {
      <main class="payments-page"><h2>Administrator access required.</h2></main>
    }

    `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
    .payments-page{max-width:1350px;margin:32px auto;padding:0 20px;color:#222}
    .page-header,.pagination{display:flex;align-items:center;justify-content:space-between;gap:12px}
    h1{margin:0 0 6px}.page-header p{color:#777;margin:0 0 20px}
    button{border:1px solid #d9d9d9;background:white;border-radius:5px;padding:9px 12px;cursor:pointer}
    button:disabled{opacity:.5;cursor:not-allowed}
    .primary{background:#1677ff;color:white;border-color:#1677ff}
    .danger{background:#cf1322;color:white;border-color:#cf1322}
    input,select{padding:10px;border:1px solid #d9d9d9;border-radius:5px;min-width:130px}
    .toolbar{display:flex;gap:10px;flex-wrap:wrap;margin:20px 0}
    .table-wrap{overflow-x:auto;background:white;border:1px solid #eee;border-radius:8px}
    table{width:100%;border-collapse:collapse;min-width:1050px}
    th,td{text-align:left;padding:12px;border-bottom:1px solid #eee}
    th{background:#fafafa;font-weight:600}
    .id{font-family:monospace;max-width:145px;overflow-wrap:anywhere}
    .actions{display:flex;gap:6px;flex-wrap:wrap}
    .status{background:#f0f0f0;padding:5px 9px;border-radius:12px}
    .status[data-status="Success"]{background:#f6ffed;color:#389e0d}
    .status[data-status="Refunded"]{background:#fff7e6;color:#d48806}
    .status[data-status="Failed"],.status[data-status="Cancelled"]{background:#fff1f0;color:#cf1322}
    .details{padding:14px 18px;background:#fafafa}
    .refund{display:flex;align-items:end;gap:12px;flex-wrap:wrap;margin-top:18px}
    label{display:flex;flex-direction:column;gap:6px}
    .empty{text-align:center;color:#888;padding:30px}
    .pagination{justify-content:flex-end;margin:18px 0}
    .notice{padding:10px;margin:12px 0;border-radius:5px}
    .error{background:#fff2f0;color:#cf1322}.success{background:#f6ffed;color:#389e0d}
    .loading{text-align:center;padding:30px}
    @media(max-width:650px){.page-header{align-items:flex-start;flex-direction:column}}
  `]
})
export class PaymentManagementComponent implements OnInit {
  private readonly api = inject(PaymentService);
  private readonly store = inject(Store);
  readonly user$ = this.store.select(selectCurrentUser);

  payments: Payment[] = [];
  page = 1;
  pageSize = 10;
  total = 0;
  orderId = '';
  method = '';
  status = '';
  loading = false;
  error = '';
  success = '';
  expandedId: string | null = null;
  busyId: string | null = null;
  refundAmounts: Record<string, number | null> = {};
  refundNotes: Record<string, string> = {};

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading = true;
    this.error = '';

    const filter: PaymentFilter = {
      pageNumber: this.page,
      pageSize: this.pageSize,
      sortBy: 'createdAt',
      isDescending: true,
      orderId: this.orderId.trim() || undefined,
      method: this.method || undefined,
      status: this.status || undefined
    };

    this.api.getPayments(filter).subscribe({
      next: result => {
        this.payments = result.items;
        this.total = result.totalCount;
        this.loading = false;
      },
      error: err => {
        this.error = this.message(err);
        this.loading = false;
      }
    });
  }

  clearFilters(): void {
    this.orderId = '';
    this.method = '';
    this.status = '';
    this.page = 1;
    this.load();
  }

  changePage(page: number): void {
    this.page = page;
    this.load();
  }

  toggleDetails(payment: Payment): void {
    this.expandedId = this.expandedId === payment.id ? null : payment.id;
  }

  confirm(payment: Payment): void {
    if (!confirm(`Confirm payment ${payment.id}?`)) return;

    this.busyId = payment.id;
    this.error = '';
    this.success = '';

    this.api.confirm(payment.id).subscribe({
      next: () => {
        this.busyId = null;
        this.success = 'Payment confirmed successfully.';
        this.load();
      },
      error: err => {
        this.busyId = null;
        this.error = this.message(err);
      }
    });
  }

  refund(payment: Payment): void {
    const amount = Number(this.refundAmounts[payment.id]);
    const remaining = payment.amount - payment.refundedAmount;

    if (!Number.isFinite(amount) || amount < 0.01 || amount > remaining) {
      this.error = `Enter a refund amount between 0.01 and ${remaining.toFixed(2)}.`;
      return;
    }

    if (!confirm(`Refund ${amount.toFixed(2)} for this payment?`)) return;

    this.busyId = payment.id;
    this.error = '';
    this.success = '';

    this.api.refund(payment.id, amount, this.refundNotes[payment.id]).subscribe({
      next: () => {
        this.busyId = null;
        this.success = 'Refund processed successfully.';
        this.load();
      },
      error: err => {
        this.busyId = null;
        this.error = this.message(err);
      }
    });
  }

  methodName(method: string): string {
    const names: Record<string, string> = {
      COD: 'COD', BankTransfer: 'Bank Transfer', VNPay: 'VNPay', Momo: 'Momo',
      '0': 'COD', '1': 'Bank Transfer', '2': 'VNPay', '3': 'Momo'
    };
    return names[method] ?? method;
  }

  private message(err: any): string {
    return err?.error?.message || err?.error?.title ||
      err?.message || 'The operation failed. Please try again.';
  }
}
