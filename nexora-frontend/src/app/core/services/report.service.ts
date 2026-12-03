import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../models/api-response.model';

export interface ReportDashboard {
  todayRevenue: number;
  thisMonthRevenue: number;
  todayOrders: number;
  lowStockProductCount: number;
  topSellingProducts: StockSnapshot[];
}

export interface RevenueReport {
  id: string;
  period: string;
  periodLabel: string;
  totalRevenue: number;
  totalCost: number;
  grossProfit: number;
  totalOrders: number;
  totalItemsSold: number;
  lastUpdatedAt: string;
}

export interface StockSnapshot {
  id: string;
  productId: string;
  productName: string;
  sku: string;
  categoryName: string;
  stockQuantity: number;
  lowStockThreshold: number;
  isLowStock: boolean;
  soldLast30Days: number;
  lastSoldAt: string | null;
  lastUpdatedAt: string;
}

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

export interface RevenueFilter {
  pageNumber?: number;
  pageSize?: number;
  period?: number;
  periodLabel?: string;
  sortBy?: string;
  isDescending?: boolean;
}

export interface StockFilter {
  pageNumber?: number;
  pageSize?: number;
  searchTerm?: string;
  lowStockOnly?: boolean;
  categoryName?: string;
  sortBy?: string;
  isDescending?: boolean;
}

@Injectable({ providedIn: 'root' })
export class ReportService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/reports`;

  getDashboard(): Observable<ReportDashboard> {
    return this.http.get<Envelope<ReportDashboard>>(
      `${this.baseUrl}/dashboard`
    ).pipe(map(response => response.data));
  }

  getRevenue(filter: RevenueFilter = {}): Observable<PagedResult<RevenueReport>> {
    let params = new HttpParams();

    Object.entries(filter).forEach(([key, value]) => {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, String(value));
      }
    });

    return this.http.get<Envelope<BackendPage<RevenueReport>>>(
      `${this.baseUrl}/revenue`, { params }
    ).pipe(map(response => this.mapPage(response.data)));
  }

  getStockSnapshots(filter: StockFilter = {}): Observable<PagedResult<StockSnapshot>> {
    let params = new HttpParams();

    Object.entries(filter).forEach(([key, value]) => {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, String(value));
      }
    });

    return this.http.get<Envelope<BackendPage<StockSnapshot>>>(
      `${this.baseUrl}/stock-snapshots`, { params }
    ).pipe(map(response => this.mapPage(response.data)));
  }

  getLowStock(pageSize = 20): Observable<PagedResult<StockSnapshot>> {
    const params = new HttpParams().set('pageSize', pageSize);
    return this.http.get<Envelope<BackendPage<StockSnapshot>>>(
      `${this.baseUrl}/stock-snapshots/low-stock`, { params }
    ).pipe(map(response => this.mapPage(response.data)));
  }

  getTopSelling(pageSize = 10): Observable<PagedResult<StockSnapshot>> {
    const params = new HttpParams().set('pageSize', pageSize);
    return this.http.get<Envelope<BackendPage<StockSnapshot>>>(
      `${this.baseUrl}/stock-snapshots/top-selling`, { params }
    ).pipe(map(response => this.mapPage(response.data)));
  }

  private mapPage<T>(data: BackendPage<T>): PagedResult<T> {
    const page = data?.meta?.page ?? 1;
    const pages = data?.meta?.pages ?? 0;

    return {
      items: data?.result ?? [],
      pageNumber: page,
      pageSize: data?.meta?.pageSize ?? 20,
      totalCount: data?.meta?.total ?? 0,
      totalPages: pages,
      hasPreviousPage: page > 1,
      hasNextPage: page < pages
    };
  }
}
