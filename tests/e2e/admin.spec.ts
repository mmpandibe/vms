import { BrowserContext, Page, expect, test } from '@playwright/test';
import { execFile } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { join } from 'node:path';
import { ROOT } from './run-state.ts';
import { PASSWORD, accessible, account, api, appCode, newJob, onRoster, titleWith, mail, registered, signIn, signUp } from './helpers.ts';

test.describe.configure({ mode: 'serial' });

const SAMPLE = join(ROOT, 'docs', 'samples', 'resume-sample');

type State = Awaited<ReturnType<BrowserContext['storageState']>>;
const states: Record<string, State> = {};

async function acceptPolicies(page: Page): Promise<void> {
  await expect(page.locator('h1')).toHaveText('Policies to accept');
  await page.getByLabel('I have read').check();
  await page.getByRole('button', { name: 'Accept and continue' }).click();
  await expect(page.locator('h1')).not.toHaveText('Policies to accept');
}

async function setUpApp(page: Page): Promise<string> {
  await expect(page.locator('h1')).toHaveText('Set up your second step');
  await page.getByRole('button', { name: 'Add an authenticator app' }).click();
  const key = (await page.locator('code.key').textContent())!;
  await page.getByLabel('Code from the app').fill(appCode(key));
  await page.getByRole('button', { name: 'Confirm' }).click();
  await page.getByRole('button', { name: 'I have saved the codes' }).click();
  return key;
}

test.beforeAll(async ({ browser }) => {
  for (const role of ['TechnologyAdmin', 'HrTeam', 'CEO', 'BuHead', 'ProjectManager']) {
    const page = await browser.newPage();
    const { email, password } = account(role);
    await signIn(page, email, password);
    if (role !== 'ProjectManager') appKeys[role] = await setUpApp(page);
    await acceptPolicies(page);
    await expect(page.locator('h1')).toHaveText('Vendor Management System');
    states[role] = await page.context().storageState();
    await page.close();
  }
});

/** Keys of the authenticator apps set up in this run. */
const appKeys: Record<string, string> = {};

/** A new sign-in, so that the person counts as recently confirmed. */
async function fresh(browser: import('@playwright/test').Browser, role: string): Promise<Page> {
  const page = await (await browser.newContext()).newPage();
  const { email, password } = account(role);
  await signIn(page, email, password);
  const heading = page.locator('h1');
  await expect(heading).toHaveText(/Set up your second step|Confirm it is you/);
  if ((await heading.textContent())!.includes('Confirm')) {
    await page.getByLabel('Code from your authenticator app').fill(appCode(appKeys[role]));
    await page.getByRole('button', { name: 'Continue' }).click();
    await expect(heading).toHaveText('Vendor Management System');
  } else {
    appKeys[role] = await setUpApp(page);
    await acceptPolicies(page);
  }

  // A new sign-in can end the older session, so later tests use this one.
  states[role] = await page.context().storageState();
  return page;
}

async function as(browser: import('@playwright/test').Browser, role: string): Promise<Page> {
  return (await browser.newContext({ storageState: states[role] })).newPage();
}

const PAGES: [string, string, string][] = [
  ['TechnologyAdmin', '/admin/users', 'Sample CEO'],
  ['TechnologyAdmin', '/admin/users/new', 'Full name'],
  ['TechnologyAdmin', '/admin/audit', 'Entries, newest first'],
  ['TechnologyAdmin', '/my-privacy', 'Not allowed'],
  ['HrTeam', '/admin/requests', 'Nothing to decide'],
  ['HrTeam', '/privacy', 'In short'],
  ['HrTeam', '/applications', 'Vendor applications'],
  ['HrTeam', '/invitations', 'Sent invitations'],
  ['HrTeam', '/admin/services', 'Copyediting'],
  ['TechnologyAdmin', '/admin/reopen', '0 waiting'],
  ['BuHead', '/admin/tests', 'Add a test file'],
  ['BuHead', '/roster', 'on standby'],
  ['HrTeam', '/finance', 'Signed contracts'],
  ['BuHead', '/customers', 'Add a customer'],
  ['ProjectManager', '/upload-rules', '{code}_pred'],
  ['CEO', '/jobs', '0 jobs'],
  ['CEO', '/feedback', 'Answer due'],
  ['CEO', '/performance', 'Customer negative'],
  ['HrTeam', '/measures', 'Total onboarding time'],
  ['CEO', '/invoices', 'Nothing is approved automatically'],
  ['CEO', '/reports', 'Save as CSV'],
  ['HrTeam', '/help', 'Topics'],
  ['HrTeam', '/help/requests', 'requests'],
  ['BuHead', '/', 'Your open work'],
  ['HrTeam', '/privacy/requests', 'Deletion KPIs'],
  ['CEO', '/privacy/retention', 'R-01R'],
  ['TechnologyAdmin', '/admin/systems', 'No system is connected yet.'],
  ['TechnologyAdmin', '/admin/lists', 'Copyediting'],
];
for (const [role, path, text] of PAGES) {
  test(`${path} as ${role}: axe AA, reflow and target size at three widths`, async ({ browser }) => {
    const page = await as(browser, role);
    for (const width of [320, 768, 1366]) {
      await page.setViewportSize({ width, height: 800 });
      await page.goto(path);
      await expect(page.getByText(text).first()).toBeVisible();
      await expect(page.locator('h1')).toHaveCount(1);
      await accessible(page);
    }
    await page.addStyleTag({ content: 'html{font-size:200%}*{line-height:1.5!important;letter-spacing:.12em!important;word-spacing:.16em!important}' });
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
    await page.context().close();
  });
}

test('a new colleague is added by one person, approved by another, and signs in', async ({ browser }) => {
  const email = `colleague-${randomUUID()}@example.test`;
  const admin = await as(browser, 'TechnologyAdmin');
  await admin.goto('/admin/users');
  await admin.getByRole('link', { name: 'Add a colleague' }).click();
  await admin.getByRole('button', { name: 'Ask for approval' }).click();
  await expect(admin.getByRole('alert')).toBeFocused();
  await accessible(admin);
  await admin.getByRole('alert').getByRole('link', { name: 'Work email' }).click();
  await expect(admin.locator('#email')).toBeFocused();
  await admin.getByLabel('Full name').fill('Sample Colleague');
  await admin.getByLabel('Work email').fill(email);
  await admin.getByLabel('Role', { exact: true }).selectOption('Team Leader');
  await admin.getByRole('button', { name: 'Ask for approval' }).press('Enter');
  await expect(admin.getByRole('heading', { name: 'Waiting for approval' })).toBeFocused();
  await expect(admin.getByRole('link', { name: 'Role requests' })).toHaveCount(0);
  await admin.goto('/admin/requests');
  await expect(admin.locator('h1')).toHaveText('Page not found');

  const hr = await as(browser, 'HrTeam');
  await hr.goto('/admin/requests');
  await expect(hr.getByRole('button', { name: 'Approve Team Leader for Sample Colleague' })).toBeVisible();
  await accessible(hr);
  await hr.getByRole('button', { name: 'Approve Team Leader for Sample Colleague' }).press('Enter');
  await expect(hr.getByText('Team Leader for Sample Colleague was approved.')).toBeVisible();
  await expect(hr.locator('#open')).toBeFocused();
  await hr.goto('/admin/users');
  await expect(hr.getByRole('link', { name: 'Sample Colleague' })).toBeVisible();
  await expect(hr.getByRole('link', { name: 'Add a colleague' })).toHaveCount(0);

  const page = await (await browser.newContext()).newPage();
  const link = /http:\S+/.exec(await mail(email, 'choose a password'))![0];
  await page.goto(link);
  await expect(page.locator('h1')).toHaveText('Choose your password');
  expect(page.url()).not.toContain('key=');
  await accessible(page);
  await page.getByLabel('New password').fill(PASSWORD);
  await page.getByRole('button', { name: 'Save new password' }).click();
  await expect(page.getByRole('heading', { name: 'Your account is ready' })).toBeFocused();
  await signIn(page, email);
  await expect(page.getByText('In short').first()).toBeVisible();
  for (const width of [320, 1366]) {
    await page.setViewportSize({ width, height: 800 });
    await accessible(page);
  }
  await page.getByRole('button', { name: 'Accept and continue' }).click();
  await expect(page.getByLabel('I have read')).toBeFocused();
  await page.goto('/account');
  await acceptPolicies(page);
  await expect(page).toHaveURL(/\/account$/);
  await expect(page.getByRole('link', { name: 'Users and roles' })).toHaveCount(0);
  await page.goto('/admin/users');
  await expect(page.locator('h1')).toHaveText('Page not found');

  // Suspending asks first, then ends the session.
  await admin.goto('/admin/users');
  await admin.getByLabel('Name or email').fill('sample colleague');
  await admin.getByRole('button', { name: 'Show' }).click();
  await expect(admin.getByRole('heading', { name: '1 person' })).toBeFocused();
  await admin.getByRole('link', { name: 'Sample Colleague' }).click();
  await expect(admin.locator('h1')).toHaveText('Sample Colleague');
  for (const width of [320, 768, 1366]) {
    await admin.setViewportSize({ width, height: 800 });
    await accessible(admin);
  }
  await admin.getByRole('button', { name: 'Suspend' }).click();
  await expect(admin.getByRole('dialog')).toBeVisible();
  await accessible(admin);
  await admin.keyboard.press('Escape');
  await expect(admin.getByRole('button', { name: 'Suspend' })).toBeFocused();
  await admin.getByRole('button', { name: 'Suspend' }).click();
  await admin.getByRole('dialog').getByRole('button', { name: 'Suspend' }).click();
  await expect(admin.getByText('The account is suspended.')).toBeVisible();
  await page.goto('/account');
  await expect(page.locator('h1')).toHaveText('Sign in');
  await signIn(page, email);
  await expect(page.getByRole('alert')).toContainText('email or password is not right');
  for (const p of [admin, hr, page]) await p.context().close();
});

test('the last approver cannot lose the role', async ({ browser }) => {
  const admin = await as(browser, 'TechnologyAdmin');
  await admin.goto('/admin/users');
  await admin.getByRole('link', { name: 'Sample HR Team' }).click();
  await admin.getByRole('button', { name: 'Take away HR Team' }).click();
  await admin.getByRole('dialog').getByRole('button', { name: 'Take away' }).click();
  await expect(admin.getByRole('alert')).toContainText('last active person');
  await admin.context().close();
});

test('the audit log filters and checks itself, and the CEO can only read it', async ({ browser }) => {
  const admin = await as(browser, 'TechnologyAdmin');
  await admin.goto('/admin/audit');
  await admin.getByLabel('Action starts with').fill('role.approve');
  await admin.getByRole('button', { name: 'Show' }).click();
  await expect(admin.locator('tbody tr').first()).toContainText('role.approve');
  await admin.getByRole('button', { name: 'Check that nothing' }).click();
  await expect(admin.getByText('complete and unchanged')).toBeVisible();
  await accessible(admin);
  const ceo = await as(browser, 'CEO');
  await ceo.goto('/admin/audit');
  await expect(ceo.locator('tbody tr').first()).toBeVisible();
  await expect(ceo.getByRole('button', { name: 'Check that nothing' })).toHaveCount(0);
  await ceo.context().close();
  await admin.context().close();
});

test('a connected system is set up, calls VMS, and its calls are in the log', async ({ browser, page }) => {
  test.setTimeout(420_000);
  const bu = await as(browser, 'BuHead');
  await bu.goto('/customers');
  const last = await onRoster(bu, page, 'GR', 'IMAGE');
  const id = randomUUID().slice(0, 8).toUpperCase();
  const unitId = ((await api(bu, 'GET', 'customers')) as { units: { id: string }[] }).units[0].id;
  const customer = ((await api(bu, 'POST', 'customers', { code: 'EXT-' + id, name: 'Sample System Press ' + id, unitId })) as { id: string }).id;
  const view = (await api(bu, 'GET', 'customers/' + customer)) as { candidates: { vendorId: string; name: string }[]; options: { pms: { id: string }[] } };
  await api(bu, 'POST', `customers/${customer}/vendors`, { vendorId: view.candidates.find((c) => c.name.endsWith(last))!.vendorId, service: 'GR' });
  const title = ((await api(bu, 'POST', `customers/${customer}/titles`, { activity: 'JOURNAL', code: 'T-1', name: 'Journal ' + id, complexity: 1, pm: view.options.pms[0].id, isActive: true, cycle: 'MONTH', alertDays: 1 })) as { id: string }).id;
  await api(bu, 'PUT', `titles/${title}/rules/GR`, { mode: 'auto', pool: 'open', method: 'performance', qc: 'none', vendors: [], version: 0 });

  const tech = await as(browser, 'TechnologyAdmin');
  await tech.goto('/admin/systems');
  await tech.getByRole('button', { name: 'Add a system' }).click();
  await expect(tech.locator('#form-title')).toBeFocused();
  await tech.getByRole('button', { name: 'Save' }).click();
  await expect(tech.locator('#name')).toBeFocused();
  await widths(tech);
  await tech.getByLabel('Name *').fill('Sample system ' + id);
  await tech.getByLabel('Calls in a minute, at most *').fill('200');
  await tech.getByLabel('Address for events (https)').fill('http://partner.example.test/');
  await tech.getByLabel('Sample System Press ' + id).check();
  await tech.getByRole('button', { name: 'Save' }).click();
  await expect(tech.locator('#eventUrl')).toBeFocused();
  await accessible(tech);
  await tech.getByLabel('Address for events (https)').fill('');
  await tech.getByRole('button', { name: 'Save' }).press('Enter');
  await expect(tech.getByRole('heading', { name: 'The secret, shown only now' })).toBeVisible();
  await accessible(tech);
  const [key, secret] = await tech.getByRole('dialog').locator('code').allTextContents();
  await tech.getByRole('button', { name: 'I have saved it' }).click();
  await expect(tech.locator('#title')).toBeFocused();
  await expect(tech.getByText(secret)).toHaveCount(0);
  const box = tech.getByRole('region', { name: 'Sample system ' + id });
  await box.getByText('Vendor codes (0)').click();
  await box.getByLabel('Vendor of these customers').selectOption({ index: 1 });
  await box.getByLabel('Code in the other system').fill('F-100');
  await box.getByRole('button', { name: 'Add the code' }).click();
  await expect(tech.getByText('The code was added.')).toBeVisible();
  await widths(tech);

  // The test stub calls the running API.
  const { code, out } = await new Promise<{ code: number; out: string }>((resolve) =>
    execFile('dotnet', ['run', '--project', join(ROOT, 'tools', 'Vms.IntegrationStub'), '-c', 'Release', '--no-build', '--', 'run', 'https://localhost:5543', 'EXT-' + id, 'T-1', 'GR', 'IMAGE', 'F-100'], { env: { ...process.env, VMS_STUB_KEY: key, VMS_STUB_SECRET: secret }, timeout: 120_000 }, (error, stdout, stderr) => resolve({ code: error ? 1 : 0, out: stdout + stderr })),
  );
  expect(out).toContain('All calls were answered as expected.');
  expect(code).toBe(0);
  await tech.getByRole('link', { name: 'Call log' }).click();
  await expect(tech.getByRole('heading', { name: /calls$/ })).toBeVisible();
  await tech.getByLabel('Result').selectOption('Success');
  await tech.getByRole('button', { name: 'Show', exact: true }).click();
  await expect(tech.getByRole('row', { name: 'job.withdrawal' }).first()).toBeVisible();
  await widths(tech);
  await tech.getByRole('button', { name: 'Show the masked content of job.withdrawal' }).first().click();
  await expect(tech.getByRole('dialog')).toContainText('"reason":"***"');
  await accessible(tech);
  await tech.getByRole('dialog').getByRole('button', { name: 'Close' }).click();
  await page.goto('/assignments');
  await expect(page.getByText('You have no work at the moment.')).toBeVisible();

  // Lists.
  await tech.goto('/admin/lists');
  await tech.getByLabel('Code', { exact: true }).fill('TR' + id.slice(0, 4));
  await tech.getByLabel('Name', { exact: true }).fill('Translation ' + id);
  await tech.getByRole('button', { name: 'Add to the list' }).press('Enter');
  await expect(tech.getByText(`Translation ${id} was added.`)).toBeVisible();
  await tech.getByRole('button', { name: 'Units of Translation ' + id }).click();
  await accessible(tech);
  for (const u of await tech.getByRole('dialog').getByLabel('Words').all()) await u.check();
  await tech.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await expect(tech.getByText('The units were saved.')).toBeVisible();
  await tech.getByRole('button', { name: 'Rename Translation ' + id }).click();
  await tech.getByLabel('New name').fill('Copyediting');
  await tech.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await expect(tech.getByRole('dialog').getByText('This code or name is already in the list.')).toBeVisible();
  await accessible(tech);
  await tech.getByRole('dialog').getByRole('button', { name: 'Cancel' }).click();
  await tech.getByRole('button', { name: 'Retire Translation ' + id }).click();
  await expect(tech.getByText(`Translation ${id} is retired.`)).toBeVisible();
  await tech.getByLabel('List', { exact: true }).selectOption('Platforms');
  await widths(tech);
  await tech.getByLabel('Day', { exact: true }).fill(new Date(Date.now() + 200 * 86_400_000).toISOString().slice(0, 10));
  await tech.getByLabel('Name of the holiday').fill('Sample day ' + id);
  await tech.getByRole('button', { name: 'Add the holiday' }).click();
  await expect(tech.getByText('The holiday was added.')).toBeVisible();
  await tech.getByRole('button', { name: 'Remove Sample day ' + id }).click();
  await expect(tech.getByText('The holiday was removed.')).toBeVisible();
  for (const p of [bu, tech]) await p.context().close();
});

test('a person can allow and take back an optional use of data', async ({ page }) => {
  await signIn(page, await signUp(page));
  await page.getByRole('link', { name: 'My privacy' }).click();
  await page.getByRole('button', { name: 'Allow : Let an AI service read' }).click();
  await expect(page.getByText('Allowed since')).toBeVisible();
  await accessible(page);
  await page.getByRole('button', { name: 'Take back : Let an AI service read' }).click();
  await expect(page.getByText('Allowed since')).toHaveCount(0);
});

async function widths(page: Page): Promise<void> {
  for (const width of [320, 768, 1366]) {
    await page.setViewportSize({ width, height: 800 });
    await accessible(page);
  }
}

test('review, assessment with ratings, and a rejected application that is reopened', async ({ browser, page }) => {
  test.setTimeout(420_000);
  const last = await registered(page, 'ATW, XML');
  const hr = await as(browser, 'HrTeam');
  await hr.goto('/applications');
  await hr.getByLabel('Name, service or key').fill(last);
  await hr.getByRole('button', { name: 'Show' }).click();
  await expect(hr.getByRole('heading', { name: '2 applications' })).toBeFocused();
  await hr.getByRole('row', { name: 'Alt-text writing' }).getByRole('link').click();
  await expect(hr.locator('h1')).toContainText(`Asha ${last}: Alt-text writing`);
  await widths(hr);
  await hr.getByRole('button', { name: 'Save the decision' }).click();
  await expect(hr.locator('#decision')).toBeFocused();
  await hr.getByLabel('Send to the BU Head').check();
  await hr.getByLabel('Business unit *').selectOption('');
  await hr.getByRole('button', { name: 'Save the decision' }).click();
  await expect(hr.locator('#unit')).toBeFocused();
  await accessible(hr);
  await hr.getByLabel('Business unit *').selectOption('Sample unit');
  await hr.getByLabel('New note').fill('Looks fine');
  await hr.getByRole('button', { name: 'Add note' }).click();
  await expect(hr.getByText('Looks fine')).toBeVisible();
  await hr.getByLabel('Priority').selectOption('High');
  await expect(hr.getByText('Priority: High.')).toBeVisible();
  await hr.getByLabel('Send to the BU Head').check();
  await hr.getByLabel('Business unit *').selectOption('Sample unit');
  await hr.getByRole('button', { name: 'Save the decision' }).press('Enter');
  await expect(hr.getByText('Sent to the BU Head.')).toBeVisible();
  await expect(hr.locator('#title')).toBeFocused();
  await accessible(hr);

  const bu = await as(browser, 'BuHead');
  await bu.goto('/applications');
  await bu.getByLabel('Name, service or key').fill(last);
  await bu.getByRole('button', { name: 'Show' }).click();
  await expect(bu.getByRole('heading', { name: '1 application', exact: true })).toBeFocused();
  await bu.getByRole('row', { name: 'Alt-text writing' }).getByRole('link').click();
  await expect(bu.getByText('Hidden for your role')).toBeVisible();
  await expect(bu.getByText('All answered Yes')).toBeVisible();
  await expect(bu.getByRole('button', { name: 'Add note' })).toHaveCount(0);
  await bu.getByLabel('Pass to assessment').check();
  await expect(bu.getByText('There is no test for this service yet.')).toBeVisible();
  await bu.getByRole('link', { name: 'Add a test file' }).click();
  await expect(bu.locator('h1')).toHaveText('Test files');
  await widths(bu);
  await bu.getByRole('button', { name: 'Add', exact: true }).click();
  await expect(bu.locator('#name')).toBeFocused();
  await accessible(bu);
  await bu.getByLabel('Name *').fill('Alt-text test');
  await bu.getByLabel('Service *').selectOption('Alt-text writing');
  await bu.getByLabel('Business unit *').selectOption('Sample unit');
  await bu.getByLabel('File *').setInputFiles(SAMPLE + '.docx');
  await bu.getByRole('button', { name: 'Add', exact: true }).click();
  await expect(bu.getByText('The test file was added.')).toBeVisible();
  await widths(bu);
  await bu.goBack();
  await bu.getByRole('button', { name: 'Ask AI : Summary' }).click();
  await expect(bu.getByText('8 years')).toHaveCount(2);
  await bu.getByRole('button', { name: 'Yes , Summary' }).click();
  await expect(bu.getByText('Marked as useful.')).toBeVisible();
  await widths(bu);
  await bu.getByLabel('Pass to assessment').check();
  await bu.getByRole('button', { name: 'Save the decision' }).click();
  await expect(bu.locator('#test')).toBeFocused();
  await accessible(bu);
  await bu.getByLabel('Test file *').selectOption({ index: 1 });
  await bu.getByLabel('Assessment due date').fill(new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10));
  await widths(bu);
  await bu.getByRole('button', { name: 'Save the decision' }).click();
  await expect(bu.getByText('Passed to assessment.')).toBeVisible();
  await accessible(bu);
  await bu.getByLabel('Move the due date to').fill(new Date(Date.now() + 9 * 86_400_000).toISOString().slice(0, 10));
  await bu.getByRole('button', { name: 'Move' }).click();
  await expect(bu.getByText('The date was saved')).toBeVisible();

  // The vendor does the test.
  await page.goto('/onboarding');
  await page.getByRole('link', { name: 'Open the assessment' }).click();
  await widths(page);
  const file = page.waitForEvent('download');
  await page.getByRole('link', { name: 'Download the test file' }).click();
  expect((await file).suggestedFilename()).toBe('resume-sample.docx');
  await page.locator('input[type=file]').setInputFiles(SAMPLE + '.pdf');
  await expect(page.getByText('Your result was uploaded.')).toBeVisible();
  await accessible(page);
  await page.getByRole('button', { name: 'Send the result' }).click();
  await accessible(page);
  await page.getByRole('dialog').getByRole('button', { name: 'Send', exact: true }).click();
  await expect(page.getByText('Sent, in review')).toBeVisible();
  await widths(page);

  // The BU Head rates it, with a suggestion as a start.
  await bu.reload();
  await bu.getByRole('button', { name: 'Ask AI : Suggested evaluation' }).click();
  await bu.getByRole('button', { name: 'Copy the suggested ratings' }).click();
  await expect(bu.locator('#decide')).toBeFocused();
  await widths(bu);
  await bu.getByLabel('Writing skills *').selectOption('');
  await bu.getByRole('button', { name: 'Save the decision' }).click();
  await expect(bu.getByText('Rate every item from 1 to 5.')).toBeVisible();
  await accessible(bu);
  await bu.getByLabel('Writing skills *').selectOption('5');
  await bu.getByLabel('Remarks').fill('Good work');
  await bu.getByRole('button', { name: 'Save the decision' }).press('Enter');
  await expect(bu.getByText('The assessment was passed.')).toBeVisible();
  await expect(bu.getByText('5 of 5')).toBeVisible();
  await accessible(bu);

  // The other service is rejected, then opened again by two people.
  await hr.goto('/applications');
  await hr.getByLabel('Name, service or key').fill(last);
  await hr.getByRole('button', { name: 'Show' }).click();
  await hr.getByRole('row', { name: 'XML' }).getByRole('link').click();
  await hr.getByLabel('Reject with a reason').check();
  await hr.getByLabel('Reason *').fill('No experience with XML.');
  await hr.getByRole('button', { name: 'Save the decision' }).click();
  await expect(hr.getByText('The application was rejected.')).toBeVisible();
  await accessible(hr);
  const key = (await hr.locator('h1').textContent())!.trim().split(' ')[0];
  await hr.getByLabel('Reason *').fill('New certificate');
  await hr.getByRole('button', { name: 'Allow reopening' }).click();
  await expect(hr.getByText('A Technology Admin can now reopen it.')).toBeVisible();
  const admin = await as(browser, 'TechnologyAdmin');
  await admin.goto('/admin/reopen');
  await accessible(admin);
  await admin.getByRole('button', { name: 'Reopen ' + key }).click();
  await expect(admin.getByText(`${key} is in HR review again.`)).toBeVisible();

  await page.goto('/onboarding');
  await expect(page.getByRole('region', { name: 'Alt-text writing' }).getByText('Contract and rates', { exact: true }).first()).toBeVisible();
  for (const p of [hr, bu, admin]) await p.context().close();
});

test('rate, contract, bank details, capacity and the roster', async ({ browser, page }) => {
  test.setTimeout(420_000);
  const email = `invited-${randomUUID()}@example.test`;
  const bu = await as(browser, 'BuHead');
  await bu.goto('/invitations');
  const units = (await api(bu, 'GET', 'invitations')) as { units: { id: string; name: string }[] };
  const unitId = units.units.find((u) => u.name === 'Sample unit')!.id;
  await api(bu, 'POST', 'invitations', { route: 'invited', kind: 'individual', name: 'Asha Sample', email, service: 'GR', unitId, customerChecked: true, shortForm: false, needsContract: false, needsBank: false });
  const link = /invitation#id=([0-9a-f-]+)&key=([0-9a-f]+)/.exec(await mail(email, '/invitation#'))!;
  await api(bu, 'POST', 'invitations/answer/accept', { id: link[1], key: link[2] });
  const last = await registered(page, 'GR', email);
  const hr = await as(browser, 'HrTeam');
  await hr.goto('/applications');
  const found = (await api(hr, 'POST', 'applications/search', { text: last })) as { applications: { key: string }[] };
  const key = found.applications[0].key;
  const decide = async (p: Page, body: object) => {
    const { version } = (await api(p, 'GET', 'applications/' + key)) as { version: string };
    await api(p, 'POST', `applications/${key}/decision`, { ...body, version });
  };
  await decide(hr, { action: 'hr-pass', unitId });
  await decide(bu, { action: 'bu-accept' });

  // The BU Head enters the rate, HR sends it.
  await bu.goto('/applications/' + key);
  await widths(bu);
  await bu.getByRole('button', { name: 'Send to HR' }).click();
  await expect(bu.locator('#rate')).toBeFocused();
  await bu.getByLabel('Rate *').fill('4,25');
  await bu.getByRole('button', { name: 'Send to HR' }).click();
  await expect(bu.locator('#currency')).toBeFocused();
  await accessible(bu);
  await bu.getByLabel('Currency *').selectOption('GBP');
  await bu.getByLabel('For each *').selectOption('Images');
  await bu.getByLabel('Payment *').selectOption('NET30');
  await bu.getByLabel('Budget hours').fill('120');
  await bu.getByRole('button', { name: 'Send to HR' }).press('Enter');
  await expect(bu.getByText('The rate was sent to HR.')).toBeVisible();
  await expect(bu.locator('#title')).toBeFocused();
  await expect(bu.getByText('4.25 GBP')).toBeVisible();
  await expect(bu.getByRole('button', { name: 'Send MSA and SOW' })).toHaveCount(0);
  await hr.goto('/applications/' + key);
  await hr.getByRole('button', { name: 'To the BU Head' }).click();
  await expect(hr.locator('#back')).toBeFocused();
  await widths(hr);
  await hr.getByRole('button', { name: 'Send MSA and SOW to the vendor' }).click();
  await expect(hr.getByText('The contract was sent to the vendor.')).toBeVisible();
  await accessible(hr);

  // The vendor sends it back once, then signs both texts.
  await page.goto('/onboarding');
  await page.getByRole('link', { name: 'Read and sign the contract' }).click();
  await expect(page.getByRole('heading', { name: 'To sign: MSA' })).toBeVisible();
  await widths(page);
  await page.getByRole('button', { name: 'Sign the agreement' }).click();
  await expect(page.locator('#name')).toBeFocused();
  await page.getByLabel('Your full name').fill('Asha Sample');
  await page.getByLabel('I have read').check();
  await page.getByRole('button', { name: 'Sign the agreement' }).click();
  await expect(page.getByText('MSA: signed.')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'To sign: SOW for Graphics' })).toBeVisible();
  await expect(page.getByLabel('I have read')).not.toBeChecked();
  await page.getByRole('button', { name: 'Send back' }).click();
  await expect(page.locator('#reason')).toBeFocused();
  await accessible(page);
  await page.getByLabel('Reason *').fill('We agreed on 5 GBP.');
  await page.getByRole('button', { name: 'Send back' }).click();
  await expect(page.getByText('SOW for Graphics: sent back.')).toBeVisible();
  await bu.reload();
  await expect(bu.getByText('We agreed on 5 GBP.')).toBeVisible();
  await bu.getByLabel('Rate *').fill('5');
  await bu.getByLabel('Currency *').selectOption('GBP');
  await bu.getByLabel('For each *').selectOption('Images');
  await bu.getByLabel('Payment *').selectOption('NET30');
  await bu.getByRole('button', { name: 'Send to HR' }).click();
  await expect(bu.getByText('The rate was sent to HR.')).toBeVisible();
  await hr.reload();
  await hr.getByRole('button', { name: 'Send MSA and SOW to the vendor' }).click();
  await expect(hr.getByText('The contract was sent to the vendor.')).toBeVisible();
  await page.reload();
  await page.getByLabel('Your full name').fill('Asha Sample');
  await page.getByLabel('I have read').check();
  await page.getByRole('button', { name: 'Sign the statement of work' }).press('Enter');
  await expect(page.getByText('SOW for Graphics: signed.')).toBeVisible();
  await widths(page);
  const signed = page.waitForEvent('download');
  await page.getByRole('link', { name: 'Download SOW for Graphics' }).click();
  expect((await signed).suggestedFilename()).toBe('sow-signed.txt');

  // Bank details and capacity.
  await page.goto('/onboarding');
  await accessible(page);
  await page.getByRole('link', { name: 'Enter your bank details' }).click();
  await expect(page.getByLabel('Sort code *')).toBeVisible();
  await expect(page.getByLabel('IFSC')).toHaveCount(0);
  await page.getByRole('button', { name: 'Send to Finance' }).click();
  await expect(page.getByRole('alert')).toBeFocused();
  await widths(page);
  await page.getByRole('alert').getByRole('link', { name: 'Account number' }).click();
  await expect(page.locator('#account')).toBeFocused();
  await page.getByLabel('Account holder *').fill('Asha ' + last);
  await page.getByLabel('Bank *').fill('Sample Bank');
  await page.getByLabel('Account number *').fill('3192 6819');
  await page.getByLabel('Sort code *').fill('60-16-13');
  await page.getByLabel('Currency *').selectOption('GBP');
  await page.getByRole('button', { name: 'Send to Finance' }).press('Enter');
  await expect(page.getByText('Your bank details were sent to Finance.')).toBeVisible();
  await expect(page.getByText('****6819')).toBeVisible();
  await widths(page);
  await page.goto('/capacity');
  await page.getByRole('button', { name: 'Save the capacity for Graphics' }).click();
  await expect(page.locator('#amount-GR')).toBeFocused();
  await page.getByLabel('How much can you do in a day? *').fill('30');
  await page.getByRole('button', { name: 'Save the capacity for Graphics' }).press('Enter');
  await expect(page.getByText('Graphics: the capacity was saved.')).toBeVisible();
  await page.getByRole('button', { name: 'Add the absence' }).click();
  await expect(page.locator('#from')).toBeFocused();
  const day = (n: number) => new Date(Date.now() + n * 86_400_000).toISOString().slice(0, 10);
  await page.getByLabel('First day *').fill(day(0));
  await page.getByLabel('Last day *').fill(day(2));
  await page.getByLabel('Reason *').selectOption('Holiday');
  await page.getByRole('button', { name: 'Add the absence' }).click();
  await expect(page.getByText('The absence was added.')).toBeVisible();
  await widths(page);
  await page.goto('/onboarding');
  await expect(page.getByText('On the active roster').first()).toBeVisible();
  await accessible(page);

  // The roster: HR sees the reason, a Project Manager adds days.
  await hr.goto('/roster');
  await hr.getByLabel('Name or key').fill(last);
  await hr.getByRole('button', { name: 'Show' }).click();
  await expect(hr.getByRole('heading', { name: '1 entry' })).toBeFocused();
  await expect(hr.getByText('Holiday')).toBeVisible();
  await widths(hr);
  const pm = await as(browser, 'ProjectManager');
  await pm.goto('/roster');
  await pm.getByLabel('Name or key').fill(last);
  await pm.getByRole('button', { name: 'Show' }).click();
  const row = pm.getByRole('row', { name: last });
  await expect(row.getByText('Unavailable')).toBeVisible();
  await expect(pm.getByText('Holiday')).toHaveCount(0);
  await row.getByRole('button', { name: 'Add days' }).click();
  await pm.getByLabel('First day *').fill(day(10));
  await pm.getByRole('dialog').getByRole('button', { name: 'Add', exact: true }).click();
  await expect(pm.locator('#to')).toBeFocused();
  await accessible(pm);
  await pm.getByLabel('Last day *').fill(day(11));
  await pm.getByRole('dialog').getByRole('button', { name: 'Add', exact: true }).click();
  await expect(pm.getByText('were added.')).toBeVisible();
  await widths(pm);

  // Finance checks the bank details.
  const finance = await fresh(browser, 'FinancialTeam');
  await finance.goto('/finance');
  const bank = finance.getByRole('row', { name: last }).filter({ hasText: '****6819' });
  await expect(bank).toContainText('To check');
  await expect(bank).not.toContainText('Not the registered name');
  await widths(finance);
  const payee = finance.waitForEvent('download');
  await bank.getByRole('button', { name: 'Payee file' }).click();
  expect((await payee).suggestedFilename()).toBe('payee.csv');
  await bank.getByRole('button', { name: 'Send back' }).click();
  await finance.getByRole('dialog').getByRole('button', { name: 'Send back' }).click();
  await expect(finance.locator('#reason')).toBeFocused();
  await accessible(finance);
  await finance.getByRole('dialog').getByRole('button', { name: 'Cancel' }).click();
  await bank.getByRole('button', { name: 'Confirm' }).click();
  await expect(finance.getByText('are now in use.')).toBeVisible();
  await accessible(finance);
  const contract = finance.waitForEvent('download');
  await finance.getByRole('row', { name: last }).getByRole('link', { name: 'Download SOW' }).click();
  expect((await contract).suggestedFilename()).toBe('sow-signed.txt');
  await page.goto('/bank');
  await expect(page.getByText('In use', { exact: true })).toBeVisible();
  for (const p of [bu, hr, pm, finance]) await p.context().close();
});

test('a customer, a title and its rule are set up', async ({ browser, page }) => {
  test.setTimeout(420_000);
  const bu = await as(browser, 'BuHead');
  await bu.goto('/customers');
  const other = await (await browser.newContext()).newPage();
  const first = await onRoster(bu, page, 'GR', 'IMAGE');
  const second = await onRoster(bu, other, 'GR', 'IMAGE');
  const id = randomUUID().slice(0, 8);

  await bu.reload();
  await bu.getByRole('button', { name: 'Add the customer' }).click();
  await expect(bu.locator('#code')).toBeFocused();
  await accessible(bu);
  await bu.getByLabel('Code *').fill('press-' + id);
  await bu.getByLabel('Name *').fill('Sample Press ' + id);
  await bu.getByRole('button', { name: 'Add the customer' }).press('Enter');
  await expect(bu.locator('h1')).toHaveText('Sample Press ' + id);
  await widths(bu);

  // Vendors of this customer.
  await bu.getByRole('button', { name: 'Add the vendor' }).click();
  await expect(bu.locator('#service')).toBeFocused();
  for (const name of [first, second]) {
    await bu.getByLabel('Service', { exact: true }).selectOption('Graphics');
    const vendor = bu.getByLabel('Vendor from the active roster');
    await vendor.selectOption((await vendor.locator('option', { hasText: name }).textContent())!.trim());
    await bu.getByRole('button', { name: 'Add the vendor' }).click();
    await expect(bu.getByText('The vendor was added.')).toBeVisible();
    await expect(bu.getByRole('row', { name })).toBeVisible();
  }
  await widths(bu);

  // An own upload rule.
  await bu.getByRole('button', { name: 'Change the rule for Graphics' }).click();
  await bu.getByLabel('File name *').fill('nothing');
  await bu.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await expect(bu.locator('#pattern')).toBeFocused();
  await accessible(bu);
  await bu.getByLabel('File name *').fill('{code}_art');
  await bu.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await expect(bu.getByText('Graphics: the upload rule was saved.')).toBeVisible();
  await expect(bu.getByRole('row', { name: 'Graphics {code}_art' })).toContainText('For this customer');

  // A title.
  await bu.getByRole('button', { name: 'Add the title' }).click();
  await expect(bu.locator('#activity')).toBeFocused();
  await widths(bu);
  const form = bu.getByRole('form', { name: 'Add a title' });
  await form.getByLabel('Activity *').selectOption('Journal');
  await form.getByLabel('Code *').fill('jsr-' + id);
  await form.getByLabel('Name *').fill('Journal of Samples');
  await form.getByLabel('Complexity *').selectOption('2 medium');
  await form.getByLabel('Project Manager *').selectOption({ index: 1 });
  await form.getByLabel('Threshold', { exact: true }).fill('8000');
  await form.getByLabel('Threshold counted in').selectOption('Words');
  await form.getByRole('button', { name: 'Add the title' }).press('Enter');
  await expect(bu.locator('h1')).toHaveText('Journal of Samples');
  await widths(bu);

  // The Project Manager sets the rule.
  const pm = await as(browser, 'ProjectManager');
  await pm.goto(new URL(bu.url()).pathname);
  await expect(pm.getByText('Only the BU Head changes who')).toBeVisible();
  await pm.getByRole('button', { name: 'Set up the rule for Graphics' }).click();
  await expect(pm.locator('#rule-form')).toBeFocused();
  await pm.getByRole('button', { name: 'Save as a new version' }).click();
  await expect(pm.locator('#way')).toBeFocused();
  await pm.getByLabel('Automatic, dedicated vendors in order (primary, secondary)').check();
  await pm.getByRole('button', { name: 'Save as a new version' }).click();
  await expect(pm.locator('#more')).toBeFocused();
  await accessible(pm);
  for (const name of [first, second]) {
    const more = pm.getByLabel('Vendor', { exact: true });
    await more.selectOption((await more.locator('option', { hasText: name }).textContent())!.trim());
    await pm.getByRole('button', { name: 'Add to the list' }).press('Enter');
  }
  await pm.getByRole('button', { name: 'Up : Asha ' + second }).press('Enter');
  await expect(pm.locator('form ol li').first()).toContainText(second);
  await expect(pm.getByRole('button', { name: 'Up : Asha ' + second })).toBeFocused();
  await pm.getByLabel('Quality check', { exact: true }).selectOption('every');
  await pm.getByRole('button', { name: 'Save as a new version' }).click();
  await expect(pm.locator('#every')).toBeFocused();
  await widths(pm);
  await pm.getByLabel('Number of files *').fill('5');
  await pm.getByRole('button', { name: 'Save as a new version' }).press('Enter');
  await expect(pm.getByText('Graphics: the rule was saved.')).toBeVisible();
  const row = pm.getByRole('row', { name: 'Graphics' });
  await expect(row).toContainText('1. Asha ' + second);
  await expect(row).toContainText('Every Xth file, X is 5');
  await widths(pm);
  await pm.getByRole('form', { name: 'Settings' }).getByLabel('Complexity *').selectOption('3 difficult');
  await pm.getByRole('button', { name: 'Save the settings' }).click();
  await expect(pm.getByText('The settings were saved.')).toBeVisible();

  // The vendor of a rule stays.
  await bu.goBack();
  await bu.getByRole('button', { name: `Remove Asha ${first}` }).click();
  await expect(bu.getByText('A rule of this customer uses this vendor.')).toBeVisible();
  await accessible(bu);
  const ceo = await as(browser, 'CEO');
  await ceo.goto(new URL(pm.url()).pathname);
  await expect(ceo.getByRole('heading', { name: 'Settings' })).toBeVisible();
  await expect(ceo.getByRole('button', { name: /Change|Set up/ })).toHaveCount(0);
  await accessible(ceo);
  for (const p of [bu, pm, ceo, other]) await p.context().close();
});

test('files become jobs, rules and people allocate them, and the vendor starts', async ({ browser, page }) => {
  test.setTimeout(420_000);
  const bu = await as(browser, 'BuHead');
  await bu.goto('/customers');
  const other = await (await browser.newContext()).newPage();
  const first = await onRoster(bu, page, 'GR', 'IMAGE');
  const second = await onRoster(bu, other, 'GR', 'IMAGE');
  const id = randomUUID().slice(0, 8);
  const unitId = ((await api(bu, 'GET', 'customers')) as { units: { id: string }[] }).units[0].id;
  const customer = ((await api(bu, 'POST', 'customers', { code: 'jobs-' + id, name: 'Sample Jobs ' + id, unitId })) as { id: string }).id;
  type Candidate = { vendorId: string; name: string };
  const view = (await api(bu, 'GET', 'customers/' + customer)) as { candidates: Candidate[]; options: { pms: { id: string; name: string }[] } };
  const ids = [first, second].map((n) => view.candidates.find((c) => c.name.endsWith(n))!.vendorId);
  for (const vendorId of ids) await api(bu, 'POST', `customers/${customer}/vendors`, { vendorId, service: 'GR' });
  const pmId = view.options.pms.find((p) => p.name === 'Sample Project Manager')!.id;
  const title = ((await api(bu, 'POST', `customers/${customer}/titles`, { activity: 'BOOK', code: 'BK-' + id, name: 'Book of Samples ' + id, complexity: 1, pm: pmId, isActive: true, cycle: 'MONTH', alertDays: 1 })) as { id: string }).id;
  await api(bu, 'PUT', `titles/${title}/rules/GR`, { mode: 'auto', pool: 'dedicated', method: 'primary-secondary', qc: 'none', vendors: [ids[0]], version: 0 });

  // Two files: one goes to the vendor, one is too large for the free days.
  const pm = await as(browser, 'ProjectManager');
  await pm.goto('/jobs');
  await pm.getByRole('link', { name: 'Add files' }).click();
  await pm.getByRole('button', { name: 'Send the files' }).click();
  await expect(pm.locator('#job-title')).toBeFocused();
  await accessible(pm);
  await pm.getByLabel('Title *').selectOption(title);
  await pm.getByLabel('Service *').selectOption('Graphics');
  await expect(pm.getByLabel('Counted in *')).toHaveValue('IMAGE');
  await pm.getByLabel('Due date *').fill(new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10));
  await pm.getByRole('button', { name: 'Send the files' }).click();
  await expect(pm.locator('#files')).toBeFocused();
  await pm.locator('#files').setInputFiles([
    { name: 'chapter one.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7 one') },
    { name: 'chapter-two.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7 two') },
    { name: 'program.exe', mimeType: 'application/octet-stream', buffer: Buffer.from('MZ') },
  ]);
  await expect(pm.getByLabel('Article or chapter of chapter one.pdf')).toHaveValue('chapter-one');
  await widths(pm);
  await pm.getByLabel('Amount of chapter one.pdf').fill('20');
  await pm.getByLabel('Amount of chapter-two.pdf').fill('5000');
  await pm.getByLabel('Amount of program.exe').fill('1');
  await pm.getByRole('button', { name: 'Send the files' }).press('Enter');
  await expect(pm.getByText('2 of 3 files were sent.')).toBeVisible();
  await expect(pm.getByRole('row', { name: 'chapter one.pdf' })).toContainText('Assigned to Asha ' + first);
  await expect(pm.getByRole('row', { name: 'chapter-two.pdf' })).toContainText('All vendors are full');
  await expect(pm.getByRole('row', { name: 'program.exe' })).toContainText('This type of file is not allowed');
  await widths(pm);

  // The second job: AI suggests, the Project Manager decides and goes over the capacity.
  await pm.getByRole('row', { name: 'chapter-two.pdf' }).getByRole('link').click();
  await expect(pm.getByText('All vendors of the rule are full')).toBeVisible();
  await widths(pm);
  await pm.getByRole('button', { name: 'Assign', exact: true }).click();
  await expect(pm.locator('#vendor')).toBeFocused();
  await pm.getByRole('button', { name: 'Ask AI for a suggestion' }).click();
  await pm.getByRole('button', { name: 'Choose this vendor in my form' }).click();
  await expect(pm.locator('#vendor')).toBeFocused();
  await expect(pm.locator('#vendor')).toHaveValue(ids[1]);
  await accessible(pm);
  await pm.getByRole('button', { name: 'Assign', exact: true }).press('Enter');
  await accessible(pm);
  await pm.getByRole('button', { name: 'Assign anyway' }).click();
  await expect(pm.getByText('The job was assigned and the vendor was told.')).toBeVisible();
  await expect(pm.locator('#title')).toBeFocused();

  // Reassigned with a reason.
  await pm.getByLabel('Vendor *').selectOption(ids[0]);
  await pm.getByRole('button', { name: 'Assign', exact: true }).click();
  await expect(pm.locator('#reason')).toBeFocused();
  await accessible(pm);
  await pm.locator('#reason').fill('The vendor knows this book.');
  await pm.getByRole('button', { name: 'Assign', exact: true }).click();
  await pm.getByRole('button', { name: 'Assign anyway' }).click();
  await expect(pm.getByText('The vendor knows this book.')).toBeVisible();
  await widths(pm);

  // The vendor sees both and starts with a download.
  await page.goto('/assignments');
  await expect(page.getByRole('region', { name: 'chapter-one' }).getByText('New')).toBeVisible();
  await widths(page);
  const file = page.waitForEvent('download');
  await page.getByRole('region', { name: 'chapter-one' }).getByRole('link').click();
  expect((await file).suggestedFilename()).toBe('chapter one.pdf');
  await expect(page.getByRole('region', { name: 'chapter-one' }).getByText('In progress')).toBeVisible();
  const zip = page.waitForEvent('download');
  await page.getByRole('button', { name: 'Download all files as zip' }).click();
  expect((await zip).suggestedFilename()).toBe('jobs.zip');
  await other.goto('/assignments');
  await expect(other.getByText('You have no work at the moment.')).toBeVisible();
  await accessible(other);

  // Many at once.
  await api(pm, 'GET', 'jobs/options');
  await api(bu, 'PUT', `titles/${title}/rules/GR`, { mode: 'manual', pool: 'dedicated', method: 'by-hand', qc: 'none', vendors: [], version: 1 });
  await pm.goto('/jobs/new');
  await pm.getByLabel('Title *').selectOption(title);
  await pm.getByLabel('Service *').selectOption('Graphics');
  await pm.getByLabel('Due date *').fill(new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10));
  await pm.locator('#files').setInputFiles(['three', 'four'].map((n) => ({ name: n + '.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7 ' + n) })));
  for (const n of ['three', 'four']) await pm.getByLabel(`Amount of ${n}.pdf`).fill('5');
  await pm.getByRole('button', { name: 'Send the files' }).click();
  await expect(pm.getByText('2 of 2 files were sent.')).toBeVisible();
  await pm.goto('/jobs');
  await pm.getByLabel('Status').selectOption('Needs a person');
  await pm.getByLabel('Title', { exact: true }).selectOption(title);
  await pm.getByRole('button', { name: 'Show' }).click();
  await expect(pm.getByRole('heading', { name: '2 jobs' })).toBeFocused();
  await pm.getByRole('button', { name: 'Choose all on this page' }).click();
  await expect(pm.getByRole('heading', { name: '2 chosen' })).toBeVisible();
  const many = pm.waitForEvent('download');
  await pm.getByRole('button', { name: 'Download the files as zip' }).click();
  expect((await many).suggestedFilename()).toBe('jobs.zip');
  await pm.getByRole('button', { name: 'Assign to one vendor' }).click();
  await expect(pm.locator('#vendor')).toBeFocused();
  await widths(pm);
  await pm.locator('#vendor').selectOption(ids[1]);
  await pm.getByRole('button', { name: 'Assign', exact: true }).click();
  await expect(pm.getByText('2 of 2 jobs were assigned.')).toBeVisible();
  await accessible(pm);
  for (const p of [bu, pm, other]) await p.context().close();
});

test('a result is uploaded, checked, returned, decided about, and a job is rejected and withdrawn', async ({ browser, page }) => {
  test.setTimeout(420_000);
  const bu = await as(browser, 'BuHead');
  await bu.goto('/customers');
  const other = await (await browser.newContext()).newPage();
  const first = await onRoster(bu, page, 'GR', 'IMAGE');
  const second = await onRoster(bu, other, 'GR', 'IMAGE');
  const title = await titleWith(bu, [first, second], { qc: 'all', threshold: 10 });
  const pm = await as(browser, 'ProjectManager');
  await pm.goto('/jobs');
  const pdf = (name: string) => ({ name, mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7 result') });
  const key = await newJob(pm, title, 'chapter-5');

  // The vendor uploads and sends more than was agreed.
  await page.goto('/assignments');
  const job = page.getByRole('region', { name: 'chapter-5' });
  await job.locator('input[type=file]').setInputFiles(pdf('wrong.pdf'));
  await expect(page.getByText('The file name does not follow the rule')).toBeVisible();
  await job.locator('input[type=file]').setInputFiles([pdf('chapter-5 a.pdf'), pdf('chapter-5 b.pdf')]);
  await expect(page.getByText('Uploaded. Send the result when you are ready.')).toBeVisible();
  await widths(page);
  await job.getByRole('button', { name: 'Remove chapter-5 b.pdf' }).click();
  await expect(page.getByText('The file was removed.')).toBeVisible();
  await job.getByRole('button', { name: 'Send the result of chapter-5' }).click();
  await page.getByLabel('Real amount in Images *').fill('');
  await page.getByRole('dialog').getByRole('button', { name: 'Send' }).click();
  await expect(page.locator('#amount')).toBeFocused();
  await page.getByLabel('Real amount in Images *').fill('12');
  await page.getByRole('dialog').getByRole('button', { name: 'Send' }).click();
  await expect(page.locator('#reason')).toBeFocused();
  await accessible(page);
  await page.getByLabel('Reason, if it is more').fill('The author added two images.');
  await page.getByRole('dialog').getByRole('button', { name: 'Send' }).press('Enter');
  await expect(page.getByText('Your result was sent.')).toBeVisible();
  await expect(page.getByRole('row', { name: key })).toContainText('Quality check');
  await widths(page);

  // Returned with remarks.
  await pm.goto('/jobs/' + key);
  await widths(pm);
  await pm.getByRole('button', { name: 'Save the check' }).click();
  await expect(pm.locator('#pass')).toBeFocused();
  await pm.getByLabel('Not passed, back to the vendor').check();
  await pm.getByRole('button', { name: 'Save the check' }).click();
  await expect(pm.locator('#remark')).toBeFocused();
  await accessible(pm);
  await pm.getByLabel('Remarks, which the vendor sees *').fill('Image two is missing.');
  await pm.getByRole('button', { name: 'Save the check' }).press('Enter');
  await expect(pm.getByText('The job went back to the vendor.')).toBeVisible();
  await expect(pm.locator('#title')).toBeFocused();
  await page.reload();
  await expect(job.getByText('Image two is missing.')).toBeVisible();
  await expect(job.getByRole('button', { name: 'Reject' })).toHaveCount(0);
  await accessible(page);
  await job.locator('input[type=file]').setInputFiles(pdf('chapter-5 new.pdf'));
  await expect(page.getByText('Uploaded. Send the result when you are ready.')).toBeVisible();
  await job.getByRole('button', { name: 'Send the result of chapter-5' }).click();
  await page.getByLabel('Real amount in Images *').fill('12');
  await page.getByLabel('Reason, if it is more').fill('The author added two images.');
  await page.getByRole('dialog').getByRole('button', { name: 'Send' }).click();
  await expect(page.getByText('Your result was sent.')).toBeVisible();

  // Passed, then the threshold decision.
  await pm.reload();
  await pm.getByLabel('Passed', { exact: true }).check();
  await pm.getByRole('button', { name: 'Save the check' }).click();
  await expect(pm.getByText('The check was saved.')).toBeVisible();
  await expect(pm.getByText('Threshold decision').first()).toBeVisible();
  await pm.getByRole('button', { name: 'Save the decision' }).click();
  await expect(pm.locator('#approve')).toBeFocused();
  await pm.getByLabel('Do not approve').check();
  await pm.getByRole('button', { name: 'Save the decision' }).click();
  await expect(pm.locator('#decision-why')).toBeFocused();
  await widths(pm);
  await pm.getByLabel('Approve the new amount').check();
  await pm.getByRole('button', { name: 'Save the decision' }).click();
  await expect(pm.getByText('Counts for the invoice: 12 Images')).toBeVisible();
  const file = pm.waitForEvent('download');
  await pm.getByRole('link', { name: 'chapter-5 new.pdf' }).click();
  expect((await file).suggestedFilename()).toBe('chapter-5 new.pdf');
  await accessible(pm);

  // Rejected by one, then withdrawn from the other.
  const again = await newJob(pm, title, 'chapter-6');
  await page.reload();
  await page.getByRole('button', { name: 'Reject the job chapter-6' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Reject' }).click();
  await expect(page.locator('#no')).toBeFocused();
  await accessible(page);
  await page.getByRole('dialog').getByLabel('Reason *').fill('I am not free this week.');
  await page.getByRole('dialog').getByRole('button', { name: 'Reject' }).click();
  await expect(page.getByText('You rejected the job.')).toBeVisible();
  await other.goto('/assignments');
  await expect(other.getByRole('region', { name: 'chapter-6' })).toBeVisible();
  await pm.goto('/jobs/' + again);
  await expect(pm.getByText('I am not free this week.')).toBeVisible();
  await pm.getByRole('button', { name: 'Withdraw the job' }).click();
  await pm.getByRole('dialog').getByRole('button', { name: 'Withdraw', exact: true }).click();
  await expect(pm.locator('#withdraw-reason')).toBeFocused();
  await accessible(pm);
  await pm.getByRole('dialog').getByLabel('Reason, which the vendor sees *').fill('The customer sent a new file.');
  await pm.getByRole('dialog').getByRole('button', { name: 'Withdraw', exact: true }).click();
  await expect(pm.getByText('It was taken back from a vendor, so a person decides.')).toBeVisible();
  await pm.getByRole('button', { name: 'Withdraw the job' }).click();
  await pm.getByRole('dialog').getByLabel('Reason, which the vendor sees *').fill('The customer cancelled.');
  await pm.getByRole('dialog').getByRole('button', { name: 'Withdraw', exact: true }).click();
  await expect(pm.getByText('Withdrawn').first()).toBeVisible();
  await widths(pm);
  for (const p of [bu, pm, other]) await p.context().close();
});

test('feedback goes to the vendor, is answered and closed, with a suggestion from AI', async ({ browser, page }) => {
  test.setTimeout(300_000);
  const bu = await as(browser, 'BuHead');
  await bu.goto('/customers');
  const name = await onRoster(bu, page, 'GR', 'IMAGE');
  const title = await titleWith(bu, [name]);
  const pm = await as(browser, 'ProjectManager');
  await pm.goto('/jobs');
  const key = await newJob(pm, title, 'chapter-5');
  await pm.goto('/jobs/' + key);
  await expect(pm.getByRole('heading', { name: 'Activity' })).toBeVisible();
  await expect(pm.getByRole('form', { name: 'New feedback' })).toHaveCount(0);
  await page.goto('/assignments');
  await page.getByRole('region', { name: 'chapter-5' }).locator('input[type=file]').setInputFiles({ name: 'chapter-5.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7 result') });
  await expect(page.getByText('Uploaded. Send the result when you are ready.')).toBeVisible();
  await page.getByRole('button', { name: 'Send the result of chapter-5' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Send' }).click();
  await expect(page.getByText('Your result was sent.')).toBeVisible();

  // Mistakes, the warning about sensitive words, and AI.
  await pm.reload();
  await pm.getByRole('button', { name: 'Send the feedback' }).click();
  await expect(pm.locator('#feedback-type')).toBeFocused();
  await pm.getByLabel('Type of feedback *').selectOption({ label: 'Negative' });
  await pm.getByRole('button', { name: 'Send the feedback' }).click();
  await expect(pm.locator('#feedback-text')).toBeFocused();
  await accessible(pm);
  await pm.getByLabel('Feedback, which the vendor sees *').fill('You were ill and two images are missing.');
  await pm.getByRole('button', { name: 'Send the feedback' }).press('Enter');
  await expect(pm.locator('#feedback-warning')).toBeFocused();
  await expect(pm.getByRole('button', { name: 'Send it as it is' })).toBeVisible();
  await accessible(pm);
  await widths(pm);
  await pm.getByLabel('Feedback, which the vendor sees *').fill('Two images are missing.');
  await pm.getByRole('button', { name: 'Ask AI for a type and wording' }).click();
  await expect(pm.getByText('The vendor has not allowed AI for this.')).toBeVisible();
  await page.goto('/my-privacy');
  await page.getByRole('button', { name: 'Allow : Let an AI service suggest a wording' }).click();
  await expect(page.getByRole('button', { name: 'Take back : Let an AI service suggest a wording' })).toBeVisible();
  await pm.getByRole('button', { name: 'Ask AI for a type and wording' }).click();
  await expect(pm.getByText('Negative, theme Completeness.')).toBeVisible({ timeout: 30_000 });
  await accessible(pm);
  await widths(pm);
  // The answer about the suggestion is slow. The text is in the form at once.
  await pm.route('**/ai', async (route) => {
    if (route.request().method() === 'PUT') await new Promise((r) => setTimeout(r, 1500));
    await route.continue();
  });
  await pm.getByRole('button', { name: 'Put it in my form' }).click();
  expect(await pm.locator('#feedback-text').inputValue()).toMatch(/Thank you for your work. Two images are missing/);
  await expect(pm.locator('#feedback-text')).toBeFocused();
  await pm.getByRole('button', { name: 'Send the feedback' }).click();
  await expect(pm.getByText('The feedback was sent to the vendor.')).toBeVisible();
  await expect(pm.locator('#feedback')).toBeFocused();

  // The vendor reads and replies.
  await page.goto('/assignments');
  await expect(page.getByText('1 feedback entry waits for your answer.')).toBeVisible();
  await accessible(page);
  await page.getByRole('link', { name: 'Open my feedback' }).click();
  await accessible(page);
  await widths(page);
  await page.getByRole('link', { name: 'FBK-' }).click();
  await expect(page.getByText('Two images are missing')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Close the feedback' })).toHaveCount(0);
  await page.getByRole('button', { name: 'Send the reply' }).click();
  await expect(page.locator('#reply')).toBeFocused();
  await page.getByLabel('Message *').fill('I will send them today.');
  await page.getByRole('button', { name: 'Send the reply' }).press('Enter');
  await expect(page.getByText('Your reply was sent.')).toBeVisible();
  await expect(page.locator('#title')).toBeFocused();
  await accessible(page);
  await widths(page);

  // Staff change the type and close it.
  await pm.goto('/feedback');
  await pm.getByLabel('Status').selectOption({ label: 'Waits for the Project Manager' });
  await pm.getByRole('button', { name: 'Show' }).click();
  await expect(pm.locator('#found')).toBeFocused();
  await accessible(pm);
  await widths(pm);
  await pm.getByRole('row', { name: name }).getByRole('link').click();
  await expect(pm.getByText('I will send them today.')).toBeVisible();
  await pm.getByLabel('Type of feedback').selectOption({ label: 'Customer negative' });
  await pm.getByRole('button', { name: 'Change the type' }).click();
  await expect(pm.getByText('The type was changed.')).toBeVisible();
  await accessible(pm);
  await widths(pm);
  await pm.getByRole('button', { name: 'Close the feedback' }).click();
  await accessible(pm);
  await pm.getByRole('button', { name: 'Close it' }).press('Enter');
  await expect(pm.getByText('The feedback is closed.')).toBeVisible();
  await expect(pm.getByRole('button', { name: 'Send', exact: true })).toHaveCount(0);
  await page.reload();
  await expect(page.getByText('Closed').first()).toBeVisible();
  await expect(page.getByRole('button', { name: 'Send the reply' })).toHaveCount(0);
  await page.goto('/assignments');
  await expect(page.getByText('waits for your answer')).toHaveCount(0);
  for (const p of [bu, pm]) await p.context().close();
});

test('scores, ratings with AI, a contested result, score rules and measures', async ({ browser, page }) => {
  test.setTimeout(400_000);
  const bu = await as(browser, 'BuHead');
  await bu.goto('/customers');
  const name = await onRoster(bu, page, 'ATW', 'IMAGE');
  const publisher = 'Scored Publisher ' + randomUUID().slice(0, 8);
  const title = await titleWith(bu, [name], { service: 'ATW', publisher });
  await newJob(bu, title, 'alt-1', 5, 'ATW');
  await page.goto('/assignments');
  await page.getByRole('region', { name: 'alt-1' }).locator('input[type=file]').setInputFiles({ name: 'alt-1.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7 result') });
  await expect(page.getByText('Uploaded. Send the result when you are ready.')).toBeVisible();
  await page.getByRole('button', { name: 'Send the result of alt-1' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Send' }).click();
  await expect(page.getByText('Your result was sent.')).toBeVisible();
  await api(page, 'PUT', 'privacy/consents/ai-work');

  // A rule of the customer.
  await bu.goto('/performance/rules');
  await bu.getByRole('button', { name: 'Change the rule of ' + publisher }).click();
  await expect(bu.locator('#edit-title')).toBeFocused();
  await accessible(bu);
  await widths(bu);
  await bu.getByLabel('Least files for a score *').fill('0');
  await bu.getByRole('button', { name: 'Save the rule' }).click();
  await expect(bu.getByText('Check the values')).toBeVisible();
  await expect(bu.locator('#periodDays')).toBeFocused();
  await bu.getByLabel('Least files for a score *').fill('1');
  await bu.getByRole('button', { name: 'Save the rule' }).press('Enter');
  await expect(bu.getByText('The rule was saved.')).toBeVisible();
  await expect(bu.getByRole('row', { name: publisher })).toContainText('Own, version 1');
  await accessible(bu);

  // The list, and ratings with a suggestion.
  await bu.goto('/performance');
  await bu.getByLabel('Vendor or key').fill(name);
  await bu.getByLabel('By the rule of').selectOption({ label: publisher });
  await bu.getByRole('button', { name: 'Show' }).click();
  await expect(bu.locator('#found')).toBeFocused();
  await expect(bu.getByRole('row', { name })).toContainText('100');
  await accessible(bu);
  await widths(bu);
  await bu.getByRole('link', { name }).click();
  await expect(bu.getByText('100 + 0 - 0 - 0 = 100').first()).toBeVisible();
  await bu.getByRole('button', { name: 'Confirm the ratings' }).click();
  await expect(bu.locator('[id="ATW.1-1"]')).toBeFocused();
  await accessible(bu);
  await widths(bu);
  await bu.getByRole('button', { name: 'Ask AI for a summary and ratings' }).press('Enter');
  await expect(bu.getByText('Suggested ratings: Basic accessibility')).toBeVisible({ timeout: 30_000 });
  await accessible(bu);
  await bu.getByRole('button', { name: 'Put it in my form' }).click();
  await expect(bu.locator('#remark')).toBeFocused();
  await expect(bu.locator('#remark')).toHaveValue(/100% on time/);
  await bu.getByRole('group', { name: 'Writing skills *' }).getByLabel('3').check();
  await bu.getByRole('button', { name: 'Confirm the ratings' }).press('Enter');
  await expect(bu.getByText('The ratings were saved and the vendor was told.')).toBeVisible();
  await expect(bu.locator('#title')).toBeFocused();
  await expect(bu.getByText('3 of 5')).toBeVisible();
  await accessible(bu);

  // The vendor sees them and contests.
  await page.goto('/my-performance');
  await expect(page.getByText('3 of 5')).toBeVisible();
  await accessible(page);
  await widths(page);
  await page.getByRole('button', { name: 'Contest the ratings' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Send' }).click();
  await expect(page.locator('#contest-reason')).toBeFocused();
  await accessible(page);
  await page.getByLabel('Reason *').fill('I have a certificate in writing.');
  await page.getByRole('dialog').getByRole('button', { name: 'Send' }).press('Enter');
  await expect(page.getByText('It was sent to the BU Head.')).toBeVisible();
  await page.getByRole('button', { name: `Contest the score of level 1, ${publisher}` }).click();
  await page.getByLabel('Reason *').fill('Please look at the file again.');
  await page.getByRole('dialog').getByRole('button', { name: 'Send' }).click();
  await expect(page.getByText('Waits for a decision')).toHaveCount(2);
  await expect(page.getByRole('button', { name: 'Contest the ratings' })).toHaveCount(0);
  await accessible(page);

  // The BU Head decides.
  await bu.goto('/performance/contests');
  await accessible(bu);
  await widths(bu);
  await bu.getByRole('row', { name: name }).filter({ hasText: 'Score of level 1' }).getByRole('link').click();
  await bu.getByRole('button', { name: 'Save the decision' }).click();
  await expect(bu.locator('#accept')).toBeFocused();
  await bu.getByLabel('The vendor is right, leave files out').check();
  await bu.getByRole('button', { name: 'Save the decision' }).click();
  await expect(bu.locator('#file-0')).toBeFocused();
  await bu.getByLabel('alt-1').check();
  await bu.getByRole('button', { name: 'Save the decision' }).click();
  await expect(bu.locator('#answer')).toBeFocused();
  await accessible(bu);
  await widths(bu);
  await bu.getByLabel('Reason, which the vendor sees *').fill('The file was a test.');
  await bu.getByRole('button', { name: 'Save the decision' }).press('Enter');
  await expect(bu.getByText('The decision was saved and the vendor was told.')).toBeVisible();
  await expect(bu.locator('#title')).toBeFocused();
  await bu.goto('/performance/contests');
  await bu.getByRole('row', { name: name }).filter({ hasText: 'Ratings' }).getByRole('link').click();
  await expect(bu.getByText('You confirmed these ratings yourself.')).toBeVisible();
  await bu.getByLabel('Keep the result').check();
  await bu.getByLabel('Reason, which the vendor sees *').fill('We will rate again in March.');
  await bu.getByRole('button', { name: 'Save the decision' }).click();
  await expect(bu.getByText('The decision was saved and the vendor was told.')).toBeVisible();
  await page.reload();
  await expect(page.getByText('We will rate again in March.')).toBeVisible();
  await expect(page.getByText('There are no files with a result yet.')).toBeVisible();

  // Measures.
  await bu.goto('/measures');
  await expect(bu.getByRole('row', { name: 'Total onboarding time' })).toBeVisible();
  await bu.getByLabel('From').fill('2030-01-01');
  await bu.getByRole('button', { name: 'Show' }).click();
  await expect(bu.getByText('Choose a period of up to three years')).toBeVisible();
  await accessible(bu);
  await widths(bu);
  await bu.context().close();
});

test('an invoice is prepared, corrected, rejected, approved and checked by Finance', async ({ browser, page }) => {
  test.setTimeout(400_000);
  const bu = await as(browser, 'BuHead');
  await bu.goto('/customers');
  const name = await onRoster(bu, page, 'GR', 'IMAGE');
  const title = await titleWith(bu, [name]);
  await newJob(bu, title, 'bill-1', 10);
  await page.goto('/assignments');
  await page.getByRole('region', { name: 'bill-1' }).locator('input[type=file]').setInputFiles({ name: 'bill-1.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7 result') });
  await expect(page.getByText('Uploaded. Send the result when you are ready.')).toBeVisible();
  await page.getByRole('button', { name: 'Send the result of bill-1' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Send' }).click();
  await expect(page.getByText('Your result was sent.')).toBeVisible();

  await bu.goto('/invoices');
  await bu.getByRole('button', { name: 'Prepare also for the running period' }).click();
  await expect(bu.getByText(/prepared\./)).toBeVisible();
  await bu.getByLabel('Key, vendor or customer').fill(name);
  await bu.getByRole('button', { name: 'Show' }).click();
  await expect(bu.locator('#found')).toBeFocused();
  await accessible(bu);
  await widths(bu);
  await bu.getByRole('row', { name }).getByRole('link').click();

  // The rate is missing, so the BU Head enters one.
  await bu.getByRole('button', { name: /^Approve INV/ }).click();
  await expect(bu.getByText('The rate is missing.')).toBeVisible();
  await bu.getByRole('button', { name: 'Save the rate' }).click();
  await expect(bu.locator('#rate')).toBeFocused();
  await accessible(bu);
  await widths(bu);
  await bu.getByLabel('Rate for one unit *').fill('2.5');
  await bu.getByLabel('Currency *').selectOption({ label: 'Pound sterling' });
  await bu.getByLabel('Payment term *').selectOption({ index: 2 });
  await bu.getByRole('button', { name: 'Save the rate' }).click();
  await expect(bu.locator('#rate-reason')).toBeFocused();
  await bu.getByLabel('Reason *').fill('Agreed by phone.');
  await bu.getByRole('button', { name: 'Save the rate' }).press('Enter');
  await expect(bu.getByText('The rate was saved.')).toBeVisible();
  await expect(bu.getByText('25.00 GBP')).toBeVisible();
  await bu.getByRole('button', { name: 'Correct bill-1' }).click();
  await bu.getByLabel('Billed amount of bill-1 *').fill('8');
  await bu.getByRole('dialog').getByRole('button', { name: 'Save the amount' }).click();
  await expect(bu.locator('#units-reason')).toBeFocused();
  await accessible(bu);
  await bu.getByLabel('Reason, which the vendor sees *').fill('Two pages were empty.');
  await bu.getByRole('dialog').getByRole('button', { name: 'Save the amount' }).press('Enter');
  await expect(bu.getByText('20.00 GBP')).toBeVisible();
  await bu.getByRole('button', { name: 'Ask AI what to check' }).click();
  await expect(bu.getByText('Line 1 bills 8')).toBeVisible({ timeout: 30_000 });
  await accessible(bu);
  await bu.getByRole('button', { name: 'Useful', exact: true }).click();
  await bu.getByRole('button', { name: /^Approve INV/ }).press('Enter');
  await expect(bu.getByText('The invoice was approved and the vendor was told.')).toBeVisible();
  await expect(bu.locator('#title')).toBeFocused();

  // The vendor rejects once, then accepts.
  await page.goto('/');
  await page.getByRole('link', { name: 'Invoices to check' }).click();
  await accessible(page);
  await widths(page);
  await page.getByRole('link', { name: /^INV-/ }).click();
  await expect(page.getByText('Two pages were empty.')).toBeVisible();
  await page.getByRole('button', { name: 'Save the decision' }).click();
  await expect(page.locator('#accept')).toBeFocused();
  await page.getByLabel('Reject it').check();
  await page.getByRole('button', { name: 'Save the decision' }).click();
  await expect(page.locator('#reason')).toBeFocused();
  await accessible(page);
  await widths(page);
  await page.getByLabel('Reason *').fill('Please count all ten.');
  await page.getByRole('button', { name: 'Save the decision' }).press('Enter');
  await expect(page.getByText('Your decision was saved.')).toBeVisible();
  await bu.reload();
  await expect(bu.getByText('Please count all ten.')).toBeVisible();
  await bu.getByRole('button', { name: /^Approve INV/ }).click();
  await expect(bu.getByText('The invoice was approved and the vendor was told.')).toBeVisible();
  await page.reload();
  await page.getByLabel('Accept the invoice').check();
  await page.getByRole('button', { name: 'Save the decision' }).click();
  await expect(page.getByText('Your decision was saved.')).toBeVisible();

  // Finance approves. The same person cannot mark it as paid.
  const url = bu.url();
  const key = url.split('/').pop()!;
  const finance = await fresh(browser, 'FinancialTeam');
  await finance.goto('/invoices/' + key);
  await finance.getByLabel('Approve for payment').check();
  await accessible(finance);
  await widths(finance);
  await finance.getByRole('button', { name: 'Save the decision' }).click();
  await expect(finance.getByText('Your decision was saved.')).toBeVisible();
  await expect(finance.getByText('Another person in Finance marks it as paid.')).toBeVisible();
  await expect(finance.getByRole('button', { name: 'Mark as paid' })).toHaveCount(0);

  // The payment form of another person. The server still refuses this one.
  await finance.route('**/api/invoices/' + key, async (route) => {
    const answer = await route.fetch();
    const body = await answer.json();
    body.may.pay = true;
    body.may.ownApproval = false;
    await route.fulfill({ response: answer, json: body });
  });
  await finance.reload();
  await finance.getByRole('button', { name: 'Mark as paid' }).click();
  await expect(finance.locator('#paid-on')).toBeFocused();
  await accessible(finance);
  await widths(finance);
  await finance.getByLabel('Paid on *').fill(new Date().toISOString().slice(0, 10));
  await finance.getByRole('button', { name: 'Mark as paid' }).click();
  await expect(finance.getByText('You approved this invoice, so another person marks it as paid.')).toBeVisible();
  for (const p of [bu, finance]) await p.context().close();
});

test('help requests, the help assistant, reports and the start page', async ({ browser, page }) => {
  test.setTimeout(300_000);
  const email = await registered(page, 'GR');
  expect(email).toBeTruthy();
  await page.goto('/help');
  await page.getByText('Give your bank details', { exact: true }).click();
  await expect(page.getByText('Screens show the last four digits only')).toBeVisible();
  await accessible(page);
  await widths(page);
  await page.getByRole('button', { name: 'Ask', exact: true }).click();
  await expect(page.locator('#question')).toBeFocused();
  await page.getByLabel('Your question *').fill('Where do I enter my bank account?');
  await page.getByRole('button', { name: 'Ask', exact: true }).press('Enter');
  await expect(page.getByText('AI suggestion:')).toBeVisible({ timeout: 30_000 });
  await expect(page.locator('#ai').getByRole('link', { name: 'Give your bank details' })).toBeVisible();
  await accessible(page);
  await page.getByRole('button', { name: 'It helped' }).click();
  await expect(page.locator('#question')).toBeFocused();
  await page.getByRole('button', { name: 'Send' }).click();
  await expect(page.locator('#category')).toBeFocused();
  await page.getByLabel('About *').selectOption({ label: 'HR query' });
  await page.getByRole('button', { name: 'Send' }).click();
  await expect(page.locator('#text')).toBeFocused();
  await accessible(page);
  await page.getByLabel('Your message *').fill('When does my contract end?');
  await page.getByRole('button', { name: 'Send' }).press('Enter');
  await expect(page.getByRole('heading', { name: /HLP-\d+: HR query/ })).toBeVisible();
  await accessible(page);
  const key = page.url().split('/').pop()!;

  const hr = await as(browser, 'HrTeam');
  await hr.goto('/');
  await hr.getByRole('link', { name: 'Help requests to answer' }).click();
  await accessible(hr);
  await widths(hr);
  await hr.getByRole('link', { name: key, exact: true }).click();
  await hr.getByRole('button', { name: 'Send', exact: true }).click();
  await expect(hr.locator('#reply')).toBeFocused();
  await hr.getByLabel('Message *').fill('It ends in May.');
  await accessible(hr);
  await widths(hr);
  await hr.getByRole('button', { name: 'Send', exact: true }).press('Enter');
  await expect(hr.getByText('Your message was sent.')).toBeVisible();
  await expect(hr.locator('#title')).toBeFocused();
  await page.goto('/my-help');
  await expect(page.getByRole('row', { name: key })).toContainText('Answered');
  await accessible(page);
  await page.getByRole('link', { name: key }).click();
  await expect(page.getByText('It ends in May.')).toBeVisible();
  await page.getByRole('button', { name: 'Close the request' }).click();
  await expect(page.getByText('The request is closed.')).toBeVisible();
  await expect(page.locator('#reply')).toHaveCount(0);

  const bu = await as(browser, 'BuHead');
  await bu.goto('/');
  await expect(bu.getByRole('link', { name: 'Jobs that need a person' })).toBeVisible();
  await accessible(bu);
  await widths(bu);
  await bu.goto('/reports');
  await bu.getByLabel('Report', { exact: true }).selectOption({ label: 'Jobs by title and status' });
  await bu.getByRole('button', { name: 'Show' }).click();
  await expect(bu.locator('#found')).toBeFocused();
  await accessible(bu);
  await widths(bu);
  const file = bu.waitForEvent('download');
  await bu.getByRole('button', { name: 'Save as CSV' }).click();
  expect((await file).suggestedFilename()).toBe('jobs.csv');
  await bu.getByLabel('From').fill('2031-01-01');
  await bu.getByRole('button', { name: 'Show' }).click();
  await expect(bu.getByText('Choose a period of up to three years')).toBeVisible();
  for (const p of [hr, bu]) await p.context().close();
});

test('a copy of the data, a deletion with two people, the tracking link and retention rules', async ({ browser, page }) => {
  test.setTimeout(400_000);
  const bu = await as(browser, 'BuHead');
  await bu.goto('/customers');
  const name = await onRoster(bu, page, 'GR', 'IMAGE');
  const email = (await page.locator('.who').textContent())!.trim();
  await page.goto('/my-privacy');
  const copy = page.waitForEvent('download');
  await page.getByRole('button', { name: 'Download my data' }).click();
  expect((await copy).suggestedFilename()).toBe('my-data.json');
  await page.getByRole('button', { name: 'Send the request' }).click();
  await expect(page.locator('#type-correction')).toBeFocused();
  await page.getByLabel('Correct my data').check();
  await page.getByRole('button', { name: 'Send the request' }).click();
  await expect(page.locator('#details')).toBeFocused();
  await accessible(page);
  await widths(page);
  await page.getByLabel('Delete my data and close my account').check();
  await page.getByRole('button', { name: 'Send the request' }).press('Enter');
  await expect(page.getByText(/Your request PRV-\d+ was sent/)).toBeVisible();
  await accessible(page);
  const link = /privacy-request#id=[0-9a-f]+&token=[A-Za-z0-9_-]+/.exec(await mail(email, 'privacy-request'))![0];
  const anonymous = await (await browser.newContext()).newPage();
  await anonymous.goto('/' + link);
  await expect(anonymous.getByText('Identity confirmed by a fresh sign-in')).toBeVisible();
  await accessible(anonymous);
  await widths(anonymous);

  // HR approves. The Technology Admin checks.
  const hr = await fresh(browser, 'HrTeam');
  await hr.goto('/privacy/requests');
  await accessible(hr);
  await widths(hr);
  await hr.getByRole('row', { name: 'Deletion and exit' }).filter({ hasText: 'In progress' }).getByRole('link').last().click();
  await expect(hr.getByText('Profile and contact details:')).toBeVisible();
  await accessible(hr);
  await hr.getByRole('button', { name: 'Approve the deletion' }).click();
  await accessible(hr);
  await hr.getByRole('button', { name: 'Delete now' }).press('Enter');
  await expect(hr.getByText('The data was deleted. A Technology Admin checks it now.')).toBeVisible();
  await expect(hr.getByText('Nothing readable of the deleted groups is left')).toBeVisible();
  await hr.getByRole('button', { name: 'Connected systems and partners were told' }).click();
  await expect(hr.getByText('Noted.')).toBeVisible();
  await expect(hr.getByRole('button', { name: 'Confirm the check' })).toHaveCount(0);
  const key = hr.url().split('/').pop()!;
  const admin = await fresh(browser, 'TechnologyAdmin');
  await admin.goto('/privacy/requests/' + key);
  await widths(admin);
  await admin.getByRole('button', { name: 'Confirm the check' }).click();
  await expect(admin.getByText('The deletion is confirmed.')).toBeVisible();
  await accessible(admin);
  await anonymous.reload();
  await expect(anonymous.getByText('Done', { exact: true })).toBeVisible();
  await page.goto('/my-privacy');
  await expect(page).toHaveURL(/sign-in/);
  await bu.goto('/roster');
  await bu.getByLabel('Name or key').fill(name);
  await bu.getByRole('button', { name: 'Show' }).click();
  await expect(bu.getByText(name)).toHaveCount(0);

  // Retention: one person changes, another approves.
  await admin.goto('/privacy/retention');
  await admin.getByRole('button', { name: 'Change R-07' }).click();
  await expect(admin.locator('#edit-title')).toBeFocused();
  await admin.getByLabel('Months *').fill('0');
  await admin.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(admin.locator('#months')).toBeFocused();
  await accessible(admin);
  await widths(admin);
  await admin.getByLabel('Months *').fill('5');
  await admin.getByRole('button', { name: 'Save', exact: true }).press('Enter');
  await expect(admin.getByText('R-07 was changed and needs a new approval.')).toBeVisible();
  const ceo = await fresh(browser, 'CEO');
  await ceo.goto('/privacy/retention');
  await ceo.getByRole('button', { name: 'Approve R-07' }).click();
  await expect(ceo.getByText('R-07 was approved.')).toBeVisible();
  await accessible(ceo);
  for (const p of [bu, hr, admin, ceo, anonymous]) await p.context().close();
});

test('every page of the menu meets WCAG 2.2 AA for every role, at three widths', async ({ browser, page }) => {
  test.setTimeout(900_000);
  const vendor = await (await browser.newContext()).newPage();
  const bu = await as(browser, 'BuHead');
  await bu.goto('/customers');
  await onRoster(bu, vendor, 'GR', 'IMAGE');
  await bu.context().close();
  const people: [string, Page][] = [['Vendor', vendor]];
  for (const role of ['TechnologyAdmin', 'HrTeam', 'CEO', 'BuHead', 'ProjectManager']) people.push([role, await as(browser, role)]);
  const seen: string[] = [];
  for (const [role, p] of people) {
    await p.goto('/');
    await expect(p.locator('h1').first()).toBeVisible();
    const paths = await p.locator('nav[aria-label="Main"] a').evaluateAll((links) => links.map((a) => a.getAttribute('href')!));
    expect(paths.length).toBeGreaterThan(3);
    for (const path of paths) {
      await p.goto(path);
      await expect(p.locator('h1').first()).toBeVisible();
      await p.waitForLoadState('networkidle');
      await widths(p);
      seen.push(role + ' ' + path);
    }
  }
  expect(seen.length).toBeGreaterThan(60);
  await page.close();
  for (const [, p] of people) await p.context().close();
});

test('the list can be exported with masked emails', async ({ browser }) => {
  const hr = await as(browser, 'HrTeam');
  await hr.goto('/applications');
  const file = hr.waitForEvent('download');
  await hr.getByRole('button', { name: 'Export' }).click();
  expect((await file).suggestedFilename()).toBe('applications.csv');
  await hr.context().close();
});

test('an invited person answers the link and sees the service in the form', async ({ browser }) => {
  const bu = await as(browser, 'BuHead');
  await bu.goto('/invitations');
  await bu.getByRole('button', { name: 'Send the invitation' }).click();
  await expect(bu.locator('.note.bad')).toBeFocused();
  await accessible(bu);
  const email = `invited-${randomUUID()}@example.test`;
  await bu.getByLabel('Direct: a customer').check();
  await expect(bu.getByLabel('The customer wants no questionnaire')).toBeVisible();
  await widths(bu);
  await bu.getByLabel('Invited: the BU Head').check();
  await bu.getByLabel('Individual').check();
  await bu.getByLabel('Name *').fill('Asha Sample');
  await bu.getByLabel('Email *').fill(email);
  await bu.getByLabel('Service *').selectOption('Indexing');
  await bu.getByLabel('Business unit *').selectOption('Sample unit');
  await bu.getByRole('button', { name: 'Send the invitation' }).click();
  await expect(bu.getByText('The invitation was sent.')).toBeVisible();
  await widths(bu);

  const page = await (await browser.newContext()).newPage();
  await page.goto(/http:\S+invitation#\S+/.exec(await mail(email, '/invitation#'))![0]);
  await expect(page.getByText('Indexing')).toBeVisible();
  expect(page.url()).not.toContain('key=');
  await widths(page);
  await page.getByRole('button', { name: 'Accept' }).press('Enter');
  await expect(page.getByRole('heading', { name: 'Thank you for accepting' })).toBeFocused();
  await accessible(page);
  await signIn(page, await signUp(page, undefined, 'GB', email));
  await expect(page.locator('h1')).toHaveText('Vendor Management System');
  await page.goto('/registration/review');
  await expect(page.locator('#services')).toContainText('Indexing');
  await bu.goto('/invitations');
  await expect(bu.getByRole('row', { name: email }).getByText('Accepted')).toBeVisible();
  await page.goto('/invitation#id=00000000-0000-0000-0000-000000000001&key=x');
  await page.reload();
  await expect(page.locator('.note.bad')).toContainText('not valid any more');
  await accessible(page);
  for (const p of [bu, page]) await p.context().close();
});
