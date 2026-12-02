import { defineConfig } from '@playwright/test';

// Checks an installed release copy. Start it first (see release.spec.ts); nothing is started here.
export default defineConfig({
  testDir: '.',
  testMatch: 'release.spec.ts',
  forbidOnly: true,
  workers: 1,
  timeout: 120_000,
  expect: { timeout: 20_000 },
  reporter: 'list',
  use: { channel: 'msedge', baseURL: process.env.VMS_RELEASE ?? 'https://localhost:5643', ignoreHTTPSErrors: true, trace: 'off' },
});
