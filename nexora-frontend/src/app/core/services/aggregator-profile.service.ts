import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

@Injectable({ providedIn: 'root' })
export class AggregatorProfileService {
  private readonly http = inject(HttpClient);

  getProfile(): Observable<any> {
    return this.http.get(`${environment.apiUrl}/profile`);
  }

  updateProfile(payload: {
    email: string;
    currentPassword?: string;
    newPassword?: string;
    fullName: string;
    phone: string;
    address: string;
  }): Observable<any> {
    return this.http.put(`${environment.apiUrl}/profile`, payload);
  }
}
