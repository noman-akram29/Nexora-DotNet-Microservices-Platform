import { Injectable, inject } from '@angular/core';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { of } from 'rxjs';
import { map, catchError, switchMap, tap } from 'rxjs/operators';
import { Router } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { AuthSessionService } from '../../core/services/auth-session.service';
import * as AuthActions from './auth.actions';

@Injectable()
export class AuthEffects {
  private readonly actions$ = inject(Actions);
  private readonly authService = inject(AuthService);
  private readonly authSession = inject(AuthSessionService);
  private readonly router = inject(Router);

  login$ = createEffect(() =>
    this.actions$.pipe(
      ofType(AuthActions.login),
      switchMap(({ payload }) =>
        this.authService.login(payload).pipe(
          map((response) => AuthActions.loginSuccess({ response })),
          catchError((error) =>
            of(AuthActions.loginFailure({
              error: error?.error?.message || error?.message || 'Login failed'
            }))
          )
        )
      )
    )
  );

  loginSession$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(AuthActions.loginSuccess),
        tap(({ response }) => {
          this.authSession.setAccessToken(response.accessToken);
        })
      ),
    { dispatch: false }
  );

  loginSuccess$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(AuthActions.loginSuccess),
        tap(() => this.router.navigate(['/']))
      ),
    { dispatch: false }
  );

  register$ = createEffect(() =>
    this.actions$.pipe(
      ofType(AuthActions.register),
      switchMap(({ payload }) =>
        this.authService.register(payload).pipe(
          map((response) => AuthActions.registerSuccess({ response })),
          catchError((error) =>
            of(AuthActions.registerFailure({
              error: error?.error?.message || error?.message || 'Registration failed'
            }))
          )
        )
      )
    )
  );

  registerSuccess$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(AuthActions.registerSuccess),
        tap(() => this.router.navigate(['/auth/verify-email']))
      ),
    { dispatch: false }
  );

  loadAccount$ = createEffect(() =>
    this.actions$.pipe(
      ofType(AuthActions.loadAccount),
      switchMap(() =>
        this.authService.getAccount().pipe(
          map((response) => AuthActions.loadAccountSuccess({ response })),
          catchError((error) =>
            of(AuthActions.loadAccountFailure({
              error: error?.error?.message || error?.message || 'Failed to load account'
            }))
          )
        )
      )
    )
  );

  loadAccountSession$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(AuthActions.loadAccountSuccess),
        tap(({ response }) => {
          this.authSession.setAccessToken(response.accessToken);
        })
      ),
    { dispatch: false }
  );

  loadAccountFailureSession$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(AuthActions.loadAccountFailure),
        tap(() => this.authSession.clearSession())
      ),
    { dispatch: false }
  );

  tokenRefreshedSession$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(AuthActions.tokenRefreshed),
        tap(({ accessToken }) => {
          this.authSession.setAccessToken(accessToken);
        })
      ),
    { dispatch: false }
  );

  sessionExpiredSession$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(AuthActions.sessionExpired),
        tap(() => this.authSession.clearSession())
      ),
    { dispatch: false }
  );

  sessionExpiredNavigation$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(AuthActions.sessionExpired),
        tap(() => this.router.navigate(['/auth/login']))
      ),
    { dispatch: false }
  );

  logout$ = createEffect(() =>
    this.actions$.pipe(
      ofType(AuthActions.logout),
      switchMap(() =>
        this.authService.logout().pipe(
          map(() => AuthActions.logoutSuccess()),
          catchError(() => of(AuthActions.logoutSuccess()))
        )
      )
    )
  );

  logoutSession$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(AuthActions.logoutSuccess),
        tap(() => this.authSession.clearSession())
      ),
    { dispatch: false }
  );

  logoutSuccess$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(AuthActions.logoutSuccess),
        tap(() => this.router.navigate(['/auth/login']))
      ),
    { dispatch: false }
  );
}
