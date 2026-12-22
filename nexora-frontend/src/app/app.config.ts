import { ApplicationConfig, isDevMode, provideZoneChangeDetection } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideClientHydration, withNoIncrementalHydration } from '@angular/platform-browser';
import { provideAnimations } from '@angular/platform-browser/animations';
import { provideStore } from '@ngrx/store';
import { provideEffects } from '@ngrx/effects';
import { provideStoreDevtools } from '@ngrx/store-devtools';
import { provideNzI18n, en_US } from 'ng-zorro-antd/i18n';
import { registerLocaleData } from '@angular/common';
import en from '@angular/common/locales/en';

import { routes } from './app.routes';
import { authReducer } from './store/auth/auth.reducer';
import { AuthEffects } from './store/auth/auth.effects';
import { productsReducer } from './store/products/products.reducer';
import { ProductsEffects } from './store/products/products.effects';
import { ssrApiUrlInterceptor } from './core/interceptors/ssr-api-url.interceptor';
import { authInterceptor } from './core/interceptors/auth.interceptor';
import { loadingInterceptor } from './core/interceptors/loading.interceptor';
import { authInitializerProvider } from './core/services/auth.initializer';
import { provideNzDateFnsAdapter } from 'ng-zorro-antd/core/time';

registerLocaleData(en);

export const appConfig: ApplicationConfig = {
  providers: [
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(routes),
    provideClientHydration(withNoIncrementalHydration()),
    provideHttpClient(
      withFetch(),
      withInterceptors([ssrApiUrlInterceptor, authInterceptor, loadingInterceptor])
    ),
    provideAnimations(),
    provideNzI18n(en_US),
    provideStore({
      auth: authReducer,
      products: productsReducer
    }),
    provideEffects([AuthEffects, ProductsEffects]),
    authInitializerProvider,
    provideStoreDevtools({
      maxAge: 25,
      logOnly: !isDevMode()
    }),
    provideNzDateFnsAdapter()
  ]
};
