import AxeBuilder from '@axe-core/playwright';
import { Page, expect } from '@playwright/test';
import { createHmac, randomUUID } from 'node:crypto';
import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { ACCOUNTS, MAIL } from './run-state.ts';

export const PASSWORD = 'river stone lamp seven';
const AA = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'];

export async function accessible(page: Page): Promise<void> {
  // Right after a page is opened, the menu has no text yet.
  await expect(page.locator('h1').first()).toBeVisible();
  const result = await new AxeBuilder({ page }).withTags(AA).analyze();
  expect(result.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target).join(' ')}`)).toEqual([]);
  const twice = await page.evaluate(() => {
    const ids = [...document.querySelectorAll('[id]')].map((e) => e.id);
    return ids.filter((id, i) => ids.indexOf(id) !== i);
  });
  expect(twice).toEqual([]);
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow).toBeLessThanOrEqual(0);
  for (const target of await page.locator('a:not(.skip), button, input:not([type=radio]):not([type=checkbox]):not(.visually-hidden), select').all()) {
    const box = await target.boundingBox();
    const inText = await target.evaluate((e) => e.tagName === 'A' && e.parentElement?.tagName === 'P');
    if (box && !inText) expect(Math.min(box.width, box.height), await target.evaluate((e) => e.outerHTML)).toBeGreaterThanOrEqual(24);
  }
}

/** The invented account of a role, made for this run. */
export function account(role: string): { email: string; password: string } {
  const line = readFileSync(ACCOUNTS, 'utf8').split(/\r?\n/).find((l) => l.startsWith(role + '\t'))!;
  const [, email, password] = line.split('\t');
  return { email, password };
}

/** Emails by address, newest first. */
export async function mail(to: string, has: string): Promise<string> {
  for (let i = 0; i < 40; i++) {
    const found = readdirSync(MAIL)
      .sort()
      .reverse()
      .map((f) => readFileSync(join(MAIL, f), 'utf8'))
      .find((t) => t.startsWith(`To: ${to}\n`) && t.includes(has));
    if (found) return found;
    await new Promise((r) => setTimeout(r, 250));
  }
  throw new Error('No email');
}

export async function signUp(page: Page, company?: string, country = 'IN', email = `e2e-${randomUUID()}@example.test`): Promise<string> {
  await page.goto('/sign-up');
  if (company) {
    await page.getByLabel('Company', { exact: true }).check();
    await page.getByLabel('Company name').fill(company);
  }
  await page.getByLabel('Email (your username)').fill(email);
  await page.getByLabel('Password').fill(PASSWORD);
  await page.getByLabel(/^Country of/).selectOption(country);
  await page.getByLabel('I have read').check();
  await page.getByRole('button', { name: 'Send verification code' }).click();
  await expect(page.getByRole('heading', { name: 'Enter your code' })).toBeFocused();
  const code = /code is (\d{8})/.exec(await mail(email, 'code is'))![1];
  await page.getByLabel('Verification code').fill(code);
  await page.getByRole('button', { name: 'Confirm' }).click();
  await expect(page.getByRole('heading', { name: 'Account created' })).toBeFocused();
  return email;
}

export async function signIn(page: Page, email: string, password = PASSWORD): Promise<void> {
  await page.goto('/sign-in');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
}

export function appCode(key: string, at = Date.now()): string {
  let bits = '';
  for (const c of key.replace(/\s/g, '')) bits += 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'.indexOf(c).toString(2).padStart(5, '0');
  const secret = Buffer.from((bits.match(/.{8}/g) ?? []).map((b) => parseInt(b, 2)));
  const counter = Buffer.alloc(8);
  counter.writeBigInt64BE(BigInt(Math.floor(at / 30000)));
  const hash = createHmac('sha1', secret).update(counter).digest();
  const offset = hash[19] & 15;
  return String((hash.readInt32BE(offset) & 0x7fffffff) % 1_000_000).padStart(6, '0');
}

/** Calls the API from the signed-in page, for steps that other tests already check on the screen. */
export async function api(page: Page, method: string, path: string, body?: unknown): Promise<unknown> {
  return page.evaluate(
    async ([m, p, b]) => {
      const token = decodeURIComponent(/XSRF-TOKEN=([^;]+)/.exec(document.cookie)![1]);
      const answer = await fetch('/api/' + p, { method: m as string, headers: { 'X-XSRF-TOKEN': token, 'Content-Type': 'application/json' }, body: b === undefined ? undefined : JSON.stringify(b) });
      const text = await answer.text();
      if (!answer.ok) throw new Error(`${p} ${answer.status} ${text}`);
      return text ? JSON.parse(text) : null;
    },
    [method, path, body] as const,
  );
}

/** A freelancer who has sent the form and signed the NDA. Gives the last name. */
export async function registered(page: Page, services: string, invited?: string): Promise<string> {
  const email = await signUp(page, undefined, 'GB', invited);
  await signIn(page, email);
  await expect(page.locator('h1')).toHaveText('Vendor Management System');
  const last = 'Sample' + randomUUID().slice(0, 8);
  const fields = { firstName: 'Asha', lastName: last, adult: 'yes', mobile: '+44 20 7946 0000', street: '1 Sample Street', city: 'London', pinCode: 'N1', experienceYears: '8', services, platforms: 'Word', specializations: 'Science', languages: 'English', workType: 'PART' };
  await api(page, 'PUT', 'registration/fields', { fields: Object.entries(fields).map(([name, value]) => ({ name, value })) });
  await api(page, 'PUT', 'registration/answers', { answers: { SI01: 'yes', SI02: 'yes', SI03: 'yes', SI04: 'yes', SI05: 'yes' } });
  await api(page, 'PUT', 'privacy/consents/ai-review');
  await api(page, 'POST', 'registration/submit', { declared: true });
  await api(page, 'POST', 'onboarding/nda', { way: 'typed', name: 'Asha ' + last, agree: true });
  return last;
}

/** A vendor on the active roster of "Sample unit": invited directly, without questions and contract. Gives the last name. */
export async function onRoster(bu: Page, page: Page, service: string, unitCode: string): Promise<string> {
  const email = `direct-${randomUUID()}@example.test`;
  const units = (await api(bu, 'GET', 'invitations')) as { units: { id: string; name: string }[] };
  const unitId = units.units.find((u) => u.name === 'Sample unit')!.id;
  await api(bu, 'POST', 'invitations', { route: 'direct', kind: 'individual', name: 'Asha Sample', email, service, unitId, customerChecked: true, shortForm: true, needsContract: false, needsBank: false });
  const link = /invitation#id=([0-9a-f-]+)&key=([0-9a-f]+)/.exec(await mail(email, '/invitation#'))!;
  await api(bu, 'POST', 'invitations/answer/accept', { id: link[1], key: link[2] });
  await signUp(page, undefined, 'GB', email);
  await signIn(page, email);
  await expect(page.locator('h1')).toHaveText('Vendor Management System');
  const last = 'Roster' + randomUUID().slice(0, 8);
  const fields = { firstName: 'Asha', lastName: last, adult: 'yes', mobile: '+44 20 7946 0000', street: '1 Sample Street', city: 'London', pinCode: 'N1', experienceYears: '8', platforms: 'Word', specializations: 'Science', languages: 'English', workType: 'PART' };
  await api(page, 'PUT', 'registration/fields', { fields: Object.entries(fields).map(([name, value]) => ({ name, value })) });
  await api(page, 'POST', 'registration/submit', { declared: true });
  await api(page, 'PUT', 'capacity/' + service, { unit: unitCode, perDay: 30 });
  return last;
}

/** A customer, a title and a rule for graphics with these vendors. Gives the id of the title. */
export async function titleWith(bu: Page, names: string[], options: { qc?: string; threshold?: number; service?: string; publisher?: string } = {}): Promise<string> {
  const service = options.service ?? 'GR';
  const id = randomUUID().slice(0, 8);
  const unitId = ((await api(bu, 'GET', 'customers')) as { units: { id: string }[] }).units[0].id;
  const customer = ((await api(bu, 'POST', 'customers', { code: 'TW-' + id, name: options.publisher ?? 'Sample Publisher ' + id, unitId })) as { id: string }).id;
  if (service !== 'GR') await api(bu, 'PUT', `customers/${customer}/upload-rules/${service}`, { pattern: '{code}*', types: ['pdf'], maxMegabytes: 1 });
  const view = (await api(bu, 'GET', 'customers/' + customer)) as { candidates: { vendorId: string; name: string }[]; options: { pms: { id: string; name: string }[] } };
  const ids = names.map((n) => view.candidates.find((c) => c.name.endsWith(n))!.vendorId);
  for (const vendorId of ids) await api(bu, 'POST', `customers/${customer}/vendors`, { vendorId, service });
  const pm = view.options.pms.find((p) => p.name === 'Sample Project Manager')!.id;
  const threshold = options.threshold ? { thresholdUnit: 'IMAGE', thresholdValue: options.threshold } : {};
  const title = ((await api(bu, 'POST', `customers/${customer}/titles`, { activity: 'BOOK', code: 'BK-1', name: 'Book ' + id, complexity: 1, pm, isActive: true, cycle: 'MONTH', alertDays: 1, ...threshold })) as { id: string }).id;
  await api(bu, 'PUT', `titles/${title}/rules/${service}`, { mode: 'auto', pool: 'dedicated', method: 'primary-secondary', qc: options.qc ?? 'none', vendors: ids, version: 0 });
  return title;
}

/** One file becomes one job. Gives its key. */
export async function newJob(page: Page, title: string, article: string, units = 5, service = 'GR'): Promise<string> {
  return page.evaluate(
    async ([t, a, u, s]) => {
      const token = decodeURIComponent(/XSRF-TOKEN=([^;]+)/.exec(document.cookie)![1]);
      const due = new Date(Date.now() + 14 * 86_400_000).toISOString().slice(0, 10);
      const answer = await fetch(`/api/jobs?title=${t}&service=${s}&article=${a}&units=${u}&unit=IMAGE&due=${due}&priority=Medium`, { method: 'PUT', headers: { 'X-XSRF-TOKEN': token, 'X-File-Name': a + '.pdf', 'Content-Type': 'application/octet-stream' }, body: '%PDF-1.7 in' });
      if (!answer.ok) throw new Error(await answer.text());
      return ((await answer.json()) as { key: string }).key;
    },
    [title, article, units, service] as const,
  );
}
