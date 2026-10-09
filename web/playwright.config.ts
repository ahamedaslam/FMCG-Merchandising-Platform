import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end tests: a real browser against the real frontend AND the real API + PostgreSQL.
 *
 * Before running:
 *   1. Start the API (dotnet run --project src/FieldOps.Api --launch-profile http) on http://localhost:5180
 *   2. Set E2E_MANAGER_EMAIL / E2E_MANAGER_PASSWORD to the seeded manager account
 * Playwright starts the Vite dev server itself.
 *
 * Production build instead of the dev server: run `npm run build`, start the API, then set
 * E2E_BASE_URL=http://localhost:5180. The API serves the built SPA, and no Vite server is started.
 *
 * Use a development database: the tests create stores, employees and visits (with unique names).
 */
const executablePath = process.env.PLAYWRIGHT_CHROMIUM_PATH; // optional: use an already-installed Chromium
const externalBaseUrl = process.env.E2E_BASE_URL;

export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  // One test at a time: parallel browsers + Vite + the API overload a laptop, and a slow sign-in
  // then looks like a failure. Raise with E2E_WORKERS on a bigger machine.
  workers: Number(process.env.E2E_WORKERS ?? 1),
  retries: 0,
  reporter: [['list']],
  // The scenario tests drive two sessions through many screens; on a slower PC with the dev server
  // compiling pages on first use, the 30 s / 5 s defaults fail tests whose steps all succeed.
  timeout: 90_000,
  expect: { timeout: 10_000 },
  use: {
    baseURL: externalBaseUrl ?? 'http://localhost:5173',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    launchOptions: executablePath ? { executablePath } : {},
  },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'] } },
    { name: 'mobile', use: { ...devices['Pixel 7'] } },
  ],
  webServer: externalBaseUrl
    ? undefined
    : {
        command: 'npm run dev -- --strictPort',
        url: 'http://localhost:5173',
        reuseExistingServer: true,
        timeout: 60_000,
      },
});
