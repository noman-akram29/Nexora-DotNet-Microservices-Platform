import { inject, PLATFORM_ID } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { CanActivateFn, Router } from '@angular/router';
import { Store } from '@ngrx/store';
import { map, take } from 'rxjs';
import { selectCurrentUser } from '../../store/auth/auth.selectors';

export const adminGuard: CanActivateFn = () => {
  const platformId = inject(PLATFORM_ID);
  const router = inject(Router);
  const store = inject(Store);

  if (!isPlatformBrowser(platformId)) {
    return true;
  }

  return store.select(selectCurrentUser).pipe(
    take(1),
    map(user =>
      user?.role?.name?.toUpperCase() === 'ADMIN'
        ? true
        : router.createUrlTree(['/'])
    )
  );
};
