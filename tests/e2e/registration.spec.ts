import { Page, expect, test } from '@playwright/test';
import { crc32 } from 'node:zlib';
import { accessible, signIn, signUp } from './helpers.ts';

const SAMPLE = [
  'Asha Sample',
  'Mobile: +91 98765 43210',
  'City: Chennai',
  'Education: MA, English Literature',
  'Experience: 8 years',
  'Services: Copyediting, Indexing',
  'Software: Word, LaTeX editor',
  'Subjects: Humanities, Medicine',
  'Languages: English, Tamil',
  'Summary: Copyeditor for journals and books.',
];

const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==',
  'base64',
);

/** A small Word file, made here so that no real document is needed. */
function word(lines: string[]): Buffer {
  const xml = lines.map((l) => `<w:p><w:r><w:t>${l}</w:t></w:r></w:p>`).join('');
  const parts: [string, string][] = [
    ['[Content_Types].xml', '<Types/>'],
    ['word/document.xml', `<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>${xml}</w:body></w:document>`],
  ];
  const files: Buffer[] = [];
  const list: Buffer[] = [];
  let at = 0;
  for (const [name, text] of parts) {
    const data = Buffer.from(text);
    const head = Buffer.alloc(30);
    head.writeUInt32LE(0x04034b50, 0);
    head.writeUInt16LE(20, 4);
    head.writeUInt32LE(crc32(data), 14);
    head.writeUInt32LE(data.length, 18);
    head.writeUInt32LE(data.length, 22);
    head.writeUInt16LE(name.length, 26);
    const entry = Buffer.alloc(46);
    entry.writeUInt32LE(0x02014b50, 0);
    entry.writeUInt16LE(20, 4);
    entry.writeUInt16LE(20, 6);
    head.copy(entry, 16, 14, 28);
    entry.writeUInt32LE(at, 42);
    files.push(head, Buffer.from(name), data);
    list.push(entry, Buffer.from(name));
    at += 30 + name.length + data.length;
  }
  const size = list.reduce((n, b) => n + b.length, 0);
  const end = Buffer.alloc(22);
  end.writeUInt32LE(0x06054b50, 0);
  end.writeUInt16LE(parts.length, 8);
  end.writeUInt16LE(parts.length, 10);
  end.writeUInt32LE(size, 12);
  end.writeUInt32LE(at, 16);
  return Buffer.concat([...files, ...list, end]);
}

const docx = (lines: string[], name = 'resume-sample.docx') => ({
  name,
  mimeType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
  buffer: word(lines),
});

async function start(page: Page, company?: string, country?: string): Promise<void> {
  await signIn(page, await signUp(page, company, country));
  await page.getByRole('link', { name: 'Go to registration' }).click();
  await expect(page.locator('h1')).toHaveText('Start with your resume (optional)');
}

async function upload(page: Page, lines: string[]): Promise<void> {
  await page.locator('#file').setInputFiles(docx(lines));
  await expect(page.getByText('is ready. The virus scan passed.')).toBeVisible();
}

async function widths(page: Page): Promise<void> {
  for (const width of [320, 768, 1366]) {
    await page.setViewportSize({ width, height: 800 });
    await accessible(page);
  }
}

test('resume to reviewed form, with every screen state checked for AA', async ({ page }) => {
  test.setTimeout(300_000);
  await start(page);
  await widths(page);
  await upload(page, SAMPLE);
  await expect(page.locator('#file-title')).toBeFocused();
  await widths(page);
  await page.getByRole('button', { name: 'Read my resume' }).click();
  await expect(page.locator('#agree')).toBeFocused();
  await expect(page.locator('#agree-error')).toContainText('Tick the box');
  await accessible(page);
  await page.locator('#agree').check();
  await page.getByRole('button', { name: 'Read my resume' }).press('Enter');
  await expect(page.getByText('11 suggestions are ready')).toBeVisible();
  await accessible(page);
  await page.getByRole('link', { name: 'Check the suggestions' }).click();
  await expect(page.locator('h1')).toHaveText('Check what we found in your resume');
  await expect(page.getByText('11 still to check')).toBeVisible();
  await widths(page);
  await page.addStyleTag({ content: 'html{font-size:200%}*{line-height:1.5!important;letter-spacing:.12em!important;word-spacing:.16em!important}' });
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
  await page.reload();

  // Looking at a suggestion does not save it.
  await page.getByRole('button', { name: 'Continue to security questions' }).click();
  await expect(page.locator('.note.bad')).toBeFocused();
  await expect(page.locator('#firstName-error')).toContainText('Accept, change or clear');
  await accessible(page);
  await page.locator('.note.bad').getByRole('link', { name: 'First name' }).click();
  await expect(page.locator('#firstName')).toBeFocused();

  await page.getByRole('button', { name: 'Accept : First name' }).press('Enter');
  await expect(page.getByText('10 still to check')).toBeVisible();
  await expect(page.locator('#lastName')).toBeFocused();
  await page.locator('#lastName').fill('Changed');
  await page.getByRole('button', { name: 'Use my change : Last name' }).click();
  await expect(page.getByText('Changed by you', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Clear : Languages' }).click();
  await expect(page.getByText('Cleared by you', { exact: true })).toBeVisible();
  await page.locator('#services').click();
  await accessible(page);
  await page.getByLabel('Graphics').check();
  await page.getByRole('button', { name: 'Use my change : Services' }).click();
  for (let left = 7; left > 0; left--) {
    await expect(page.getByText(`${left} still to check`)).toBeVisible();
    await page.getByRole('button', { name: /^Accept :/ }).first().click();
  }
  await expect(page.getByText('All suggestions are checked')).toBeVisible();
  await page.reload();
  await expect(page.locator('#lastName')).toHaveValue('Changed');
  await expect(page.locator('#services')).toContainText('Copyediting, Indexing, Graphics');
  await page.getByRole('button', { name: 'Continue to security questions' }).click();
  await expect(page.locator('.note.bad')).toBeFocused();
  await page.getByLabel('Languages').fill('English');
  await page.getByLabel('I am 18 or older').check();
  await page.getByLabel('Street and door number').fill('1 Sample Street');
  await page.getByLabel('PIN or postal code').fill('600001');
  await page.getByLabel('Work type').selectOption('Part time');
  await page.getByLabel('PAN (Permanent Account Number)').fill('ABCDE12');
  await page.getByRole('button', { name: 'Continue to security questions' }).click();
  await expect(page.locator('#pan-error')).toContainText('10 characters');
  await accessible(page);
  await page.getByLabel('PAN (Permanent Account Number)').fill('abcpe1234f');
  await page.getByLabel('Aadhaar number').fill('2345 6789 0123');
  await page.locator('#photo').setInputFiles({ name: 'me.png', mimeType: 'image/png', buffer: PNG });
  await expect(page.getByText('me.png')).toBeVisible();
  await page.locator('#photo').setInputFiles({ name: 'me.gif', mimeType: 'image/gif', buffer: Buffer.from('GIF89a') });
  await expect(page.locator('#photo-error')).toContainText('JPEG or PNG');
  await page.getByRole('button', { name: 'Continue to security questions' }).click();

  await expect(page.locator('h1')).toHaveText('Questions');
  await widths(page);
  await page.getByRole('button', { name: 'Continue to the summary' }).click();
  await expect(page.locator('.note.bad')).toBeFocused();
  await page.locator('.note.bad').getByRole('link').first().click();
  await expect(page.locator('#SI01')).toBeFocused();
  await accessible(page);
  for (const group of await page.locator('fieldset').all()) await group.getByLabel('Yes').check();
  await page.getByRole('button', { name: 'Continue to the summary' }).click();

  await expect(page.locator('h1')).toHaveText('Check and send');
  await expect(page.getByText('XXXXX1234X')).toBeVisible();
  await expect(page.getByText('XXXX-XXXX-0123')).toBeVisible();
  await expect(page.getByText('2345 6789 0123')).toHaveCount(0);
  await widths(page);
  await page.getByRole('button', { name: 'Send my registration' }).click();
  await expect(page.locator('#declared-error')).toContainText('Tick this box');
  await page.locator('#declared').check();
  await page.getByRole('button', { name: 'Send my registration' }).press('Enter');
  await expect(page.getByRole('heading', { name: 'Thank you' })).toBeFocused();
  await accessible(page);

  await page.getByRole('link', { name: 'Read and sign the NDA' }).click();
  await expect(page.getByText('PLACEHOLDER NON-DISCLOSURE AGREEMENT')).toBeVisible();
  await widths(page);
  await page.getByRole('button', { name: 'Sign the agreement' }).click();
  await expect(page.locator('#name')).toBeFocused();
  await page.getByLabel('Your full name').fill('Asha Changed');
  await page.getByLabel('Draw it').check();
  await page.locator('#agree').check();
  await page.getByRole('button', { name: 'Sign the agreement' }).click();
  await expect(page.getByText('Draw your signature')).toBeVisible();
  await accessible(page);
  await page.locator('canvas').scrollIntoViewIfNeeded();
  const pad = (await page.locator('canvas').boundingBox())!;
  await page.mouse.move(pad.x + 30, pad.y + 60);
  await page.mouse.down();
  await page.mouse.move(pad.x + 160, pad.y + 30, { steps: 5 });
  await page.mouse.up();
  await page.getByRole('button', { name: 'Sign the agreement' }).click();
  await expect(page.locator('h1')).toHaveText('Onboarding status');
  await expect(page.getByRole('region', { name: 'Copyediting' }).getByText('HR review').first()).toBeVisible();
  await expect(page.locator('main [aria-current=step]')).toHaveCount(3);
  await widths(page);
  const file = page.waitForEvent('download');
  await page.getByRole('link', { name: 'Download the signed NDA' }).click();
  expect((await file).suggestedFilename()).toBe('nda-signed.txt');
  await page.getByRole('button', { name: 'Withdraw Graphics' }).click();
  await accessible(page);
  await page.getByRole('dialog').getByRole('button', { name: 'Withdraw', exact: true }).click();
  await expect(page.getByText('Graphics was withdrawn.')).toBeVisible();
  await accessible(page);
  await page.goto('/registration/review');
  await expect(page.locator('h1')).toHaveText('Onboarding status');
});

test('a company answers more questions, and a No is held for HR', async ({ page }) => {
  await start(page, 'Northline Pages Ltd', 'GB');
  await page.getByRole('link', { name: 'Fill the form myself' }).click();
  await expect(page.getByLabel('Company name')).toHaveValue('Northline Pages Ltd');
  await expect(page.getByLabel('PAN (Permanent Account Number)')).toHaveCount(0);
  await widths(page);
  for (const [label, value] of [
    ['Street and door number', '2 Sample Road'],
    ['City', 'London'],
    ['Primary contact: full name', 'Pat One'],
    ['Primary contact: email', 'pat@firm.example'],
    ['Primary contact: mobile number', '+44 20 7946 0000'],
    ['Secondary contact: full name', 'Sam Two'],
    ['Secondary contact: email', 'sam@firm.example'],
    ['Secondary contact: mobile number', '+44 20 7946 0001'],
    ['Experience in years', '12'],
  ])
    await page.getByLabel(label).fill(value);
  for (const [field, option] of [['services', 'Other'], ['platforms', 'PDF'], ['specializations', 'Science']]) {
    await page.locator('#' + field).click();
    await page.getByRole('group').filter({ has: page.locator('#' + field) }).getByLabel(option, { exact: true }).first().check();
  }
  await page.getByLabel('Other service').fill('Sample service');
  await page.getByRole('button', { name: 'Continue to security questions' }).click();
  await expect(page.locator('h1')).toHaveText('Questions');
  await expect(page.locator('fieldset')).toHaveCount(20);
  await widths(page);
  for (const group of await page.locator('fieldset').all()) await group.getByLabel('Yes').check();
  await page.locator('#SC03').getByLabel('No').check();
  await page.getByRole('button', { name: 'Continue to the summary' }).click();
  await page.locator('#declared').check();
  await page.getByRole('button', { name: 'Send my registration' }).click();
  await expect(page.getByText('you do not satisfy our basic security requirements')).toBeVisible();
  await accessible(page);
  await page.getByRole('main').getByRole('link', { name: 'Onboarding status' }).click();
  await expect(page.getByText('With HR', { exact: true })).toBeVisible();
});

test('the form works without a resume, and work can be finished later', async ({ page }) => {
  await start(page);
  await page.getByRole('link', { name: 'Fill the form myself' }).click();
  await expect(page.locator('h1')).toHaveText('Your details');
  await page.getByLabel('First name').fill('Own');
  await page.getByLabel('Experience in years').fill('many');
  await page.getByRole('button', { name: 'Save and finish later' }).click();
  await expect(page.locator('#experienceYears-error')).toContainText('number of years');
  await page.getByLabel('Experience in years').fill('2.5');
  await page.getByRole('button', { name: 'Save and finish later' }).click();
  await expect(page.getByText('Saved. You can come back')).toBeVisible();
  await page.goto('/registration/review');
  await expect(page.getByLabel('First name')).toHaveValue('Own');
  await page.getByRole('button', { name: 'Continue to security questions' }).click();
  await expect(page.locator('#lastName-error')).toContainText('required');
  await accessible(page);
});

test('reading can fail or be stopped, and files are checked', async ({ page }) => {
  await start(page);
  await page.locator('#file').setInputFiles({ name: 'resume.txt', mimeType: 'text/plain', buffer: Buffer.from('x') });
  await expect(page.locator('.note.bad')).toContainText('Choose a PDF or a Word file');
  await page.locator('#file').setInputFiles({ name: 'resume.docx', mimeType: 'application/zip', buffer: Buffer.from('not a word file') });
  await expect(page.locator('.note.bad')).toContainText('Choose a PDF or a Word file');
  await accessible(page);
  await upload(page, [...SAMPLE, 'VMS-TEST: failed']);
  await page.locator('#agree').check();
  await page.getByRole('button', { name: 'Read my resume' }).click();
  await expect(page.getByText('Reading did not finish')).toBeVisible();
  await accessible(page);
  await upload(page, [...SAMPLE, 'VMS-TEST: slow']);
  await page.getByRole('button', { name: 'Read my resume' }).click();
  await expect(page.getByText('Reading your resume.')).toBeVisible();
  await accessible(page);
  await page.getByRole('button', { name: 'Stop reading' }).press('Enter');
  await expect(page.getByText('Reading did not finish')).toBeVisible();
  await expect(page.locator('#file-title')).toBeFocused();
  const file = page.waitForEvent('download');
  await page.getByRole('link', { name: 'Download' }).click();
  expect((await file).suggestedFilename()).toBe('resume-sample.docx');
  await page.getByRole('button', { name: 'Remove file' }).click();
  await expect(page.getByText('Choose resume file')).toBeVisible();
});
