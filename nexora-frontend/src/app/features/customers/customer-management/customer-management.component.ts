import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Store } from '@ngrx/store';
import { Customer } from '../../../core/models/customer.model';
import { CustomerService } from '../../../core/services/customer.service';
import { selectCurrentUser } from '../../../store/auth/auth.selectors';

@Component({
    selector: 'app-customer-management',
    imports: [CommonModule, FormsModule],
    template: `
    <main class="admin-page">
      @if ((user$ | async)?.role?.name === 'ADMIN') {
        <header class="page-header">
          <div>
            <h1>Customer Management</h1>
            <p>Manage customer profiles, account status and balances.</p>
          </div>
          <button class="primary" (click)="openCreate()">+ Add Customer</button>
        </header>
        <div class="toolbar">
          <input [(ngModel)]="search" placeholder="Search name, phone or email"
            (keyup.enter)="page = 1; load()" />
          <select [(ngModel)]="statusFilter" (change)="page = 1; load()">
            <option value="">All statuses</option>
            <option value="0">Active</option>
            <option value="1">Blocked</option>
          </select>
          <select [(ngModel)]="sortBy" (change)="page = 1; load()">
            <option value="createdAt">Date created</option>
            <option value="fullName">Name</option>
            <option value="phone">Phone</option>
            <option value="email">Email</option>
            <option value="totalSpent">Total spent</option>
            <option value="debtAmount">Debt</option>
          </select>
          <button (click)="descending = !descending; page = 1; load()">
            {{ descending ? 'Descending' : 'Ascending' }}
          </button>
          <button (click)="page = 1; load()">Search</button>
        </div>
        @if (error) {
          <div class="notice error">{{ error }}</div>
        }
        @if (success) {
          <div class="notice success">{{ success }}</div>
        }
        @if (loading) {
          <div class="loading">Loading customers...</div>
        }
        @if (!loading) {
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Customer</th><th>Phone</th><th>Email</th>
                  <th>Total spent</th><th>Debt</th><th>Status</th><th>Actions</th>
                </tr>
              </thead>
              <tbody>
                @for (customer of customers; track customer) {
                  <tr>
                    <td>
                      <div class="customer-cell">
                        @if (customer.avatarUrl) {
                          <img [src]="customer.avatarUrl"
                            [alt]="customer.fullName" />
                        }
                        <span>{{ customer.fullName }}</span>
                      </div>
                    </td>
                    <td>{{ customer.phone }}</td>
                    <td>{{ customer.email || '—' }}</td>
                    <td>{{ customer.totalSpent | currency:'USD' }}</td>
                    <td>{{ customer.debtAmount | currency:'USD' }}</td>
                    <td>
                      <span class="status" [class.active]="customer.status === 0">
                        {{ statusName(customer.status) }}
                      </span>
                    </td>
                    <td class="actions">
                      <button (click)="edit(customer)">Edit</button>
                      <button (click)="changeStatus(customer)">
                        {{ customer.status === 0 ? 'Block' : 'Unblock' }}
                      </button>
                      <button class="danger" (click)="remove(customer)">Delete</button>
                    </td>
                  </tr>
                }
                @if (customers.length === 0) {
                  <tr>
                    <td colspan="7" class="empty">No customers found.</td>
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
          <span>Page {{ page }} · {{ total }} customers</span>
          <button [disabled]="page * pageSize >= total || loading"
          (click)="changePage(page + 1)">Next</button>
        </footer>
        @if (editorOpen) {
          <section class="editor">
            <div class="editor-heading">
              <h2>{{ editingId ? 'Edit Customer' : 'Create Customer' }}</h2>
              <button type="button" (click)="closeEditor()">✕</button>
            </div>
            <form #customerForm="ngForm" (ngSubmit)="save()" novalidate>
              <div class="form-grid">
                <label>Full name *
                  <input name="fullName" [(ngModel)]="form.fullName"
                    required maxlength="100" />
                </label>
                <label>Phone *
                  <input name="phone" [(ngModel)]="form.phone"
                    required maxlength="15" />
                </label>
                <label>Email
                  <input type="email" name="email" [(ngModel)]="form.email"
                    maxlength="100" />
                </label>
                <label>Address
                  <input name="address" [(ngModel)]="form.address" maxlength="255" />
                </label>
              </div>
              <label class="full">Customer avatar
                <input type="file" accept="image/jpeg,image/png,image/webp,image/gif"
                  (change)="uploadAvatar($event)" />
              </label>
              @if (form.avatarUrl) {
                <div class="image-preview">
                  <img [src]="form.avatarUrl" alt="Customer avatar preview" />
                  <button type="button" (click)="form.avatarUrl = ''">Remove avatar</button>
                </div>
              }
              @if (formError) {
                <div class="notice error">{{ formError }}</div>
              }
              <div class="editor-actions">
                <button type="button" (click)="closeEditor()">Cancel</button>
                <button class="primary" type="submit"
                  [disabled]="customerForm.invalid || saving || uploading">
                  {{ saving ? 'Saving...' : (editingId ? 'Save Changes' : 'Create Customer') }}
                </button>
              </div>
            </form>
          </section>
        }
      } @else {
        <section class="access-denied">
          <h2>Access denied</h2>
          <p>Customer management is available to administrators only.</p>
        </section>
      }

    </main>
    `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
    .admin-page{max-width:1200px;margin:32px auto;padding:0 20px;color:#222}
    .page-header,.editor-heading,.editor-actions,.pagination{display:flex;align-items:center;justify-content:space-between;gap:12px}
    h1{margin:0 0 6px}.page-header p{color:#777;margin:0 0 20px}
    button{border:1px solid #d9d9d9;background:white;border-radius:5px;padding:9px 13px;cursor:pointer}
    button:disabled{opacity:.5;cursor:not-allowed}.primary{background:#1677ff;color:white;border-color:#1677ff}
    .danger{color:#cf1322}.toolbar{display:flex;gap:10px;flex-wrap:wrap;margin:20px 0}
    input,select{padding:10px;border:1px solid #d9d9d9;border-radius:5px;min-width:0}
    .toolbar input{flex:1;min-width:200px}
    .table-wrap{overflow-x:auto;background:white;border:1px solid #eee;border-radius:8px}
    table{width:100%;border-collapse:collapse;min-width:900px}
    th,td{text-align:left;padding:13px;border-bottom:1px solid #eee}
    th{background:#fafafa;font-weight:600}
    .customer-cell{display:flex;align-items:center;gap:10px}
    .customer-cell img{width:40px;height:40px;object-fit:cover;border-radius:50%}
    .actions{white-space:nowrap}.actions button{margin-right:5px}
    .status{background:#fff1f0;color:#cf1322;padding:4px 8px;border-radius:12px}
    .status.active{background:#f6ffed;color:#389e0d}
    .empty{text-align:center;color:#888;padding:30px}
    .pagination{justify-content:flex-end;margin:18px 0}
    .notice{padding:10px;margin:12px 0;border-radius:5px}
    .error{background:#fff2f0;color:#cf1322}.success{background:#f6ffed;color:#389e0d}
    .editor{margin:25px 0;padding:22px;border:1px solid #ddd;border-radius:8px;background:#fff}
    .editor-heading{margin-bottom:20px}.editor-heading h2{margin:0}
    .form-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:15px}
    label{display:flex;flex-direction:column;gap:7px;font-weight:500;margin-bottom:14px}
    label input{width:100%;box-sizing:border-box;font-weight:400}
    .full{display:flex}.image-preview{display:flex;align-items:center;gap:12px;margin:10px 0 20px}
    .image-preview img{width:90px;height:90px;object-fit:cover;border-radius:50%}
    .editor-actions{justify-content:flex-end;margin-top:18px}
    .loading,.access-denied{text-align:center;padding:30px}
    @media(max-width:650px){.form-grid{grid-template-columns:1fr}.page-header{align-items:flex-start;flex-direction:column}}
  `]
})
export class CustomerManagementComponent implements OnInit {
  private readonly api = inject(CustomerService);
  private readonly store = inject(Store);
  readonly user$ = this.store.select(selectCurrentUser);

  customers: Customer[] = [];
  search = '';
  statusFilter = '';
  sortBy = 'createdAt';
  descending = true;
  page = 1;
  pageSize = 10;
  total = 0;
  loading = false;
  saving = false;
  uploading = false;
  editorOpen = false;
  editingId: string | null = null;
  error = '';
  success = '';
  formError = '';

  form = this.emptyForm();

  ngOnInit(): void {
    this.load();
  }

  private emptyForm() {
    return { fullName: '', phone: '', email: '', address: '', avatarUrl: '' };
  }

  load(): void {
    this.loading = true;
    this.error = '';
    this.api.getCustomers({
      searchTerm: this.search.trim() || undefined,
      status: this.statusFilter === '' ? undefined : Number(this.statusFilter),
      pageNumber: this.page,
      pageSize: this.pageSize,
      sortBy: this.sortBy,
      isDescending: this.descending
    }).subscribe({
      next: result => {
        this.customers = result.items;
        this.total = result.totalCount;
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

  statusName(status: number): string {
    return status === 0 ? 'Active' : 'Blocked';
  }

  openCreate(): void {
    this.editingId = null;
    this.form = this.emptyForm();
    this.formError = '';
    this.editorOpen = true;
  }

  edit(customer: Customer): void {
    this.editingId = customer.id;
    this.form = {
      fullName: customer.fullName,
      phone: customer.phone,
      email: customer.email ?? '',
      address: customer.address ?? '',
      avatarUrl: customer.avatarUrl ?? ''
    };
    this.formError = '';
    this.editorOpen = true;
  }

  closeEditor(): void {
    this.editorOpen = false;
    this.editingId = null;
  }

  uploadAvatar(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;

    const allowed = ['image/jpeg', 'image/png', 'image/webp', 'image/gif'];
    if (!allowed.includes(file.type)) {
      this.formError = 'Only JPG, PNG, WEBP and GIF images are accepted.';
      input.value = '';
      return;
    }

    this.uploading = true;
    this.formError = '';
    this.api.uploadAvatar(file).subscribe({
      next: url => {
        this.form.avatarUrl = url;
        this.uploading = false;
      },
      error: err => {
        this.formError = this.message(err);
        this.uploading = false;
      }
    });
  }

  save(): void {
    this.formError = '';
    if (!this.form.fullName.trim() || !this.form.phone.trim()) {
      this.formError = 'Full name and phone are required.';
      return;
    }

    const request = {
      fullName: this.form.fullName.trim(),
      phone: this.form.phone.trim(),
      email: this.form.email.trim(),
      address: this.form.address.trim(),
      avatarUrl: this.form.avatarUrl || undefined
    };

    this.saving = true;
    const operation = this.editingId
      ? this.api.updateCustomer(this.editingId, request)
      : this.api.createCustomer(request);

    operation.subscribe({
      next: () => {
        this.saving = false;
        this.closeEditor();
        this.success = this.editingId ? 'Customer updated.' : 'Customer created.';
        this.load();
      },
      error: err => {
        this.formError = this.message(err);
        this.saving = false;
      }
    });
  }

  changeStatus(customer: Customer): void {
    const status = customer.status === 0 ? 1 : 0;
    const action = status === 1 ? 'block' : 'unblock';
    if (!confirm(`Are you sure you want to ${action} "${customer.fullName}"?`)) return;

    this.api.updateCustomerStatus(customer.id, status).subscribe({
      next: () => {
        this.success = `Customer ${action}ed successfully.`;
        this.load();
      },
      error: err => this.error = this.message(err)
    });
  }

  remove(customer: Customer): void {
    if (!confirm(`Soft-delete "${customer.fullName}"?`)) return;

    this.api.deleteCustomer(customer.id).subscribe({
      next: () => {
        this.success = 'Customer deleted.';
        this.load();
      },
      error: err => this.error = this.message(err)
    });
  }

  private message(err: any): string {
    return err?.error?.message || err?.error?.title ||
      err?.message || 'The operation failed. Please try again.';
  }
}
