import { createAction, props } from '@ngrx/store';
import {
  LoginRequest,
  RegisterRequest,
  RegisterResponse,
  AuthResponse
} from '../../core/models/auth.model';

export const login = createAction(
  '[Auth] Login',
  props<{ payload: LoginRequest }>()
);

export const loginSuccess = createAction(
  '[Auth] Login Success',
  props<{ response: AuthResponse }>()
);

export const loginFailure = createAction(
  '[Auth] Login Failure',
  props<{ error: string }>()
);

export const register = createAction(
  '[Auth] Register',
  props<{ payload: RegisterRequest }>()
);

export const registerSuccess = createAction(
  '[Auth] Register Success',
  props<{ response: RegisterResponse }>()
);

export const registerFailure = createAction(
  '[Auth] Register Failure',
  props<{ error: string }>()
);

export const loadAccount = createAction('[Auth] Load Account');

export const loadAccountSuccess = createAction(
  '[Auth] Load Account Success',
  props<{ response: AuthResponse }>()
);

export const loadAccountFailure = createAction(
  '[Auth] Load Account Failure',
  props<{ error: string }>()
);

export const tokenRefreshed = createAction(
  '[Auth] Token Refreshed',
  props<{ accessToken: string }>()
);

export const sessionExpired = createAction('[Auth] Session Expired');

export const logout = createAction('[Auth] Logout');

export const logoutSuccess = createAction('[Auth] Logout Success');

export const clearError = createAction('[Auth] Clear Error');
