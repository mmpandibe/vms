import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { FormControl } from '@angular/forms';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { say } from '../core/messages';
import { codeOf } from '../core/answers';
import { ProveAgain } from '../core/prove-again';
import { Session } from '../core/session';
import { Dialog } from '../ui/dialog';
import { ErrorSummary } from '../ui/error-summary';
import { TextField } from '../ui/text-field';

const WARN_MS = 2 * 60_000;

/** Time limit warning, and the question to prove again who you are. */
@Component({
  selector: 'vms-session-dialogs',
  imports: [Dialog, ErrorSummary, TextField],
  template: `
    <vms-dialog
      dialogId="idle"
      heading="Do you want to stay signed in?"
      [open]="warning()"
      (closed)="stay()"
    >
      <p>You will be signed out soon because nothing happened for a while. Saved work is kept.</p>
      <div class="row">
        <button class="btn primary" type="button" (click)="stay()">Stay signed in</button>
        <button class="btn" type="button" (click)="leave()">Sign out</button>
      </div>
    </vms-dialog>
    <vms-dialog
      dialogId="prove"
      heading="Confirm it is you"
      [open]="prove.open()"
      (closed)="prove.done(false)"
    >
      <p>This change needs a recent sign-in.</p>
      <form (submit)="confirm($event)" novalidate>
        <vms-error-summary [message]="problem()" />
        @if (useCode()) {
          <vms-text-field
            fieldId="prove-code"
            label="Code from your authenticator app"
            inputmode="numeric"
            autocomplete="one-time-code"
            [control]="value"
          />
        } @else {
          <vms-text-field
            fieldId="prove-password"
            label="Password"
            type="password"
            autocomplete="current-password"
            [control]="value"
          />
        }
        <div class="row">
          <button class="btn primary" type="submit">Confirm</button>
          <button class="btn" type="button" (click)="switch()">
            {{ useCode() ? 'Use my password' : 'Use my authenticator app' }}
          </button>
          <button class="btn" type="button" (click)="prove.done(false)">Cancel</button>
        </div>
      </form>
    </vms-dialog>
  `,
  styles: `
    form {
      display: flex;
      flex-direction: column;
      gap: 8px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SessionDialogs {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly session = inject(Session);
  protected readonly prove = inject(ProveAgain);
  protected readonly warning = signal(false);
  protected readonly value = new FormControl('', { nonNullable: true });
  protected readonly useCode = signal(false);
  protected readonly problem = signal('');

  constructor() {
    const timer = setInterval(() => void this.check(), 5000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected async stay(): Promise<void> {
    this.warning.set(false);
    await firstValueFrom(this.http.post('/api/identity/keep', {})).catch(() => undefined);
  }

  protected async leave(): Promise<void> {
    this.warning.set(false);
    await this.session.signOut();
    await this.router.navigateByUrl('/sign-in');
  }

  protected switch(): void {
    this.useCode.set(!this.useCode());
    this.value.setValue('');
    this.problem.set('');
  }

  protected async confirm(event: Event): Promise<void> {
    event.preventDefault();
    this.problem.set('');
    try {
      await firstValueFrom(
        this.http.post('/api/identity/prove', {
          kind: this.useCode() ? 'totp' : 'password',
          value: this.value.value,
        }),
      );
      this.value.setValue('');
      this.prove.done(true);
    } catch (error) {
      this.value.setValue('');
      this.problem.set(say(codeOf(error)));
    }
  }

  private async check(): Promise<void> {
    if (this.session.stage() === 'out') {
      this.warning.set(false);
      await this.router.navigate(['/sign-in'], { queryParams: { next: this.router.url } });
      return;
    }
    if (this.session.stage() !== 'full') {
      return;
    }
    const left = this.session.lastUsed() + this.session.idleMinutes() * 60_000 - Date.now();
    if (left <= 0) {
      this.warning.set(false);
      const next = this.router.url;
      await this.session.expire();
      await this.router.navigate(['/sign-in'], { queryParams: { next } });
    } else {
      this.warning.set(left <= WARN_MS);
    }
  }
}
