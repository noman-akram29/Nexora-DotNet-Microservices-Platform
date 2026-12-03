import { createFeatureSelector, createSelector } from '@ngrx/store';
import { UserState } from '../../core/models/auth.model';

export const selectAuthState = createFeatureSelector<UserState>('auth');

export const selectIsAuthenticated = createSelector(
  selectAuthState,
  (state) => state.isAuthenticated
);

export const selectCurrentUser = createSelector(
  selectAuthState,
  (state) => state.user
);

export const selectAuthLoading = createSelector(
  selectAuthState,
  (state) => state.loading
);

export const selectAuthError = createSelector(
  selectAuthState,
  (state) => state.error
);

export const selectAccessToken = createSelector(
  selectAuthState,
  (state) => state.accessToken
);
