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
    <div class="page-container">
      <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:24px;flex-wrap:wrap;gap:12px;">
        <h1 style="margin:0;">Products</h1>
        <div style="display:flex;gap:8px;">
          <input
            nz-input
            placeholder="Search products..."
            [(ngModel)]="searchTerm"
            (keyup.enter)="onSearch()"
            style="width:240px;"
          />
          <button nz-button nzType="primary" (click)="onSearch()">Search</button>
        </div>
      </div>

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
                  <div class="product-name">{{ product.name }}</div>
                  <div class="product-price">{{ product.price | currency:'USD' }}</div>
                  @if (product.categoryName) {
                    <div style="font-size:12px;color:#8c8c8c;margin-top:4px;">{{ product.categoryName }}</div>
                  }
                </div>
              </a>
            }
          </div>

          @if ((pagination$ | async); as pag) {
            @if (pag.totalCount > pag.pageSize) {
              <div style="margin-top:32px;text-align:center;">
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
    </div>
  `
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
