import { expect, test } from '@playwright/test';
import { PASSWORD, accessible, appCode, mail, signIn, signUp } from './helpers.ts';

for (const path of ['/sign-in', '/sign-up', '/reset-password']) {
  test(`${path}: axe AA, reflow and target size at three widths, and enlarged text`, async ({ page }) => {
    for (const width of [320, 768, 1366]) {
      await page.setViewportSize({ width, height: 800 });
      await page.goto(path);
      await expect(page.locator('h1')).toHaveCount(1);
      await accessible(page);
    }
    await page.addStyleTag({ content: 'html{font-size:200%}*{line-height:1.5!important;letter-spacing:.12em!important;word-spacing:.16em!important}' });
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
  });
}

test('sign up, sign in, sign out with the keyboard only', async ({ page }) => {
  const email = await signUp(page);
  await page.goto('/sign-in?next=%2Faccount');
  await page.getByLabel('Email').focus();
  await page.keyboard.type(email);
  await page.keyboard.press('Tab');
  await page.keyboard.type(PASSWORD);
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\/account$/);
  await expect(page.getByText(email)).toBeVisible();
  await page.getByRole('button', { name: 'Sign out' }).press('Enter');
  await expect(page.locator('h1')).toHaveText('Sign in');
  await page.goto('/account');
  await expect(page).toHaveURL(/\/sign-in/);
});

test('nothing about the person is kept in browser storage or the address', async ({ page }) => {
  const email = await signUp(page);
  await signIn(page, email);
  await expect(page.getByText(email)).toBeVisible();
  const kept = await page.evaluate(() => JSON.stringify([{ ...localStorage }, { ...sessionStorage }, document.cookie, location.href]));
  expect(kept).not.toContain(email);
  expect(kept).not.toContain('__Host-vms');
});

test('sign-up errors stand beside their fields and in a focused list', async ({ page }) => {
  await page.goto('/sign-up');
  await page.getByLabel('Company', { exact: true }).check();
  await page.getByLabel('Email (your username)').fill('not an email');
  await page.getByLabel('Password').fill('short');
  await page.getByRole('button', { name: 'Send verification code' }).click();
  await expect(page.getByRole('alert')).toBeFocused();
  await expect(page.locator('#email')).toHaveAttribute('aria-invalid', 'true');
  await expect(page.locator('#email-error')).toContainText('name@example.com');
  await expect(page.locator('#password-error')).toContainText('12 characters');
  await accessible(page);
  await page.getByRole('link', { name: 'Company name' }).click();
  await expect(page.locator('#companyName')).toBeFocused();
});

test('a wrong password gives one neutral message', async ({ page }) => {
  await signIn(page, 'nobody@example.test');
  await expect(page.getByRole('alert')).toContainText('email or password is not right');
  await accessible(page);
});

test('authenticator app: set up, second step, recovery code, and safe pages', async ({ page }) => {
  const email = await signUp(page);
  await signIn(page, email);
  await page.getByRole('link', { name: 'Account security' }).click();
  await page.getByRole('button', { name: 'Add an authenticator app' }).click();
  await expect(page.getByRole('heading', { name: 'Set up the authenticator app' })).toBeFocused();
  const key = (await page.locator('.key').textContent())!;
  await accessible(page);
  await page.getByLabel('Code from the app').fill(appCode(key));
  await page.getByRole('button', { name: 'Confirm', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Save your recovery codes' })).toBeFocused();
  const codes = await page.locator('.codes code').allTextContents();
  expect(codes).toHaveLength(10);
  await accessible(page);
  await page.getByRole('button', { name: 'I have saved the codes' }).click();
  await expect(page.getByText('10 recovery codes left')).toBeVisible();
  await page.getByRole('button', { name: 'Sign out' }).click();

  await signIn(page, email);
  await expect(page.locator('h1')).toHaveText('Confirm it is you');
  await accessible(page);
  await page.goto('/account');
  await expect(page.locator('h1')).toHaveText('Confirm it is you');
  await page.getByLabel('Code from your authenticator app').fill('000000');
  await page.getByRole('button', { name: 'Continue' }).click();
  await expect(page.getByRole('alert')).toBeVisible();
  await page.getByRole('button', { name: 'Use a recovery code' }).click();
  await page.getByLabel('Recovery code').fill(codes[0]);
  await page.getByRole('button', { name: 'Continue' }).click();
  await expect(page.locator('h1')).toHaveText('Account security');
});

test('passkey: add it, then sign in without a password', async ({ page }) => {
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('WebAuthn.enable');
  await cdp.send('WebAuthn.addVirtualAuthenticator', {
    options: { protocol: 'ctap2', transport: 'internal', hasResidentKey: true, hasUserVerification: true, isUserVerified: true, automaticPresenceSimulation: true },
  });
  const email = await signUp(page);
  await signIn(page, email);
  await page.getByRole('link', { name: 'Account security' }).click();
  await page.getByRole('button', { name: 'Add a passkey' }).click();
  await page.getByRole('button', { name: 'I have saved the codes' }).click();
  await expect(page.getByText('Passkey', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Sign out' }).click();
  await page.getByRole('button', { name: 'Sign in with a passkey' }).click();
  await expect(page.locator('h1')).toHaveText('Vendor Management System');
  await expect(page.getByText(email)).toBeVisible();

  await page.getByRole('button', { name: 'Sign out' }).click();
  await signIn(page, email);
  await expect(page.locator('h1')).toHaveText('Confirm it is you');
  await page.getByRole('button', { name: 'Use a passkey' }).click();
  await expect(page.locator('h1')).toHaveText('Vendor Management System');
});

test('password reset by email link, which leaves the address bar', async ({ page }) => {
  const email = await signUp(page);
  await page.goto('/reset-password');
  await page.getByLabel('Email').fill(email);
  await page.getByRole('button', { name: 'Send a reset link' }).click();
  await expect(page.getByRole('heading', { name: 'Check your email' })).toBeFocused();
  const link = /http:\S+/.exec(await mail(email, 'reset-password#'))![0];
  await page.goto('about:blank');
  await page.goto(link);
  await expect(page.locator('h1')).toHaveText('Choose a new password');
  await expect(page).toHaveURL(/\/reset-password$/);
  await accessible(page);
  await page.getByLabel('New password').fill('short');
  await page.getByRole('button', { name: 'Save new password' }).click();
  await expect(page.locator('#password-error')).toContainText('12 characters');
  await page.getByLabel('New password').fill('cloud ladder orange seven');
  await page.getByRole('button', { name: 'Save new password' }).click();
  await expect(page.getByRole('heading', { name: 'Password changed' })).toBeFocused();
  await signIn(page, email, 'cloud ladder orange seven');
  await expect(page.locator('h1')).toHaveText('Vendor Management System');
});

test('time limit: warning, staying, then signing out and coming back to the same page', async ({ page }) => {
  await page.clock.install();
  const email = await signUp(page);
  await signIn(page, email);
  await page.getByRole('link', { name: 'Account security' }).click();
  // Wait until the page has its data, because every answer counts as use.
  await expect(page.getByText('This session')).toBeVisible();
  await page.clock.fastForward('28:30');
  await page.clock.runFor(6000);
  const dialog = page.getByRole('dialog', { name: 'Do you want to stay signed in?' });
  await expect(dialog).toBeVisible();
  await accessible(page);
  await dialog.getByRole('button', { name: 'Stay signed in' }).click();
  await expect(dialog).toBeHidden();
  await page.clock.fastForward('31:00');
  await page.clock.runFor(6000);
  await expect(page.locator('h1')).toHaveText('Sign in');
  await expect(page.getByRole('status')).toContainText('time limit');
  await expect(page).toHaveURL(/next=%2Faccount/);
  // The server ended the session too, not only the page.
  await page.goto('/account');
  await expect(page.locator('h1')).toHaveText('Sign in');
});

test('signing out in one tab closes the other tab', async ({ context, page }) => {
  const email = await signUp(page);
  await signIn(page, email);
  await expect(page.getByText(email)).toBeVisible();
  const second = await context.newPage();
  await second.goto('/account');
  await expect(second.getByText('This session')).toBeVisible();
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(second.locator('h1')).toHaveText('Sign in');
});

test('a session ended elsewhere sends the person to sign in', async ({ page, browser }) => {
  const email = await signUp(page);
  await signIn(page, email);
  await expect(page.getByText(email)).toBeVisible();
  const other = await (await browser.newContext()).newPage();
  await signIn(other, email);
  await other.getByRole('link', { name: 'Account security' }).click();
  await other.getByRole('button', { name: 'End all other sessions' }).click();
  await expect(other.getByRole('status')).toContainText('other sessions were ended');
  await page.getByRole('link', { name: 'Account security' }).click();
  await expect(page.locator('h1')).toHaveText('Sign in');
});
