import { expect, test } from '@playwright/test';
import { accessible, signIn, signUp } from './helpers.ts';

test.describe.configure({ mode: 'serial' });

let state: Awaited<ReturnType<import('@playwright/test').BrowserContext['storageState']>>;

test.beforeAll(async ({ browser }) => {
  const page = await browser.newPage();
  await signIn(page, await signUp(page));
  await expect(page.locator('h1')).toHaveText('Vendor Management System');
  state = await page.context().storageState();
  await page.close();
});

for (const path of ['/', '/account', '/not-a-page']) {
  for (const menu of ['open', 'closed']) {
    test(`${path}, menu ${menu}: axe AA, reflow and target size at three widths`, async ({ browser }) => {
      const context = await browser.newContext({ storageState: state });
      const page = await context.newPage();
      await page.addInitScript((m) => localStorage.setItem('vms-menu', m), menu);
      for (const width of [320, 768, 1366]) {
        await page.setViewportSize({ width, height: 800 });
        await page.goto(path);
        await expect(page.locator('h1')).toHaveCount(1);
        if (path === '/account') await expect(page.getByText('This session')).toBeVisible();
        await accessible(page);
      }
      await context.close();
    });
  }
}

test('keyboard: skip link, menu toggle, tooltip and Escape', async ({ browser }) => {
  const page = await (await browser.newContext({ storageState: state, viewport: { width: 1366, height: 800 } })).newPage();
  await page.goto('/');
  await expect(page.locator('h1')).toBeVisible();
  await page.keyboard.press('Tab');
  await expect(page.locator('.skip')).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page.locator('main')).toBeFocused();
  const toggle = page.locator('.toggle');
  await toggle.focus();
  await page.keyboard.press('Enter');
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  await page.keyboard.press('Tab');
  const label = page.locator('nav a .label').first();
  expect((await label.boundingBox())!.width).toBeGreaterThan(20);
  await page.keyboard.press('Escape');
  await expect.poll(async () => (await label.boundingBox())!.width).toBeLessThan(5);
  await page.reload();
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
});

test('moving to another page moves focus to its content and changes the title', async ({ browser }) => {
  const page = await (await browser.newContext({ storageState: state })).newPage();
  await page.goto('/not-a-page');
  await page.getByRole('link', { name: 'Go to the start page' }).click();
  await expect(page).toHaveTitle('Start | VMS');
  await expect(page.locator('main')).toBeFocused();
});
