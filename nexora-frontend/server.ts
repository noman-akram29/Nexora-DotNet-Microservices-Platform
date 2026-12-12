import { APP_BASE_HREF } from '@angular/common';
import { CommonEngine } from '@angular/ssr/node';
import express from 'express';
import { fileURLToPath } from 'node:url';
import { dirname, join, resolve } from 'node:path';
import bootstrap from './src/main.server';
import { API_INTERNAL_URL } from './src/app/core/interceptors/ssr-api-url.interceptor';

export function app(): express.Express {
  const server = express();
  const serverDistFolder = dirname(fileURLToPath(import.meta.url));
  const browserDistFolder = resolve(serverDistFolder, '../browser');
  const indexHtml = join(serverDistFolder, 'index.server.html');

  // Angular SSR validates the request hostname to mitigate host-header/SSRF attacks.
  // Keep local deployment hosts explicit; production hostnames must be supplied through NG_ALLOWED_HOSTS.
  const allowedHosts = (process.env['NG_ALLOWED_HOSTS'] ?? 'localhost,127.0.0.1,nexora.local')
    .split(',')
    .map((host) => host.trim())
    .filter(Boolean);

  const commonEngine = new CommonEngine({ allowedHosts });

  // Do not advertise the server technology.
  server.disable('x-powered-by');

  server.set('view engine', 'html');
  server.set('views', browserDistFolder);

  // Liveness/readiness probe for Docker, Kubernetes and load balancers. Registered before everything else.
  server.get('/healthz', (_req, res) => {
    res.status(200).type('text/plain').send('ok');
  });

  // Cache policy: files whose name contains a content hash (chunk-AB12CD34.js, styles-AB12CD34.css) never change,
  // so they may be cached for a year. Everything else - above all the HTML pages - must be re-validated, otherwise
  // visitors keep seeing the old app for up to a year after a deployment.
  const HASHED_ASSET = /-[A-Za-z0-9]{8}\.(?:js|css|woff2?|ttf|eot)$/;

  server.get(
    '**',
    express.static(browserDistFolder, {
      index: 'index.html',
      cacheControl: false,
      setHeaders: (res, filePath) => {
        res.setHeader(
          'Cache-Control',
          HASHED_ASSET.test(filePath) ? 'public, max-age=31536000, immutable' : 'no-cache'
        );
      }
    })
  );

  server.get('**', (req, res, next) => {
    const { protocol, originalUrl, baseUrl, headers } = req;

    commonEngine
      .render({
        bootstrap,
        documentFilePath: indexHtml,
        url: `${protocol}://${headers.host}${originalUrl}`,
        publicPath: browserDistFolder,
        providers: [
          { provide: APP_BASE_HREF, useValue: baseUrl },
          // Server-side API calls go to the gateway over the private network (not through the public edge).
          { provide: API_INTERNAL_URL, useValue: process.env['API_INTERNAL_URL'] ?? null }
        ]
      })
      .then((html) => res.send(html))
      .catch((err) => next(err));
  });

  return server;
}

function run(): void {
  const port = process.env['PORT'] || 4000;
  const server = app();
  const httpServer = server.listen(port, () => {
    console.log(`Node Express server listening on http://localhost:${port}`);
  });

  // Node runs as PID 1 inside the container, so it must handle the stop signal itself to shut down cleanly.
  for (const signal of ['SIGTERM', 'SIGINT'] as const) {
    process.on(signal, () => {
      httpServer.close(() => process.exit(0));
      setTimeout(() => process.exit(0), 5000).unref();
    });
  }
}

run();
