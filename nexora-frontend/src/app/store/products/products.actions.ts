import { createAction, props } from '@ngrx/store';
import { Product, ProductFilter } from '../../core/models/product.model';
import { PagedResult } from '../../core/models/api-response.model';

export const loadProducts = createAction(
  '[Products] Load Products',
  props<{ filter?: ProductFilter }>()
);

export const loadProductsSuccess = createAction(
  '[Products] Load Products Success',
  props<{ result: PagedResult<Product> }>()
);

export const loadProductsFailure = createAction(
  '[Products] Load Products Failure',
  props<{ error: string }>()
);

export const loadProduct = createAction(
  '[Products] Load Product',
  props<{ id: string }>()
);

export const loadProductSuccess = createAction(
  '[Products] Load Product Success',
  props<{ product: Product }>()
);

export const loadProductFailure = createAction(
  '[Products] Load Product Failure',
  props<{ error: string }>()
);

export const clearSelectedProduct = createAction('[Products] Clear Selected Product');
