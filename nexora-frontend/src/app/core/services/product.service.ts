import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Product, ProductFilter, Category } from '../models/product.model';
import { PagedResult } from '../models/api-response.model';

interface Envelope<T> {
  statusCode: number;
  error: string | null;
  message: string;
  data: T;
}

interface BackendPage<T> {
  meta: { page: number; pageSize: number; pages: number; total: number };
  result: T[];
}

interface BackendProduct {
  id: string;
  name: string;
  sku?: string;
  description?: string;
  categoryId?: string;
  categoryName?: string;
  costPrice?: number;
  price: number;
  stockQuantity: number;
  lowStockThreshold?: number;
  unit?: string;
  status: string | number;
  thumbnailUrl?: string;
  imageUrls?: string[];
  createdAt?: string;
  updatedAt?: string;
  isDeleted?: boolean;
}

export interface ProductWriteRequest {
  name: string;
  sku?: string;
  description: string;
  categoryId: string;
  costPrice: number;
  price: number;
  stockQuantity: number;
  unit: string;
  lowStockThreshold: number;
  thumbnailUrl: string;
  imageUrls: string[];
}

@Injectable({ providedIn: 'root' })
export class ProductService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/products`;
  private readonly categoryUrl = `${environment.apiUrl}/categories/dropdown`;
  private readonly mediaUrl = `${environment.apiUrl}/media`;

  getProducts(filter: ProductFilter & { includeDeleted?: boolean } = {}): Observable<PagedResult<Product>> {
    let params = new HttpParams();

    if (filter.searchTerm) params = params.set('searchTerm', filter.searchTerm);
    if (filter.categoryId) params = params.set('categoryId', filter.categoryId);
    if (filter.status !== undefined) params = params.set('status', filter.status.toString());
    if (filter.pageNumber) params = params.set('pageNumber', filter.pageNumber.toString());
    if (filter.pageSize) params = params.set('pageSize', filter.pageSize.toString());
    if (filter.sortBy) params = params.set('sortBy', filter.sortBy);
    if (filter.sortDescending !== undefined) {
      params = params.set('isDescending', filter.sortDescending.toString());
    }
    if (filter.includeDeleted !== undefined) {
      params = params.set('includeDeleted', filter.includeDeleted.toString());
    }

    return this.http.get<Envelope<BackendPage<BackendProduct>>>(this.baseUrl, { params }).pipe(
      map(response => {
        const data = response.data;
        const meta = data.meta;
        return {
          items: (data.result ?? []).map(item => this.mapProduct(item)),
          pageNumber: meta.page,
          pageSize: meta.pageSize,
          totalCount: meta.total,
          totalPages: meta.pages,
          hasPreviousPage: meta.page > 1,
          hasNextPage: meta.page < meta.pages
        };
      })
    );
  }

  getProductById(id: string): Observable<Product> {
    return this.http.get<Envelope<BackendProduct>>(`${this.baseUrl}/${id}`)
      .pipe(map(response => this.mapProduct(response.data)));
  }

  getCategories(): Observable<Category[]> {
    return this.http.get<Envelope<Category[]>>(this.categoryUrl)
      .pipe(map(response => response.data ?? []));
  }

  createProduct(request: ProductWriteRequest): Observable<Product> {
    return this.http.post<Envelope<BackendProduct>>(this.baseUrl, request)
      .pipe(map(response => this.mapProduct(response.data)));
  }

  updateProduct(id: string, request: ProductWriteRequest): Observable<Product> {
    return this.http.put<Envelope<BackendProduct>>(`${this.baseUrl}/${id}`, request)
      .pipe(map(response => this.mapProduct(response.data)));
  }

  deleteProduct(id: string): Observable<unknown> {
    return this.http.delete(`${this.baseUrl}/${id}`);
  }

  restoreProduct(id: string): Observable<unknown> {
    return this.http.patch(`${this.baseUrl}/${id}/restore`, {});
  }

  updateProductStatus(id: string, status: number): Observable<unknown> {
    return this.http.patch(`${this.baseUrl}/${id}/status`, status);
  }

  uploadImage(file: File): Observable<string> {
    const form = new FormData();
    form.append('file', file);

    return this.http.post<Envelope<{ url: string }> | { url: string }>(
      `${this.mediaUrl}/upload`, form
    ).pipe(map(response => {
      const result = 'data' in response ? response.data : response;
      if (!result?.url) throw new Error('The upload response did not contain an image URL.');
      return result.url;
    }));
  }

  private mapProduct(source: BackendProduct): Product {
    const rawStatus = String(source.status).toLowerCase();
    const status = rawStatus === 'active' || rawStatus === '0' ? 0
      : rawStatus === 'discontinued' || rawStatus === '1' ? 1 : 2;

    return {
      id: source.id,
      name: source.name,
      sku: source.sku ?? '',
      description: source.description ?? '',
      price: source.price,
      costPrice: source.costPrice ?? 0,
      stockQuantity: source.stockQuantity,
      lowStockThreshold: source.lowStockThreshold ?? 5,
      unit: source.unit ?? 'piece',
      categoryId: source.categoryId,
      categoryName: source.categoryName,
      imageUrl: source.thumbnailUrl || source.imageUrls?.[0] || '',
      status,
      createdAt: source.createdAt,
      updatedAt: source.updatedAt,
      isDeleted: source.isDeleted ?? false
};
  }
}
