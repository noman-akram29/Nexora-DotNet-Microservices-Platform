import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Customer, CustomerFilter, CustomerWriteRequest } from '../models/customer.model';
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

interface BackendCustomer {
  id: string;
  fullName: string;
  phone: string;
  email: string;
  address: string;
  status: string | number;
  avatarUrl?: string | null;
  totalSpent: number;
  debtAmount: number;
  createdAt: string;
  updatedAt?: string | null;
  isDeleted?: boolean;
}

@Injectable({ providedIn: 'root' })
export class CustomerService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/customers`;
  private readonly mediaUrl = `${environment.apiUrl}/media`;

  getCustomers(filter: CustomerFilter = {}): Observable<PagedResult<Customer>> {
    let params = new HttpParams();

    if (filter.searchTerm) params = params.set('searchTerm', filter.searchTerm);
    if (filter.status !== undefined) params = params.set('status', filter.status.toString());
    if (filter.pageNumber) params = params.set('pageNumber', filter.pageNumber.toString());
    if (filter.pageSize) params = params.set('pageSize', filter.pageSize.toString());
    if (filter.sortBy) params = params.set('sortBy', filter.sortBy);
    if (filter.isDescending !== undefined) {
      params = params.set('isDescending', filter.isDescending.toString());
    }
    if (filter.includeDeleted !== undefined) {
      params = params.set('includeDeleted', filter.includeDeleted.toString());
    }

    return this.http.get<Envelope<BackendPage<BackendCustomer>>>(this.baseUrl, { params }).pipe(
      map(response => {
        const data = response.data;
        return {
          items: (data.result ?? []).map(item => this.mapCustomer(item)),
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

  createCustomer(request: CustomerWriteRequest): Observable<Customer> {
    return this.http.post<Envelope<BackendCustomer>>(this.baseUrl, request)
      .pipe(map(response => this.mapCustomer(response.data)));
  }

  updateCustomer(id: string, request: CustomerWriteRequest): Observable<Customer> {
    return this.http.put<Envelope<BackendCustomer>>(`${this.baseUrl}/${id}`, request)
      .pipe(map(response => this.mapCustomer(response.data)));
  }

  deleteCustomer(id: string): Observable<unknown> {
    return this.http.delete(`${this.baseUrl}/${id}`);
  }

  updateCustomerStatus(id: string, status: number): Observable<unknown> {
    return this.http.patch(`${this.baseUrl}/${id}/status`, status);
  }

  uploadAvatar(file: File): Observable<string> {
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

  private mapCustomer(source: BackendCustomer): Customer {
    const rawStatus = String(source.status).toLowerCase();
    return {
      id: source.id,
      fullName: source.fullName,
      phone: source.phone,
      email: source.email ?? '',
      address: source.address ?? '',
      status: rawStatus === 'blocked' || rawStatus === '1' ? 1 : 0,
      avatarUrl: source.avatarUrl ?? '',
      totalSpent: source.totalSpent ?? 0,
      debtAmount: source.debtAmount ?? 0,
      createdAt: source.createdAt,
      updatedAt: source.updatedAt ?? undefined,
      isDeleted: source.isDeleted
    };
  }
}
