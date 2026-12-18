import { Injectable, inject } from '@angular/core';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { of } from 'rxjs';
import { map, catchError, switchMap } from 'rxjs/operators';
import { ProductService } from '../../core/services/product.service';
import * as ProductsActions from './products.actions';

@Injectable()
export class ProductsEffects {
  private readonly actions$ = inject(Actions);
  private readonly productService = inject(ProductService);

  loadProducts$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ProductsActions.loadProducts),
      switchMap(({ filter }) =>
        this.productService.getProducts(filter || { pageNumber: 1, pageSize: 12 }).pipe(
          map((result) => ProductsActions.loadProductsSuccess({ result })),
          catchError((error) => {
            console.error('[SSR-DIAG] Product list request failed:', {
              name: error?.name,
              message: error?.message,
              cause: error?.cause,
              stack: error?.stack,
              error
            });
            return of(ProductsActions.loadProductsFailure({
              error: error?.error?.message || error?.message || 'Failed to load products'
            }));
          })
        )
      )
    )
  );

  loadProduct$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ProductsActions.loadProduct),
      switchMap(({ id }) =>
        this.productService.getProductById(id).pipe(
          map((product) => ProductsActions.loadProductSuccess({ product })),
          catchError((error) =>
            of(ProductsActions.loadProductFailure({
              error: error?.error?.message || error?.message || 'Failed to load product'
            }))
          )
        )
      )
    )
  );
}
