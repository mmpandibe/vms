import { defineConfig } from '@playwright/test';

// Own ports and databases, so a running app and its data are never touched.
export default defineConfig({
  testDir: '.',
  // The release check runs against an installed copy, with release.config.ts.
  testIgnore: 'release.spec.ts',
  forbidOnly: true,
  workers: 1,
  timeout: 120_000,
  expect: { timeout: 20_000 },
  reporter: 'list',
  globalTeardown: './teardown.ts',
  // The Edge already on this computer is used, so no browser is downloaded.
  use: { channel: 'msedge', baseURL: 'http://localhost:4300', trace: 'off' },
  webServer: [
    {
      command: 'node serve-api.ts',
      stdout: 'pipe',
      url: 'https://localhost:5543/health',
      ignoreHTTPSErrors: true,
      reuseExistingServer: false,
      timeout: 480_000,
    },
    {
      command: 'node serve-web.ts',
      url: 'http://localhost:4300',
      reuseExistingServer: false,
      timeout: 60_000,
    },
  ],
});
