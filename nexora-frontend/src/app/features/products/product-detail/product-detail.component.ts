import { Component, OnInit, OnDestroy, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Store } from '@ngrx/store';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzTagModule } from 'ng-zorro-antd/tag';
import * as ProductsActions from '../../../store/products/products.actions';
import {
  selectSelectedProduct,
  selectProductsLoading,
  selectProductsError
} from '../../../store/products/products.selectors';

@Component({
    selector: 'app-product-detail',
    imports: [
        CommonModule,
        RouterLink,
        NzSpinModule,
        NzButtonModule,
        NzAlertModule,
        NzTagModule
    ],
    template: `
    <div class="page-container">
      <a routerLink="/" style="display:inline-block;margin-bottom:16px;">← Back to Products</a>

      @if (error$ | async; as error) {
        <nz-alert nzType="error" [nzMessage]="error" nzShowIcon style="margin-bottom:16px;"></nz-alert>
      }

      <nz-spin [nzSpinning]="(loading$ | async) ?? false">
        @if (product$ | async; as product) {
          <div style="display:grid;grid-template-columns:1fr 1fr;gap:32px;background:#fff;padding:24px;border-radius:8px;">
            <div>
              <img
                [src]="product.imageUrl || '/images/no-image.svg'"
                [alt]="product.name"
                style="width:100%;border-radius:8px;object-fit:cover;max-height:400px;"
              />
            </div>
            <div>
              <h1 style="margin-top:0;">{{ product.name }}</h1>
              <div style="font-size:28px;font-weight:600;color:#1890ff;margin:16px 0;">
                {{ product.price | currency:'USD' }}
              </div>

              @if (product.categoryName) {
                <nz-tag>{{ product.categoryName }}</nz-tag>
              }

              <div style="margin:16px 0;color:#595959;">
                Stock: {{ product.stockQuantity }}
              </div>

              @if (product.description) {
                <div style="margin-top:24px;">
                  <h3>Description</h3>
                  <p style="line-height:1.6;color:#595959;">{{ product.description }}</p>
                </div>
              }

              <div style="margin-top:32px;">
                <button nz-button nzType="primary" nzSize="large" disabled>
                  Add to Cart (Coming Soon)
                </button>
              </div>
            </div>
          </div>
        }
      </nz-spin>
    </div>
  `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
    @media (max-width: 768px) {
      div[style*="grid-template-columns"] {
        grid-template-columns: 1fr !important;
      }
    }
  `]
})
export class ProductDetailComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly store = inject(Store);

  product$ = this.store.select(selectSelectedProduct);
  loading$ = this.store.select(selectProductsLoading);
  error$ = this.store.select(selectProductsError);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (id) {
      this.store.dispatch(ProductsActions.loadProduct({ id }));
    }
  }

  ngOnDestroy(): void {
    this.store.dispatch(ProductsActions.clearSelectedProduct());
  }
}
