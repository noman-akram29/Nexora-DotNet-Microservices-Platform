export interface LoginRequest {
  username: string;
  password: string;
}

export interface RegisterRequest {
  username: string;
  email: string;
  password: string;
}

export interface RegisterResponse {
  id: string;
  username: string;
  email: string;
  createdAt: string;
}

export interface VerifyEmailRequest {
  email: string;
  otpCode: string;
}

export interface SendOtpRequest {
  email: string;
}

export interface ResetPasswordRequest {
  email: string;
  otpCode: string;
  newPassword: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

export interface UpdateEmailRequest {
  email: string;
  currentPassword?: string;
  newPassword?: string;
}

export interface AuthPermission {
  id: string;
  name: string;
  apiPath: string;
  method: string;
  module: string;
}

export interface AuthRole {
  id: string;
  name: string;
  permissions: AuthPermission[];
}

export interface AuthUser {
  id: string;
  email: string;
  username: string;
  role: AuthRole | null;
}

export interface AuthResponse {
  accessToken: string | null;
  user: AuthUser | null;
}

export type AccountInfo = AuthUser;

export interface UserState {
  isAuthenticated: boolean;
  user: AccountInfo | null;
  accessToken: string | null;
  loading: boolean;
  error: string | null;
}
