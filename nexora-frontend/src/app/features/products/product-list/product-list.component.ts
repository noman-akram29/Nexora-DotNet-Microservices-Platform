import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Store } from '@ngrx/store';
import { FormsModule } from '@angular/forms';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { NzEmptyModule } from 'ng-zorro-antd/empty';
import { NzPaginationModule } from 'ng-zorro-antd/pagination';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import * as ProductsActions from '../../../store/products/products.actions';
import {
  selectAllProducts,
  selectProductsLoading,
  selectProductsError,
  selectProductsPagination
} from '../../../store/products/products.selectors';

@Component({
    selector: 'app-product-list',
    imports: [
        CommonModule,
        RouterLink,
        FormsModule,
        NzInputModule,
        NzButtonModule,
        NzSpinModule,
        NzEmptyModule,
        NzPaginationModule,
        NzAlertModule
    ],
    changeDetection: ChangeDetectionStrategy.Eager,
    template: `
    <main class="page-container storefront">
      <header class="storefront-heading">
        <div>
          <span class="eyebrow">NEXORA SHOP</span>
          <h1>Products</h1>
          <p>Browse the collection</p>
        </div>
        <div class="product-search">
          <input
            nz-input
            aria-label="Search products"
            placeholder="Search products"
            [(ngModel)]="searchTerm"
            (keyup.enter)="onSearch()"
          />
          <button nz-button nzType="primary" (click)="onSearch()">Search</button>
        </div>
      </header>

      @if (error$ | async; as error) {
        <nz-alert nzType="error" [nzMessage]="error" nzShowIcon style="margin-bottom:16px;"></nz-alert>
      }

      <nz-spin [nzSpinning]="(loading$ | async) ?? false">
        @if ((products$ | async)?.length) {
          <div class="product-grid">
            @for (product of products$ | async; track product.id) {
              <a [routerLink]="['/products', product.id]" class="product-card" style="text-decoration:none;color:inherit;display:block;">
                <img
                  class="product-image"
                  [src]="product.imageUrl || '/images/no-image.svg'"
                  [alt]="product.name"
                  loading="lazy"
                />
                <div class="product-info">
                  @if (product.categoryName) {
                    <span class="product-category">{{ product.categoryName }}</span>
                  }
                  <div class="product-name">{{ product.name }}</div>
                  <div class="product-price">{{ product.price | currency:'USD' }}</div>
                </div>
              </a>
            }
          </div>

          @if ((pagination$ | async); as pag) {
            @if (pag.totalCount > pag.pageSize) {
              <div class="product-pagination">
                <nz-pagination
                  [nzPageIndex]="pag.pageNumber"
                  [nzTotal]="pag.totalCount"
                  [nzPageSize]="pag.pageSize"
                  (nzPageIndexChange)="onPageChange($event)"
                ></nz-pagination>
              </div>
            }
          }
        } @else if (!(loading$ | async)) {
          <nz-empty nzNotFoundContent="No products found"></nz-empty>
        }
      </nz-spin>
    </main>
  `,
    styles: [`
    .storefront-heading {
      display: flex;
      align-items: flex-end;
      justify-content: space-between;
      gap: 24px;
      margin-bottom: 30px;
    }

    .storefront-heading .eyebrow {
      color: #4859d8;
      font-size: 11px;
      font-weight: 750;
      letter-spacing: .12em;
    }

    .storefront-heading h1 {
      margin: 4px 0 2px;
    }

    .storefront-heading p {
      margin: 0;
      color: #687386;
    }

    .product-search {
      display: flex;
      width: min(390px, 100%);
      gap: 8px;
    }

    .product-search input {
      min-width: 0;
      flex: 1;
    }

    .product-search button {
      min-width: 92px;
      height: 44px;
      border-radius: 9px;
      font-weight: 650;
    }

    .product-pagination {
      display: flex;
      justify-content: center;
      margin-top: 34px;
    }

    @media (max-width: 620px) {
      .storefront-heading {
        align-items: stretch;
        flex-direction: column;
        gap: 18px;
      }

      .product-search { width: 100%; }
    }
  `]
})
export class ProductListComponent implements OnInit {
  private readonly store = inject(Store);

  products$ = this.store.select(selectAllProducts);
  loading$ = this.store.select(selectProductsLoading);
  error$ = this.store.select(selectProductsError);
  pagination$ = this.store.select(selectProductsPagination);

  searchTerm = '';
  currentPage = 1;

  ngOnInit(): void {
    this.loadProducts();
  }

  loadProducts(): void {
    this.store.dispatch(ProductsActions.loadProducts({
      filter: {
        searchTerm: this.searchTerm || undefined,
        pageNumber: this.currentPage,
        pageSize: 12
      }
    }));
  }

  onSearch(): void {
    this.currentPage = 1;
    this.loadProducts();
  }

  onPageChange(page: number): void {
    this.currentPage = page;
    this.loadProducts();
  }
}
