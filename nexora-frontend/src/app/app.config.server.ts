import { provideServerRendering } from '@angular/ssr';
import { mergeApplicationConfig, ApplicationConfig } from '@angular/core';
import { appConfig } from './app.config';
import { API_INTERNAL_URL } from './core/interceptors/ssr-api-url.interceptor';

const serverConfig: ApplicationConfig = {
  providers: [
    provideServerRendering(),
    {
      provide: API_INTERNAL_URL,
      useValue: process.env['API_INTERNAL_URL'] ?? null
    }
  ]
};

export const config = mergeApplicationConfig(appConfig, serverConfig);
