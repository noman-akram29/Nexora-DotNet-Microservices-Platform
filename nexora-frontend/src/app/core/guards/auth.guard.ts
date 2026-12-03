import { inject } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { CanActivateFn, Router } from '@angular/router';
import { PLATFORM_ID } from '@angular/core';
import { AuthSessionService } from '../services/auth-session.service';

export const authGuard: CanActivateFn = () => {
  const router = inject(Router);
  const platformId = inject(PLATFORM_ID);
  const authSession = inject(AuthSessionService);

  // Server-side rendering has no access to the browser's in-memory session.
  // Defer authentication enforcement to the browser.
  if (!isPlatformBrowser(platformId)) {
    return true;
  }

  if (authSession.hasAccessToken()) {
    return true;
  }

  return router.createUrlTree(['/auth/login']);
};
