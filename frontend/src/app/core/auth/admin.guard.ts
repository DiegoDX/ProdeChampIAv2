import { CanActivateFn } from '@angular/router';

// Stub sin comportamiento (tests primero, issue #31).
export const adminGuard: CanActivateFn = () => {
  throw new Error('Not implemented');
};
