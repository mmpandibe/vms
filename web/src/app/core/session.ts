import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';

export type Stage = 'out' | 'mfa' | 'setup' | 'policy' | 'full' | 'offline';

interface SessionAnswer {
  stage: Stage;
  type?: string;
  email?: string | null;
  actions?: readonly string[];
  idleMinutes?: number;
}

/** Who is signed in. Nothing of this is kept in browser storage. */
@Injectable({ providedIn: 'root' })
export class Session {
  private readonly http = inject(HttpClient);
  private readonly state = signal<SessionAnswer>({ stage: 'out' });
  private readonly lastUse = signal(Date.now());

  readonly stage = computed(() => this.state().stage);
  readonly isVendor = computed(() => this.state().type === 'Vendor');
  readonly email = computed(() => this.state().email ?? '');
  private readonly actions = computed(() => new Set(this.state().actions ?? []));
  readonly idleMinutes = computed(() => this.state().idleMinutes ?? 30);
  readonly lastUsed = this.lastUse.asReadonly();
  /** True after the time limit ended a session, so that the sign-in page can say so. */
  readonly timedOut = signal(false);

  // Tells the other tabs of this browser about use and signing out. It carries no data.
  private readonly tabs = new BroadcastChannel('vms');

  constructor() {
    this.tabs.onmessage = (message: MessageEvent<'used' | 'out'>) => {
      if (message.data === 'used') {
        this.lastUse.set(Date.now());
      } else {
        void this.load();
      }
    };
  }

  /** Only decides what is shown. The server checks every request itself. */
  can(action: string): boolean {
    return this.actions().has(action);
  }

  /** Also renews the anti-forgery token. */
  async load(): Promise<void> {
    try {
      this.state.set(await firstValueFrom(this.http.get<SessionAnswer>('/api/identity/session')));
      this.used();
    } catch {
      this.state.set({ stage: 'offline' });
    }
  }

  used(): void {
    const now = Date.now();
    if (now - this.lastUse() > 5000) {
      this.tabs.postMessage('used');
    }
    this.lastUse.set(now);
  }

  async ended(timeLimit: boolean): Promise<void> {
    this.timedOut.set(timeLimit);
    await this.load();
  }

  /** The time limit passed in this browser: end the session on the server too. */
  async expire(): Promise<void> {
    await firstValueFrom(this.http.post('/api/identity/sign-out', {})).catch(() => undefined);
    this.tabs.postMessage('out');
    await this.ended(true);
  }

  async signOut(): Promise<void> {
    await firstValueFrom(this.http.post('/api/identity/sign-out', {}));
    this.timedOut.set(false);
    this.tabs.postMessage('out');
    await this.load();
  }
}

/** Where a person must go first. */
export function firstStop(stage: Stage): string | null {
  switch (stage) {
    case 'mfa':
      return '/second-step';
    case 'setup':
      return '/set-up-second-step';
    case 'policy':
      return '/policies';
    case 'full':
      return null;
    default:
      return '/sign-in';
  }
}

export const signedIn: CanActivateFn = (_route, state) => {
  const stop = firstStop(inject(Session).stage());
  return stop === null
    ? true
    : inject(Router).createUrlTree([stop], {
        queryParams: { next: state.url === '/' ? null : state.url },
      });
};

export const needsStage =
  (stage: Stage): CanActivateFn =>
  () => {
    const now = inject(Session).stage();
    return now === stage ? true : inject(Router).createUrlTree([firstStop(now) ?? '/']);
  };

export const allowed =
  (action: string): CanActivateFn =>
  () =>
    inject(Session).can(action) ? true : inject(Router).createUrlTree(['/not-found']);

/** Only addresses inside this app, so that a link cannot send people elsewhere. */
export function safeNext(next: string | null): string {
  return next && /^\/(?![/\\])/.test(next) ? next : '/';
}
