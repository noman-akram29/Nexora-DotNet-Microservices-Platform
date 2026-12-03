import { createReducer, on } from '@ngrx/store';
import * as AuthActions from './auth.actions';
import { UserState } from '../../core/models/auth.model';

export const initialState: UserState = {
  isAuthenticated: false,
  user: null,
  accessToken: null,
  loading: false,
  error: null
};

export const authReducer = createReducer(
  initialState,

  on(AuthActions.login, (state) => ({
    ...state,
    loading: true,
    error: null
  })),

  on(AuthActions.loginSuccess, (state, { response }) => ({
    ...state,
    isAuthenticated: !!(response.accessToken && response.user),
    accessToken: response.accessToken,
    user: response.user,
    loading: false,
    error: null
  })),

  on(AuthActions.loginFailure, (state, { error }) => ({
    ...state,
    isAuthenticated: false,
    accessToken: null,
    user: null,
    loading: false,
    error
  })),

  on(AuthActions.register, (state) => ({
    ...state,
    loading: true,
    error: null
  })),

  on(AuthActions.registerSuccess, (state) => ({
    ...state,
    loading: false,
    error: null
  })),

  on(AuthActions.registerFailure, (state, { error }) => ({
    ...state,
    loading: false,
    error
  })),

  on(AuthActions.loadAccount, (state) => ({
    ...state,
    loading: true,
    error: null
  })),

  on(AuthActions.loadAccountSuccess, (state, { response }) => ({
    ...state,
    isAuthenticated: !!(response.accessToken && response.user),
    accessToken: response.accessToken,
    user: response.user,
    loading: false,
    error: null
  })),

  on(AuthActions.loadAccountFailure, (state, { error }) => ({
    ...state,
    isAuthenticated: false,
    accessToken: null,
    user: null,
    loading: false,
    error
  })),

  on(AuthActions.tokenRefreshed, (state, { accessToken }) => ({
    ...state,
    isAuthenticated: !!(state.user && accessToken),
    accessToken,
    error: null
  })),

  on(AuthActions.sessionExpired, () => ({
    ...initialState
  })),

  on(AuthActions.logout, (state) => ({
    ...state,
    loading: true,
    error: null
  })),

  on(AuthActions.logoutSuccess, () => ({
    ...initialState
  })),

  on(AuthActions.clearError, (state) => ({
    ...state,
    error: null
  }))
);
