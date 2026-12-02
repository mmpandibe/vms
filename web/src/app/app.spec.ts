import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';
import { Session, safeNext } from './core/session';
import { MENU } from './shell/menu-items';

async function open(url: string, stage: string, actions: string[] = []): Promise<HTMLElement> {
  localStorage.clear();
  TestBed.configureTestingModule({
    providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
  });
  const loading = TestBed.inject(Session).load();
  TestBed.inject(HttpTestingController)
    .expectOne('/api/identity/session')
    .flush({ stage, actions, email: 'sample@example.test', idleMinutes: 30 });
  await loading;
  const harness = await RouterTestingHarness.create(url);
  harness.detectChanges();
  return harness.fixture.nativeElement as HTMLElement;
}

describe('page frame', () => {
  it('has one main heading and one main area', async () => {
    const page = await open('/', 'full');
    expect(page.querySelectorAll('h1').length).toBe(1);
    expect(page.querySelectorAll('main').length).toBe(1);
  });

  it('hides what the role does not allow', async () => {
    const page = await open('/', 'full');
    expect(page.querySelector('nav')!.textContent).not.toContain('Audit log');
    expect(page.querySelectorAll('nav li').length).toBe(
      MENU.flatMap((g) => g.items).filter((i) => !i.needs).length,
    );
  });

  it('gives every menu item an icon and a name', async () => {
    const all = MENU.flatMap((g) => g.items).flatMap((i) => i.needs ?? []);
    const page = await open('/', 'full', all);
    const items = [...page.querySelectorAll('nav li')];
    expect(items.length).toBe(MENU.flatMap((g) => g.items).length);
    for (const item of items) {
      expect(item.querySelector('svg path[d]')).not.toBeNull();
      expect(item.textContent?.trim()).not.toBe('');
    }
  });

  it('collapses the menu and remembers only that', async () => {
    const page = await open('/', 'full');
    const toggle = page.querySelector<HTMLButtonElement>('.toggle')!;
    const before = toggle.getAttribute('aria-expanded');
    toggle.click();
    TestBed.tick();
    expect(toggle.getAttribute('aria-expanded')).not.toBe(before);
    expect(Object.keys(localStorage)).toEqual(['vms-menu']);
  });

  it.each([
    ['out', 'Sign in'],
    ['mfa', 'Confirm it is you'],
    ['setup', 'Set up your second step'],
  ])('stage %s is sent to its own page first', async (stage, heading) => {
    const page = await open('/account', stage);
    expect(page.querySelector('h1')?.textContent).toBe(heading);
  });

  it('never follows a link to another site after signing in', () => {
    for (const bad of [
      '//evil.test',
      '/\\evil.test',
      'https://evil.test',
      'javascript:alert(1)',
      '',
      null,
    ]) {
      expect(safeNext(bad)).toBe('/');
    }
    expect(safeNext('/account?x=1')).toBe('/account?x=1');
  });
});
