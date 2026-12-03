import { Injectable } from '@angular/core';
import { Observable, finalize, shareReplay } from 'rxjs';
import { AuthResponse } from '../models/auth.model';

@Injectable({
  providedIn: 'root'
})
export class AuthSessionService {
  private accessToken: string | null = null;
  private refreshRequest$: Observable<AuthResponse> | null = null;

  getAccessToken(): string | null {
    return this.accessToken;
  }

  setAccessToken(token: string | null): void {
    this.accessToken = token;
  }

  clearSession(): void {
    this.accessToken = null;
  }

  hasAccessToken(): boolean {
    return !!this.accessToken;
  }

  refreshOnce(
    refreshFactory: () => Observable<AuthResponse>
  ): Observable<AuthResponse> {
    if (!this.refreshRequest$) {
      this.refreshRequest$ = refreshFactory().pipe(
        finalize(() => {
          this.refreshRequest$ = null;
        }),
        shareReplay({
          bufferSize: 1,
          refCount: false
        })
      );
    }

    return this.refreshRequest$;
  }
}
