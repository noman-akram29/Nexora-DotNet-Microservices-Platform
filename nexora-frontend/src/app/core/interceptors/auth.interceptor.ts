import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { Store } from '@ngrx/store';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';
import { AuthSessionService } from '../services/auth-session.service';
import * as AuthActions from '../../store/auth/auth.actions';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authSession = inject(AuthSessionService);
  const authService = inject(AuthService);
  const store = inject(Store);
  const router = inject(Router);

  const isAuthEndpoint =
    /\/auth\/(login|register|refresh|verify-email|send-otp-reset|reset-password|resend-otp)(\?|$)/i.test(req.url);

  const token = authSession.getAccessToken();

  const authReq = token && !isAuthEndpoint
    ? req.clone({
        setHeaders: {
          Authorization: `Bearer ${token}`
        }
      })
    : req;

  const expireSession = () => {
    authSession.clearSession();
    store.dispatch(AuthActions.sessionExpired());
  };

  return next(authReq).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status !== 401 || !token || isAuthEndpoint) {
        return throwError(() => error);
      }

      return authSession.refreshOnce(() => authService.refreshToken()).pipe(
        catchError((refreshError) => {
          expireSession();
          return throwError(() => refreshError);
        }),
        switchMap((response) => {
          if (!response?.accessToken || !response.user) {
            expireSession();
            return throwError(() => error);
          }

          authSession.setAccessToken(response.accessToken);

          store.dispatch(
            AuthActions.tokenRefreshed({
              accessToken: response.accessToken
            })
          );

          const retryReq = req.clone({
            setHeaders: {
              Authorization: `Bearer ${response.accessToken}`
            }
          });

          return next(retryReq).pipe(
            catchError((retryError: HttpErrorResponse) => {
              if (retryError.status === 401) {
                expireSession();
              }

              return throwError(() => retryError);
            })
          );
        })
      );
    })
  );
};
