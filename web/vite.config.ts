import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

// The backend URL used by the dev-server proxy. Override with FIELDOPS_API_URL if yours differs.
const apiUrl = process.env.FIELDOPS_API_URL ?? 'http://localhost:5180';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    // The browser only ever talks to http://localhost:5173. Vite forwards /api to the backend,
    // so the session cookie is same-origin and SameSite=Strict works without CORS.
    proxy: {
      '/api': { target: apiUrl, changeOrigin: false },
    },
  },
  build: {
    // Production: the ASP.NET Core API serves these files, so there is still only one origin.
    outDir: '../src/FieldOps.Api/wwwroot',
    emptyOutDir: true,
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    css: false,
    include: ['src/**/*.test.{ts,tsx}'],
    restoreMocks: true,
    // Generous limits: with every file running in parallel on a slower PC, a Mantine page can take
    // several seconds to render. A real hang still fails; a slow-but-correct render no longer does.
    testTimeout: 20_000,
  },
});
