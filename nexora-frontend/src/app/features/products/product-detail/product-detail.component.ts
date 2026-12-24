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
    <main class="page-container product-detail">
      <a routerLink="/" class="back-link">← Back to Products</a>

      @if (error$ | async; as error) {
        <nz-alert nzType="error" [nzMessage]="error" nzShowIcon style="margin-bottom:16px;"></nz-alert>
      }

      <nz-spin [nzSpinning]="(loading$ | async) ?? false">
        @if (product$ | async; as product) {
          <section class="product-detail-card">
            <div class="product-detail-image-wrap">
              <img
                class="product-detail-image"
                [src]="product.imageUrl || '/images/no-image.svg'"
                [alt]="product.name"
              />
            </div>
            <div class="product-detail-info">
              <h1>{{ product.name }}</h1>
              <div class="product-detail-price">
                {{ product.price | currency:'USD' }}
              </div>

              @if (product.categoryName) {
                <nz-tag>{{ product.categoryName }}</nz-tag>
              }

              <div class="product-detail-stock">
                Stock: {{ product.stockQuantity }}
              </div>

              @if (product.description) {
                <div class="product-detail-description">
                  <h3>Description</h3>
                  <p>{{ product.description }}</p>
                </div>
              }

              <div class="product-detail-action">
                <button nz-button nzType="primary" nzSize="large" disabled>
                  Add to Cart (Coming Soon)
                </button>
              </div>
            </div>
          </section>
        }
      </nz-spin>
    </main>
  `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
    .back-link {
      display: inline-flex;
      margin-bottom: 20px;
      align-items: center;
      font-weight: 600;
      text-decoration: none;
    }

    .product-detail-card {
      display: grid;
      grid-template-columns: minmax(0, 1fr) minmax(0, .9fr);
      gap: clamp(24px, 5vw, 56px);
      padding: clamp(18px, 4vw, 42px);
      border: 1px solid #e5e9f0;
      border-radius: 18px;
      background: #fff;
      box-shadow: 0 2px 8px rgb(23 32 51 / 5%);
    }

    .product-detail-image-wrap {
      overflow: hidden;
      display: grid;
      min-height: 340px;
      place-items: center;
      border-radius: 14px;
      background: #f1f3f8;
    }

    .product-detail-image {
      display: block;
      width: 100%;
      max-height: 520px;
      aspect-ratio: 1 / 1;
      object-fit: cover;
    }

    .product-detail-info {
      align-self: center;
    }

    .product-detail-info h1 {
      margin: 0;
      font-size: clamp(1.8rem, 3vw, 2.5rem);
    }

    .product-detail-price {
      margin: 15px 0;
      color: #4859d8;
      font-size: 1.8rem;
      font-weight: 750;
      letter-spacing: -.04em;
    }

    .product-detail-stock {
      margin: 18px 0;
      color: #596579;
    }

    .product-detail-description {
      margin-top: 28px;
      padding-top: 20px;
      border-top: 1px solid #edf0f5;
    }

    .product-detail-description h3 {
      margin: 0 0 8px;
      font-size: 1rem;
    }

    .product-detail-description p {
      margin: 0;
      color: #596579;
      line-height: 1.75;
      white-space: pre-line;
    }

    .product-detail-action {
      margin-top: 30px;
    }

    @media (max-width: 768px) {
      .product-detail-card { grid-template-columns: 1fr; }
      .product-detail-image-wrap { min-height: 0; }
      .product-detail-image { max-height: 420px; }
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
