import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  LoginRequest,
  RegisterRequest,
  RegisterResponse,
  AuthResponse,
  VerifyEmailRequest,
  SendOtpRequest,
  ResetPasswordRequest,
  ChangePasswordRequest,
  UpdateEmailRequest
} from '../models/auth.model';

interface ApiEnvelope<T> {
  statusCode: number;
  error: string | null;
  message: string;
  data: T;
}

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/auth`;

  private unwrap<T>(request: Observable<ApiEnvelope<T>>): Observable<T> {
    return request.pipe(map(response => response.data));
  }

  login(payload: LoginRequest): Observable<AuthResponse> {
    return this.unwrap(
      this.http.post<ApiEnvelope<AuthResponse>>(
        `${this.baseUrl}/login`,
        payload,
        { withCredentials: true }
      )
    );
  }

  register(payload: RegisterRequest): Observable<RegisterResponse> {
    return this.unwrap(
      this.http.post<ApiEnvelope<RegisterResponse>>(
        `${this.baseUrl}/register`,
        payload
      )
    );
  }

  getAccount(): Observable<AuthResponse> {
    return this.unwrap(
      this.http.get<ApiEnvelope<AuthResponse>>(`${this.baseUrl}/account`)
    );
  }

  refreshToken(): Observable<AuthResponse> {
    return this.unwrap(
      this.http.get<ApiEnvelope<AuthResponse>>(
        `${this.baseUrl}/refresh`,
        { withCredentials: true }
      )
    );
  }

  logout(): Observable<{ message: string }> {
    return this.unwrap(
      this.http.post<ApiEnvelope<{ message: string }>>(
        `${this.baseUrl}/logout`,
        {},
        { withCredentials: true }
      )
    );
  }

  verifyEmail(payload: VerifyEmailRequest): Observable<{ message: string }> {
    return this.unwrap(
      this.http.post<ApiEnvelope<{ message: string }>>(
        `${this.baseUrl}/verify-email`,
        payload
      )
    );
  }

  resendOtp(
    payload: SendOtpRequest,
    otpType: 'REGISTER' | 'RESET_PASSWORD' = 'REGISTER'
  ): Observable<{ message: string }> {
    return this.unwrap(
      this.http.post<ApiEnvelope<{ message: string }>>(
        `${this.baseUrl}/resend-otp?otpType=${otpType}`,
        payload
      )
    );
  }

  sendOtpReset(payload: SendOtpRequest): Observable<{ message: string }> {
    return this.unwrap(
      this.http.post<ApiEnvelope<{ message: string }>>(
        `${this.baseUrl}/send-otp-reset`,
        payload
      )
    );
  }

  resetPassword(payload: ResetPasswordRequest): Observable<{ message: string }> {
    return this.unwrap(
      this.http.post<ApiEnvelope<{ message: string }>>(
        `${this.baseUrl}/reset-password`,
        payload
      )
    );
  }

  changePassword(payload: ChangePasswordRequest): Observable<{ message: string }> {
    return this.unwrap(
      this.http.patch<ApiEnvelope<{ message: string }>>(
        `${this.baseUrl}/change-password`,
        payload
      )
    );
  }

  updateEmail(payload: UpdateEmailRequest): Observable<{ message: string }> {
    return this.unwrap(
      this.http.put<ApiEnvelope<{ message: string }>>(
        `${this.baseUrl}/email`,
        payload
      )
    );
  }
}
