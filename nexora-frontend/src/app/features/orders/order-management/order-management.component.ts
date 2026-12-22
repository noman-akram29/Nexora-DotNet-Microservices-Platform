import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, NgForm } from '@angular/forms';
import { Store } from '@ngrx/store';
import { take } from 'rxjs';
import { CreateOrderRequest, Order } from '../../../core/models/order.model';
import { Product } from '../../../core/models/product.model';
import { AggregatorProfileService } from '../../../core/services/aggregator-profile.service';
import { OrderService } from '../../../core/services/order.service';
import { ProductService } from '../../../core/services/product.service';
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
        <div class="header-actions">
          @if ((user$ | async)?.role?.name !== 'ADMIN') {
            <button class="primary" (click)="openCreateOrder()">Create order</button>
          }
          <button (click)="load()">Refresh</button>
        </div>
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

      @if (createOpen) {
        <div class="modal-backdrop" (click)="closeCreateOrder()">
          <section class="order-modal" role="dialog" aria-modal="true"
            aria-labelledby="create-order-title" (click)="$event.stopPropagation()">
            <header class="modal-header">
              <div>
                <h2 id="create-order-title">Create an order</h2>
                <p>Choose products and confirm your delivery details.</p>
              </div>
              <button type="button" aria-label="Close" [disabled]="creating"
                (click)="closeCreateOrder()">×</button>
            </header>

            @if (createError) {
              <div class="notice error">{{ createError }}</div>
            }
            @if (productsLoading || profileLoading) {
              <div class="loading">Loading products and saved details...</div>
            }

            <form #orderForm="ngForm" (ngSubmit)="createOrder(orderForm)">
              <div class="form-grid">
                <label>Customer name
                  <input name="customerName" [(ngModel)]="customerName" maxlength="100">
                </label>
                <label>Phone
                  <input name="customerPhone" [(ngModel)]="customerPhone"
                    required maxlength="15" autocomplete="tel">
                </label>
              </div>
              <label>Shipping address
                <textarea name="shippingAddress" [(ngModel)]="shippingAddress"
                  required maxlength="255" rows="2" autocomplete="street-address"></textarea>
              </label>
              <div class="form-grid">
                <label>Payment method
                  <select name="paymentMethod" [(ngModel)]="paymentMethod">
                    <option [ngValue]="0">Cash on delivery (COD)</option>
                    <option [ngValue]="1">Bank transfer</option>
                    <option [ngValue]="2">VNPay</option>
                    <option [ngValue]="3">Momo</option>
                  </select>
                </label>
                <label>Order note (optional)
                  <input name="note" [(ngModel)]="orderNote" maxlength="500">
                </label>
              </div>

              <div class="add-item">
                <label>Product
                  <select name="selectedProduct" [(ngModel)]="selectedProductId">
                    <option value="">Select a product</option>
                    @for (product of availableProducts; track product.id) {
                      <option [value]="product.id">
                        {{ product.name }} · {{ product.price | currency:'USD' }}
                        ({{ product.stockQuantity }} in stock)
                      </option>
                    }
                  </select>
                </label>
                <label class="quantity-field">Qty
                  <input name="itemQuantity" type="number" min="1"
                    [max]="selectedProduct?.stockQuantity ?? 1"
                    [(ngModel)]="itemQuantity">
                </label>
                <button type="button" (click)="addOrderItem()"
                  [disabled]="!selectedProduct || productsLoading || creating">
                  Add item
                </button>
              </div>

              @if (availableProducts.length === 0 && !productsLoading) {
                <p class="empty-products">No in-stock products are available right now.</p>
              }

              @if (draftItems.length > 0) {
                <div class="draft-items">
                  @for (item of draftItems; track item.product.id) {
                    <div class="draft-item">
                      <div class="draft-product">
                        <strong>{{ item.product.name }}</strong>
                        <small>{{ item.product.price | currency:'USD' }} each</small>
                      </div>
                      <input type="number" min="1" [max]="item.product.stockQuantity"
                        aria-label="Quantity"
                        [(ngModel)]="item.quantity"
                        [ngModelOptions]="{standalone: true}">
                      <strong>{{ item.product.price * item.quantity | currency:'USD' }}</strong>
                      <button type="button" aria-label="Remove item"
                        [disabled]="creating" (click)="removeOrderItem(item.product.id)">Remove</button>
                    </div>
                  }
                  <div class="draft-total">
                    <strong>Estimated total</strong>
                    <strong>{{ orderTotal | currency:'USD' }}</strong>
                  </div>
                  <small class="total-hint">Final prices and stock are confirmed when the order is submitted.</small>
                </div>
              }

              <footer class="modal-actions">
                <button type="button" [disabled]="creating" (click)="closeCreateOrder()">
                  Cancel
                </button>
                <button class="primary" type="submit"
                  [disabled]="creating || productsLoading || profileLoading || draftItems.length === 0">
                  {{ creating ? 'Creating order...' : 'Create order' }}
                </button>
              </footer>
            </form>
          </section>
        </div>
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
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
    .orders-page{max-width:1250px;margin:32px auto;padding:0 20px;color:#222}
    .page-header,.pagination{display:flex;align-items:center;justify-content:space-between;gap:12px}
    .header-actions{display:flex;gap:8px}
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
    .modal-backdrop{position:fixed;inset:0;z-index:1000;background:#0007;display:flex;
      align-items:center;justify-content:center;padding:20px;overflow-y:auto}
    .order-modal{background:#fff;border-radius:12px;padding:24px;width:min(760px,100%);
      max-height:calc(100vh - 40px);overflow-y:auto;box-shadow:0 16px 48px #0003}
    .modal-header{display:flex;justify-content:space-between;align-items:flex-start;gap:12px}
    .modal-header h2{margin:0 0 6px}.modal-header p{margin:0 0 18px;color:#777}
    .order-modal form>label,.form-grid label,.add-item label{display:flex;flex-direction:column;
      gap:6px;margin-bottom:14px;font-weight:500}
    .order-modal input,.order-modal select,.order-modal textarea{width:100%;min-width:0;
      box-sizing:border-box;padding:10px;border:1px solid #d9d9d9;border-radius:5px;font:inherit}
    .form-grid{display:grid;grid-template-columns:1fr 1fr;gap:12px}
    .add-item{display:grid;grid-template-columns:minmax(0,1fr) 90px auto;align-items:end;gap:10px}
    .quantity-field{max-width:90px}
    .draft-items{border:1px solid #eee;border-radius:8px;padding:0 12px;margin:6px 0 18px}
    .draft-item{display:grid;grid-template-columns:minmax(0,1fr) 72px auto auto;align-items:center;
      gap:12px;padding:12px 0;border-bottom:1px solid #eee}
    .draft-product{display:flex;flex-direction:column;gap:4px}.draft-product small,.total-hint{color:#888}
    .draft-total{display:flex;justify-content:space-between;padding:12px 0}
    .total-hint{display:block;padding-bottom:12px}
    .modal-actions{display:flex;justify-content:flex-end;gap:10px;margin-top:18px}
    .empty-products{color:#888;text-align:center;padding:12px}
    @media(max-width:650px){.page-header{align-items:flex-start;flex-direction:column}
      .form-grid{grid-template-columns:1fr;gap:0}
      .add-item{grid-template-columns:minmax(0,1fr) 72px}
      .add-item>button{grid-column:1/-1}
      .draft-item{grid-template-columns:minmax(0,1fr) 58px auto}
      .draft-item>button{grid-column:1/-1}}
  `]
})
export class OrderManagementComponent implements OnInit {
  private readonly api = inject(OrderService);
  private readonly productsApi = inject(ProductService);
  private readonly profileApi = inject(AggregatorProfileService);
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
  createOpen = false;
  productsLoading = false;
  profileLoading = false;
  creating = false;
  createError = '';
  availableProducts: Product[] = [];
  selectedProductId = '';
  itemQuantity = 1;
  draftItems: { product: Product; quantity: number }[] = [];
  customerName = '';
  customerPhone = '';
  shippingAddress = '';
  paymentMethod = 0;
  orderNote = '';

  get selectedProduct(): Product | undefined {
    return this.availableProducts.find(product => product.id === this.selectedProductId);
  }

  get orderTotal(): number {
    return this.draftItems.reduce(
      (total, item) => total + item.product.price * item.quantity, 0
    );
  }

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

  openCreateOrder(): void {
    this.createOpen = true;
    this.createError = '';
    this.success = '';
    this.availableProducts = [];
    this.draftItems = [];
    this.selectedProductId = '';
    this.itemQuantity = 1;
    this.customerPhone = '';
    this.shippingAddress = '';
    this.orderNote = '';
    this.paymentMethod = 0;
    this.profileLoading = true;
    this.productsLoading = true;

    this.store.select(selectCurrentUser).pipe(take(1)).subscribe(user => {
      this.customerName = user?.username ?? '';
    });

    this.productsApi.getProducts({ pageNumber: 1, pageSize: 100, status: 0 }).subscribe({
      next: result => {
        this.availableProducts = result.items.filter(
          product => !product.isDeleted && product.status === 0 && product.stockQuantity > 0
        );
        this.productsLoading = false;
      },
      error: err => {
        this.createError = this.message(err);
        this.productsLoading = false;
      }
    });

    this.profileApi.getProfile().subscribe({
      next: response => {
        const profile = response?.data ?? response;
        this.customerName = profile?.fullName ?? this.customerName;
        this.customerPhone = profile?.phone ?? '';
        this.shippingAddress = profile?.address ?? '';
        this.profileLoading = false;
      },
      error: err => {
        this.createError = this.message(err);
        this.profileLoading = false;
      }
    });
  }

  closeCreateOrder(): void {
    if (!this.creating) this.createOpen = false;
  }

  addOrderItem(): void {
    const product = this.selectedProduct;
    const quantity = Number(this.itemQuantity);
    if (!product || !Number.isInteger(quantity) || quantity < 1 ||
        quantity > product.stockQuantity) {
      this.createError = 'Choose an available product and a valid quantity.';
      return;
    }

    const existing = this.draftItems.find(item => item.product.id === product.id);
    if (existing) {
      if (existing.quantity + quantity > product.stockQuantity) {
        this.createError = `Only ${product.stockQuantity} units of ${product.name} are in stock.`;
        return;
      }
      existing.quantity += quantity;
    } else {
      this.draftItems = [...this.draftItems, { product, quantity }];
    }

    this.createError = '';
    this.selectedProductId = '';
    this.itemQuantity = 1;
  }

  removeOrderItem(productId: string): void {
    this.draftItems = this.draftItems.filter(item => item.product.id !== productId);
  }

  createOrder(form: NgForm): void {
    this.createError = '';
    if (form.invalid) {
      this.createError = 'Enter a phone number and shipping address to continue.';
      return;
    }
    if (!this.customerPhone.trim() || !this.shippingAddress.trim()) {
      this.createError = 'Phone number and shipping address cannot be blank.';
      return;
    }
    if (this.draftItems.length === 0) {
      this.createError = 'Add at least one product to the order.';
      return;
    }
    if (this.draftItems.some(item =>
      !Number.isInteger(item.quantity) || item.quantity < 1 ||
      item.quantity > item.product.stockQuantity
    )) {
      this.createError = 'Check item quantities against the available stock.';
      return;
    }

    const request: CreateOrderRequest = {
      customerName: this.customerName.trim(),
      customerPhone: this.customerPhone.trim(),
      shippingAddress: this.shippingAddress.trim(),
      paymentMethod: Number(this.paymentMethod),
      shippingFee: 0,
      note: this.orderNote.trim(),
      items: this.draftItems.map(({ product, quantity }) => ({
        productId: product.id,
        productName: product.name,
        quantity,
        unitPrice: product.price
      }))
    };

    this.creating = true;
    this.api.createOrder(request).subscribe({
      next: order => {
        this.creating = false;
        this.createOpen = false;
        this.success = `Order ${order.id} created successfully.`;
        this.page = 1;
        this.load();
      },
      error: err => {
        this.createError = this.message(err);
        this.creating = false;
      }
    });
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
