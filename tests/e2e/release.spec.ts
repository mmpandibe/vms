// Checks an installed release copy: the API serves the web app, with its headers, and people can sign in.
// Run: npx playwright test -c release.config.ts, with VMS_RELEASE_ACCOUNTS naming the accounts file of that copy.
import { expect, test } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { accessible } from './helpers.ts';

function account(role: string): { email: string; password: string } {
  const line = readFileSync(process.env.VMS_RELEASE_ACCOUNTS!, 'utf8').split(/\r?\n/).find((l) => l.startsWith(role + '\t'))!;
  const [, email, password] = line.split('\t');
  return { email, password };
}

test('the installed copy serves the web app safely and people sign in', async ({ page, request }) => {
  const problems: string[] = [];
  page.on('console', (m) => {
    if (m.type() === 'error') problems.push(m.text());
  });
  const first = await page.goto('/');
  const csp = first!.headers()['content-security-policy'];
  expect(csp).toContain("script-src 'self'");
  expect(csp).toContain("frame-ancestors 'none'");
  expect(first!.headers()['x-content-type-options']).toBe('nosniff');
  // HSTS is sent for real host names only; ASP.NET leaves it out for localhost on purpose.
  if (!page.url().includes('//localhost')) expect(first!.headers()['strict-transport-security']).toBeTruthy();
  await expect(page).toHaveURL(/sign-in/);
  await expect(page.locator('h1')).toHaveText('Sign in');
  await accessible(page);

  const { email, password } = account('ProjectManager');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.locator('h1')).toHaveText('Policies to accept');
  await page.getByLabel('I have read').check();
  await page.getByRole('button', { name: 'Accept and continue' }).click();
  await expect(page.locator('h1')).toHaveText('Vendor Management System');
  await expect(page.getByText('Your open work')).toBeVisible();
  await page.goto('/jobs');
  await expect(page.locator('h1')).toHaveText('Jobs and allocation');
  await accessible(page);
  expect(problems.filter((p) => p.includes('Content Security Policy'))).toEqual([]);

  // Health, scripts kept by the browser, unknown API addresses closed, and the API itself never framed.
  expect(await (await request.get('/health')).text()).toBe('Healthy');
  const script = (await page.locator('script[src]').first().getAttribute('src'))!;
  expect((await request.get('/' + script)).headers()['cache-control']).toContain('immutable');
  expect((await request.get('/api/no-such-address')).status()).toBe(404);
  expect((await request.get('/api/privacy/policies')).headers()['content-security-policy']).toContain("default-src 'none'");
});
