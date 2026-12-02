import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessionCoordinator } from '../session/session-coordinator.service';
import { EntitlementKey, SessionStore } from '../session/session.store';

export const authGuard: CanActivateFn = async (_route, state) => {
  const sessionStore = inject(SessionStore);
  const coordinator = inject(SessionCoordinator);
  const router = inject(Router);

  if (!sessionStore.initialized()) {
    await coordinator.tryRestoreSession();
  }

  if (sessionStore.isAuthenticated()) {
    return true;
  }

  return router.createUrlTree(['/auth/login'], {
    queryParams: { returnUrl: state.url },
  });
};

export const adminGuard: CanActivateFn = async (_route, state) => {
  const sessionStore = inject(SessionStore);
  const coordinator = inject(SessionCoordinator);
  const router = inject(Router);

  if (!sessionStore.initialized()) {
    await coordinator.tryRestoreSession();
  }

  if (!sessionStore.isAuthenticated()) {
    return router.createUrlTree(['/auth/login'], {
      queryParams: { returnUrl: state.url },
    });
  }

  if (!sessionStore.isAdmin()) {
    return router.createUrlTree(['/app']);
  }

  return true;
};

export function entitlementGuard(entitlementKey: EntitlementKey): CanActivateFn {
  return async (_route, state) => {
    const sessionStore = inject(SessionStore);
    const coordinator = inject(SessionCoordinator);
    const router = inject(Router);

    if (!sessionStore.initialized()) {
      await coordinator.tryRestoreSession();
    }

    if (!sessionStore.isAuthenticated()) {
      return router.createUrlTree(['/auth/login'], {
        queryParams: { returnUrl: state.url },
      });
    }

    if (!sessionStore.hasEntitlement(entitlementKey)) {
      return router.createUrlTree(['/pricing'], {
        queryParams: { feature: entitlementKey },
      });
    }

    return true;
  };
}
