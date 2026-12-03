import { createFeatureSelector, createSelector } from '@ngrx/store';
import { ProductsState } from '../../core/models/product.model';

export const selectProductsState = createFeatureSelector<ProductsState>('products');

export const selectAllProducts = createSelector(
  selectProductsState,
  (state) => state.items
);

export const selectSelectedProduct = createSelector(
  selectProductsState,
  (state) => state.selectedProduct
);

export const selectProductsLoading = createSelector(
  selectProductsState,
  (state) => state.loading
);

export const selectProductsError = createSelector(
  selectProductsState,
  (state) => state.error
);

export const selectProductsPagination = createSelector(
  selectProductsState,
  (state) => ({
    totalCount: state.totalCount,
    pageNumber: state.pageNumber,
    pageSize: state.pageSize
  })
);
