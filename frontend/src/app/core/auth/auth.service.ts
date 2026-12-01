import { HttpClient } from '@angular/common/http';
import { Injectable, Signal, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthResponse, LoginRequest, RegisterRequest, UserDto } from './auth.models';

// Claves de localStorage donde se guarda la sesión.
export const TOKEN_STORAGE_KEY = 'prode.token';
export const USER_STORAGE_KEY = 'prode.user';

interface Session {
  token: string;
  user: UserDto;
}

// Sesión del usuario: login, registro y logout. Guarda el token y el usuario en localStorage
// para que la sesión sobreviva a una recarga de la página.
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly session = signal<Session | null>(this.restoreSession());

  readonly currentUser: Signal<UserDto | null> = computed(() => this.session()?.user ?? null);
  readonly isAuthenticated: Signal<boolean> = computed(() => this.session() !== null);

  getToken(): string | null {
    return this.session()?.token ?? null;
  }

  login(request: LoginRequest): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${environment.apiUrl}/auth/login`, request)
      .pipe(tap((response) => this.startSession(response)));
  }

  register(request: RegisterRequest): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${environment.apiUrl}/auth/register`, request)
      .pipe(tap((response) => this.startSession(response)));
  }

  // Solo limpia la sesión; la navegación la decide quien llama.
  logout(): void {
    this.clearStorage();
    this.session.set(null);
  }

  private startSession(response: AuthResponse): void {
    localStorage.setItem(TOKEN_STORAGE_KEY, response.token);
    localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(response.user));
    this.session.set({ token: response.token, user: response.user });
  }

  // Una sesión a medias (token sin usuario o usuario ilegible) no sirve: se descarta entera.
  private restoreSession(): Session | null {
    const token = localStorage.getItem(TOKEN_STORAGE_KEY);
    const rawUser = localStorage.getItem(USER_STORAGE_KEY);
    if (!token || !rawUser) {
      this.clearStorage();
      return null;
    }

    try {
      const user = JSON.parse(rawUser) as UserDto | null;
      if (user && typeof user === 'object') {
        return { token, user };
      }
    } catch {
      // Usuario ilegible: se descarta la sesión abajo.
    }

    this.clearStorage();
    return null;
  }

  private clearStorage(): void {
    localStorage.removeItem(TOKEN_STORAGE_KEY);
    localStorage.removeItem(USER_STORAGE_KEY);
  }
}
