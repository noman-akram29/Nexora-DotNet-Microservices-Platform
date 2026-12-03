import { createReducer, on } from '@ngrx/store';
import * as ProductsActions from './products.actions';
import { ProductsState } from '../../core/models/product.model';

export const initialState: ProductsState = {
  items: [],
  selectedProduct: null,
  totalCount: 0,
  pageNumber: 1,
  pageSize: 12,
  loading: false,
  error: null
};

export const productsReducer = createReducer(
  initialState,

  on(ProductsActions.loadProducts, (state) => ({
    ...state,
    loading: true,
    error: null
  })),

  on(ProductsActions.loadProductsSuccess, (state, { result }) => ({
    ...state,
    items: result.items || [],
    totalCount: result.totalCount || 0,
    pageNumber: result.pageNumber || 1,
    pageSize: result.pageSize || 12,
    loading: false
  })),

  on(ProductsActions.loadProductsFailure, (state, { error }) => ({
    ...state,
    loading: false,
    error
  })),

  on(ProductsActions.loadProduct, (state) => ({
    ...state,
    loading: true,
    error: null
  })),

  on(ProductsActions.loadProductSuccess, (state, { product }) => ({
    ...state,
    selectedProduct: product,
    loading: false
  })),

  on(ProductsActions.loadProductFailure, (state, { error }) => ({
    ...state,
    loading: false,
    error
  })),

  on(ProductsActions.clearSelectedProduct, (state) => ({
    ...state,
    selectedProduct: null
  }))
);
