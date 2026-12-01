import { Injectable, Signal, computed, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { AuthResponse, LoginRequest, RegisterRequest, UserDto } from './auth.models';

// Claves de localStorage donde se guarda la sesión.
export const TOKEN_STORAGE_KEY = 'prode.token';
export const USER_STORAGE_KEY = 'prode.user';

// Stub: la lógica se implementa en el issue #10.
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly user = signal<UserDto | null>(null);

  readonly currentUser: Signal<UserDto | null> = this.user.asReadonly();
  readonly isAuthenticated: Signal<boolean> = computed(() => false);

  getToken(): string | null {
    return null;
  }

  login(_request: LoginRequest): Observable<AuthResponse> {
    throw new Error('Not implemented');
  }

  register(_request: RegisterRequest): Observable<AuthResponse> {
    throw new Error('Not implemented');
  }

  logout(): void {
    throw new Error('Not implemented');
  }
}
