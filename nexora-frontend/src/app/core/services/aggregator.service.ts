import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { forkJoin } from 'rxjs';
import { environment } from '../../../environments/environment';

@Injectable({ providedIn: 'root' })
export class AggregatorService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/admin`;

  getAdminOverview() {
    const params = new HttpParams()
      .set('pageNumber', '1')
      .set('pageSize', '5');

    return forkJoin({
      products: this.http.get<any>(`${this.base}/products-page`, { params }),
      accounts: this.http.get<any>(`${this.base}/accounts-page`, { params }),
      roles: this.http.get<any>(`${this.base}/roles-page`, { params })
    });
  }
}
