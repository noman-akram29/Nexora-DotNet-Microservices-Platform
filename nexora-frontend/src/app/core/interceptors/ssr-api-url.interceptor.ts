import { HttpInterceptorFn } from '@angular/common/http';
import { InjectionToken, inject } from '@angular/core';

/**
 * Internal base URL of the API gateway (e.g. http://apigateway:8080).
 * Provided ONLY by the Node SSR server (server.ts); it is not provided in the browser.
 */
export const API_INTERNAL_URL = new InjectionToken<string | null>('API_INTERNAL_URL');

/**
 * While rendering on the server, a relative URL such as /api/v1/products has no meaningful host
 * (the server is not the browser). Send those calls straight to the gateway inside the private network.
 * In the browser the token is absent, so requests stay relative and go through the edge proxy.
 */
export const ssrApiUrlInterceptor: HttpInterceptorFn = (req, next) => {
  const internalUrl = inject(API_INTERNAL_URL, { optional: true });

  if (internalUrl && req.url.startsWith('/api/')) {
    return next(req.clone({ url: internalUrl + req.url }));
  }

  return next(req);
};
