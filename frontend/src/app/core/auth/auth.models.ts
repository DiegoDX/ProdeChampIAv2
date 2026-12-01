// Interfaces que reflejan los DTO de autenticación del backend (Prode.Application.Auth.AuthContracts).

export interface RegisterRequest {
  email: string;
  displayName: string;
  password: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface UserDto {
  id: number;
  email: string;
  displayName: string;
  isAdmin: boolean;
}

export interface AuthResponse {
  token: string;
  user: UserDto;
}
