import { APP_INITIALIZER, PLATFORM_ID, Provider, inject } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { Store } from '@ngrx/store';
import { firstValueFrom } from 'rxjs';
import { AuthService } from './auth.service';
import { AuthSessionService } from './auth-session.service';
import * as AuthActions from '../../store/auth/auth.actions';

export function initializeAuthSession(): () => Promise<void> {
  const platformId = inject(PLATFORM_ID);
  const authService = inject(AuthService);
  const authSession = inject(AuthSessionService);
  const store = inject(Store);

  return async () => {
    if (!isPlatformBrowser(platformId)) {
      return;
    }

    try {
      const response = await firstValueFrom(
        authSession.refreshOnce(() => authService.refreshToken())
      );

      if (response?.accessToken && response.user) {
        authSession.setAccessToken(response.accessToken);
        store.dispatch(AuthActions.loadAccountSuccess({ response }));
      } else {
        authSession.clearSession();
      }
    } catch {
      authSession.clearSession();
    }
  };
}

export const authInitializerProvider: Provider = {
  provide: APP_INITIALIZER,
  useFactory: initializeAuthSession,
  multi: true
};
