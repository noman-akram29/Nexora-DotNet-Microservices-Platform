import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CreateOrderRequest, Order, OrderFilter } from '../models/order.model';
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

@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/orders`;

  getOrders(filter: OrderFilter = {}): Observable<PagedResult<Order>> {
    let params = new HttpParams();

    if (filter.pageNumber) params = params.set('pageNumber', filter.pageNumber);
    if (filter.pageSize) params = params.set('pageSize', filter.pageSize);
    if (filter.searchTerm) params = params.set('searchTerm', filter.searchTerm);
    if (filter.status !== undefined) params = params.set('status', filter.status);
    if (filter.fromDate) params = params.set('fromDate', filter.fromDate);
    if (filter.toDate) params = params.set('toDate', filter.toDate);
    if (filter.sortBy) params = params.set('sortBy', filter.sortBy);
    if (filter.isDescending !== undefined) {
      params = params.set('isDescending', filter.isDescending);
    }

    return this.http.get<Envelope<BackendPage<Order>>>(this.baseUrl, { params }).pipe(
      map(response => {
        const data = response.data;
        return {
          items: data.result ?? [],
          pageNumber: data.meta.page,
          pageSize: data.meta.pageSize,
          totalCount: data.meta.total,
          totalPages: data.meta.pages,
          hasPreviousPage: data.meta.page > 1,
          hasNextPage: data.meta.page < data.meta.pages
        };
      })
    );
  }

  getOrder(id: string): Observable<Order> {
    return this.http.get<Envelope<Order>>(`${this.baseUrl}/${id}`)
      .pipe(map(response => response.data));
  }

  createOrder(request: CreateOrderRequest): Observable<Order> {
    return this.http.post<Envelope<Order>>(this.baseUrl, request)
      .pipe(map(response => response.data));
  }

  updateStatus(id: string, status: number): Observable<unknown> {
    return this.http.put(`${this.baseUrl}/${id}/status`, status);
  }
}
