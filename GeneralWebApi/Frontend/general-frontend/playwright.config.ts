import { defineConfig, devices } from '@playwright/test';

/** End-to-end tests: the real application on a temporary database, see e2e/global-setup.ts */
export default defineConfig({
  testDir: './e2e',
  outputDir: './dist/e2e-results',
  globalSetup: './e2e/global-setup.ts',
  // One after the other: all tests share the same company
  workers: 1,
  // The first request after the start takes some seconds
  expect: { timeout: 15_000 },
  forbidOnly: !!process.env['CI'],
  reporter: 'list',
  use: {
    ...devices['Desktop Chrome'],
    baseURL: 'http://localhost:7399',
    locale: 'en-GB',
    screenshot: 'only-on-failure',
    trace: 'retain-on-failure',
  },
});
