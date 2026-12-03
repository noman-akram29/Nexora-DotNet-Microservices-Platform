import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../models/api-response.model';
import { Payment, PaymentFilter } from '../models/payment.model';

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
export class PaymentService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/payments`;

  getPayments(filter: PaymentFilter = {}): Observable<PagedResult<Payment>> {
    let params = new HttpParams();

    Object.entries(filter).forEach(([key, value]) => {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, String(value));
      }
    });

    return this.http.get<Envelope<BackendPage<Payment>>>(this.baseUrl, { params }).pipe(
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

  getPayment(id: string): Observable<Payment> {
    return this.http.get<Envelope<Payment>>(`${this.baseUrl}/${id}`)
      .pipe(map(response => response.data));
  }

  getByOrder(orderId: string): Observable<Payment> {
    return this.http.get<Envelope<Payment>>(`${this.baseUrl}/by-order/${orderId}`)
      .pipe(map(response => response.data));
  }

  confirm(id: string): Observable<Payment> {
    return this.http.put<Envelope<Payment>>(`${this.baseUrl}/${id}/confirm`, {})
      .pipe(map(response => response.data));
  }

  refund(id: string, refundAmount: number, note?: string): Observable<Payment> {
    return this.http.post<Envelope<Payment>>(`${this.baseUrl}/${id}/refund`, {
      refundAmount,
      note
    }).pipe(map(response => response.data));
  }
}
