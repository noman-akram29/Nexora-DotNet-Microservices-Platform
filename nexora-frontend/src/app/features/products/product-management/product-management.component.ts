import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Store } from '@ngrx/store';
import { Product, Category } from '../../../core/models/product.model';
import { ProductService, ProductWriteRequest } from '../../../core/services/product.service';
import { selectCurrentUser } from '../../../store/auth/auth.selectors';

@Component({
    selector: 'app-product-management',
    imports: [CommonModule, FormsModule],
    template: `
    <main class="admin-page">
      @if ((user$ | async)?.role?.name === 'ADMIN') {
        <header class="page-header">
          <div>
            <h1>Product Management</h1>
            <p>Manage products, inventory, images and availability.</p>
          </div>
          <button class="primary" (click)="openCreate()">+ Add Product</button>
        </header>
        <div class="toolbar">
          <input [(ngModel)]="search" placeholder="Search name or SKU"
            (keyup.enter)="load()" />
          <select [(ngModel)]="categoryId" (change)="load()">
            <option value="">All categories</option>
            @for (category of categories; track category) {
              <option [value]="category.id">
                {{ category.name }}
              </option>
            }
          </select>
          <select [(ngModel)]="statusFilter" (change)="load()">
            <option value="">All statuses</option>
            <option value="0">Active</option>
            <option value="1">Discontinued</option>
            <option value="2">Out of stock</option>
          </select>
          <label class="deleted-toggle">
            <input type="checkbox" [(ngModel)]="includeDeleted" (change)="load()" />
            Include deleted
          </label>
          <button (click)="load()">Search</button>
        </div>
        @if (error) {
          <div class="notice error">{{ error }}</div>
        }
        @if (success) {
          <div class="notice success">{{ success }}</div>
        }
        @if (loading) {
          <div class="loading">Loading products...</div>
        }
        @if (!loading) {
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Product</th><th>SKU</th><th>Category</th>
                  <th>Price</th><th>Stock</th><th>Status</th><th>Actions</th>
                </tr>
              </thead>
              <tbody>
                @for (product of products; track product) {
                  <tr>
                    <td>
                      <div class="product-cell">
                        @if (product.imageUrl) {
                          <img [src]="product.imageUrl" [alt]="product.name" />
                        }
                        <span>{{ product.name }}</span>
                      </div>
                    </td>
                    <td>{{ product.sku || '—' }}</td>
                    <td>{{ product.categoryName || '—' }}</td>
                    <td>{{ product.price | currency:'USD' }}</td>
                    <td>{{ product.stockQuantity }}</td>
                    <td><span class="status" [class.active]="product.status === 0">
                      {{ statusName(product.status) }}
                    </span></td>
                    <td class="actions">
                      @if (product.isDeleted) {
                        <span class="status">Deleted</span>
                        <button class="primary" (click)="restore(product)">Restore</button>
                      } @else {
                        <button (click)="edit(product)">Edit</button>
                        @if (product.status !== 2) {
                          <button
                            (click)="changeStatus(product, product.status === 0 ? 1 : 0)">
                            {{ product.status === 0 ? 'Discontinue' : 'Activate' }}
                          </button>
                        }
                        <button class="danger" (click)="remove(product)">Delete</button>
                      }
                    </td>
                  </tr>
                }
                @if (products.length === 0) {
                  <tr>
                    <td colspan="7" class="empty">No products found.</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
        <footer class="pagination">
          <button [disabled]="page <= 1" (click)="changePage(page - 1)">Previous</button>
          <span>Page {{ page }} · {{ total }} products</span>
          <button [disabled]="page * pageSize >= total" (click)="changePage(page + 1)">Next</button>
        </footer>
        @if (editorOpen) {
          <section class="editor">
            <div class="editor-heading">
              <h2>{{ editingId ? 'Edit Product' : 'Create Product' }}</h2>
              <button class="close" (click)="closeEditor()">✕</button>
            </div>
            <form #productForm="ngForm" (ngSubmit)="save()" novalidate>
              <div class="form-grid">
                <label>Product name *
                  <input name="name" [(ngModel)]="form.name" required maxlength="200" />
                </label>
                <label>SKU {{ editingId ? '*' : '(optional)' }}
                  <input name="sku" [(ngModel)]="form.sku"
                    [required]="!!editingId" maxlength="50" />
                </label>
                <label>Category *
                  <select name="categoryId" [(ngModel)]="form.categoryId" required>
                    <option value="">Select category</option>
                    @for (category of categories; track category) {
                      <option [value]="category.id">
                        {{ category.name }}
                      </option>
                    }
                  </select>
                </label>
                <label>Sale price *
                  <input type="number" name="price" [(ngModel)]="form.price"
                    required min="0" step="0.01" />
                </label>
                <label>Cost price
                  <input type="number" name="costPrice" [(ngModel)]="form.costPrice"
                    min="0" step="0.01" />
                </label>
                <label>Stock quantity
                  <input type="number" name="stockQuantity" [(ngModel)]="form.stockQuantity"
                    min="0" step="1" />
                </label>
                <label>Low stock threshold
                  <input type="number" name="lowStockThreshold"
                    [(ngModel)]="form.lowStockThreshold" min="0" step="1" />
                </label>
                <label>Unit
                  <input name="unit" [(ngModel)]="form.unit" maxlength="50" />
                </label>
              </div>
              <label class="full">Description
                <textarea name="description" [(ngModel)]="form.description"
                maxlength="5000" rows="4"></textarea>
              </label>
              <label class="full">Product image
                <input type="file" accept="image/jpeg,image/png,image/webp,image/gif"
                  (change)="upload($event)" />
              </label>
              @if (form.thumbnailUrl) {
                <div class="image-preview">
                  <img [src]="form.thumbnailUrl" alt="Product preview" />
                  <button type="button" (click)="form.thumbnailUrl = ''">Remove image</button>
                </div>
              }
              @if (formError) {
                <div class="notice error">{{ formError }}</div>
              }
              <div class="editor-actions">
                <button type="button" (click)="closeEditor()">Cancel</button>
                <button class="primary" type="submit"
                  [disabled]="productForm.invalid || saving || uploading">
                  {{ saving ? 'Saving...' : (editingId ? 'Save Changes' : 'Create Product') }}
                </button>
              </div>
            </form>
          </section>
        }
      } @else {
        <section class="access-denied">
          <h2>Access denied</h2>
          <p>Product management is available to administrators only.</p>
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
    input,select,textarea{padding:10px;border:1px solid #d9d9d9;border-radius:5px;min-width:0}
    .toolbar input{flex:1;min-width:180px}.deleted-toggle{display:flex;align-items:center;gap:6px}
    .table-wrap{overflow-x:auto;background:white;border:1px solid #eee;border-radius:8px}
    table{width:100%;border-collapse:collapse;min-width:850px}th,td{text-align:left;padding:13px;border-bottom:1px solid #eee}
    th{background:#fafafa;font-weight:600}.product-cell{display:flex;align-items:center;gap:10px}
    .product-cell img{width:42px;height:42px;object-fit:cover;border-radius:5px}
    .actions{white-space:nowrap}.actions button{margin-right:5px}.status{background:#fff1f0;color:#cf1322;padding:4px 8px;border-radius:12px}
    .status.active{background:#f6ffed;color:#389e0d}.empty{text-align:center;color:#888;padding:30px}
    .pagination{justify-content:flex-end;margin:18px 0}.notice{padding:10px;margin:12px 0;border-radius:5px}
    .error{background:#fff2f0;color:#cf1322}.success{background:#f6ffed;color:#389e0d}
    .editor{margin:25px 0;padding:22px;border:1px solid #ddd;border-radius:8px;background:#fff}
    .editor-heading{margin-bottom:20px}.editor-heading h2{margin:0}.close{border:0;font-size:18px}
    .form-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:15px}
    label{display:flex;flex-direction:column;gap:7px;font-weight:500;margin-bottom:14px}
    label input,label select,label textarea{width:100%;box-sizing:border-box;font-weight:400}
    .full{display:flex}.image-preview{display:flex;align-items:center;gap:12px;margin:10px 0 20px}
    .image-preview img{width:100px;height:90px;object-fit:cover;border-radius:6px}
    .editor-actions{justify-content:flex-end;margin-top:18px}.loading,.access-denied{padding:30px;text-align:center}
    @media(max-width:650px){.form-grid{grid-template-columns:1fr}.page-header{align-items:flex-start;flex-direction:column}}
  `]
})
export class ProductManagementComponent implements OnInit {
  private readonly api = inject(ProductService);
  private readonly store = inject(Store);
  readonly user$ = this.store.select(selectCurrentUser);

  products: Product[] = [];
  categories: Category[] = [];
  search = '';
  categoryId = '';
  statusFilter = '';
  includeDeleted = false;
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
    this.api.getCategories().subscribe({
      next: items => this.categories = items,
      error: err => this.error = this.message(err)
    });
    this.load();
  }

  private emptyForm() {
    return {
      name: '', sku: '', description: '', categoryId: '',
      costPrice: 0, price: 0, stockQuantity: 0,
      unit: 'piece', lowStockThreshold: 5, thumbnailUrl: ''
    };
  }

  load(): void {
    this.loading = true;
    this.error = '';
    this.api.getProducts({
      searchTerm: this.search || undefined,
      categoryId: this.categoryId || undefined,
      status: this.statusFilter === '' ? undefined : Number(this.statusFilter),
      pageNumber: this.page,
      pageSize: this.pageSize,
      includeDeleted: this.includeDeleted
    }).subscribe({
      next: result => {
        this.products = result.items;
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
    return status === 0 ? 'Active' : status === 1 ? 'Discontinued' : 'Out of stock';
  }

  openCreate(): void {
    this.editingId = null;
    this.form = this.emptyForm();
    this.formError = '';
    this.editorOpen = true;
  }

  edit(product: Product): void {
    this.editingId = product.id;
    this.form = {
      name: product.name,
      sku: product.sku ?? '',
      description: product.description ?? '',
      categoryId: product.categoryId ?? '',
      costPrice: product.costPrice ?? 0,
      price: product.price,
      stockQuantity: product.stockQuantity,
      unit: product.unit ?? 'piece',
      lowStockThreshold: product.lowStockThreshold ?? 5,
      thumbnailUrl: product.imageUrl ?? ''
    };
    this.formError = '';
    this.editorOpen = true;
  }

  closeEditor(): void {
    this.editorOpen = false;
    this.editingId = null;
  }

  upload(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;

    const allowed = ['image/jpeg', 'image/png', 'image/webp', 'image/gif'];
    if (!allowed.includes(file.type)) {
      this.formError = 'Only JPG, PNG, WEBP and GIF images are accepted.';
      return;
    }

    this.uploading = true;
    this.formError = '';
    this.api.uploadImage(file).subscribe({
      next: url => {
        this.form.thumbnailUrl = url;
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
    if (!this.form.name.trim() || !this.form.categoryId ||
        this.form.price < 0 || this.form.stockQuantity < 0 ||
        this.form.costPrice < 0 || this.form.lowStockThreshold < 0) {
      this.formError = 'Complete the required fields and enter valid non-negative values.';
      return;
    }
    if (this.editingId && !this.form.sku.trim()) {
      this.formError = 'SKU is required when updating a product.';
      return;
    }

    const request: ProductWriteRequest = {
      ...this.form,
      name: this.form.name.trim(),
      sku: this.form.sku.trim() || undefined,
      imageUrls: []
    };

    const wasEditing = !!this.editingId;
    this.saving = true;
    const operation = this.editingId
      ? this.api.updateProduct(this.editingId, request)
      : this.api.createProduct(request);

    operation.subscribe({
      next: () => {
        this.saving = false;
        this.closeEditor();
        this.success = wasEditing ? 'Product updated.' : 'Product created.';
        this.load();
      },
      error: err => {
        this.formError = this.message(err);
        this.saving = false;
      }
    });
  }

  remove(product: Product): void {
    if (!confirm(`Soft-delete "${product.name}"?`)) return;
    this.api.deleteProduct(product.id).subscribe({
      next: () => {
        this.success = 'Product deleted.';
        this.load();
      },
      error: err => this.error = this.message(err)
    });
  }

  restore(product: Product): void {
    if (!confirm(`Restore "${product.name}"?`)) return;
    this.api.restoreProduct(product.id).subscribe({
      next: () => {
        this.success = 'Product restored.';
        this.load();
      },
      error: err => this.error = this.message(err)
    });
  }
  changeStatus(product: Product, status: number): void {
    const action = status === 0 ? 'activate' : 'discontinue';
    if (!confirm(`Are you sure you want to ${action} "${product.name}"?`)) return;
    this.api.updateProductStatus(product.id, status).subscribe({
      next: () => {
        this.success = 'Product status updated.';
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
