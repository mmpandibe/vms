import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Session } from '../../core/session';
import { AuthFrame } from '../../shell/auth-frame';
import { ErrorSummary } from '../../ui/error-summary';
import { TextField } from '../../ui/text-field';

const PASSWORD = ['too-short', 'too-long', 'too-common', 'contains-email'];

@Component({
  selector: 'vms-reset-password',
  imports: [AuthFrame, ErrorSummary, RouterLink, TextField],
  template: `
    <vms-auth-frame>
      <div hero>
        <h2>Back into your account</h2>
        <p class="lead">
          A reset ends your other sessions. If you use a second step, you will still need it to sign
          in.
        </p>
      </div>
      @switch (step()) {
        @case ('ask') {
          <form class="panel auth" (submit)="ask($event)" novalidate>
            <h1>Reset my password</h1>
            <vms-error-summary [message]="problem()" />
            <vms-text-field
              fieldId="email"
              label="Email"
              type="email"
              autocomplete="username"
              [control]="email"
            />
            <button class="btn primary" type="submit">Send a reset link</button>
            <p><a routerLink="/sign-in">Back to sign in</a></p>
          </form>
        }
        @case ('sent') {
          <div class="panel auth">
            <h1 id="sent-title" tabindex="-1">Check your email</h1>
            <p role="status">
              If the email has an account, a link is on its way. It works for 30 minutes.
            </p>
            <p><a routerLink="/sign-in">Back to sign in</a></p>
          </div>
        }
        @case ('choose') {
          <form class="panel auth" (submit)="finish($event)" novalidate>
            <h1>{{ invited ? 'Choose your password' : 'Choose a new password' }}</h1>
            <vms-error-summary [message]="problem()" />
            <vms-text-field
              fieldId="password"
              label="New password"
              type="password"
              autocomplete="new-password"
              hint="At least 12 characters. A few unrelated words work well."
              [control]="password"
              [error]="passwordError()"
            />
            <button class="btn primary" type="submit">Save new password</button>
            @if (invited) {
              <p>If the link does not work any more, ask your administrator for a new one.</p>
            } @else {
              <p><a routerLink="/reset-password">Ask for a new link</a></p>
            }
          </form>
        }
        @case ('done') {
          <div class="panel auth">
            <h1 id="done-title" tabindex="-1">
              {{ invited ? 'Your account is ready' : 'Password changed' }}
            </h1>
            <p>
              {{ invited ? '' : 'All sessions were ended. ' }}Please sign in with the new password.
            </p>
            <a class="btn primary" routerLink="/sign-in">Go to sign in</a>
          </div>
        }
      }
    </vms-auth-frame>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ResetPassword {
  private readonly http = inject(HttpClient);
  private readonly session = inject(Session);
  private readonly link = new URLSearchParams(inject(ActivatedRoute).snapshot.fragment ?? '');
  protected readonly invited = this.link.has('new');
  protected readonly step = signal<'ask' | 'sent' | 'choose' | 'done'>(
    this.link.has('key') ? 'choose' : 'ask',
  );
  protected readonly email = new FormControl('', { nonNullable: true });
  protected readonly password = new FormControl('', { nonNullable: true });
  protected readonly problem = signal('');
  protected readonly passwordError = signal('');

  constructor() {
    const router = inject(Router);
    // Takes the secret out of the address bar and the history.
    if (this.link.has('key')) {
      void router.navigate([], { replaceUrl: true });
    }
  }

  protected async ask(event: Event): Promise<void> {
    event.preventDefault();
    this.problem.set('');
    try {
      await firstValueFrom(this.http.post('/api/identity/reset', { email: this.email.value }));
      this.show('sent');
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  protected async finish(event: Event): Promise<void> {
    event.preventDefault();
    this.problem.set('');
    this.passwordError.set('');
    try {
      await firstValueFrom(
        this.http.post('/api/identity/reset/finish', {
          id: this.link.get('id'),
          key: this.link.get('key'),
          password: this.password.value,
        }),
      );
      await this.session.load();
      this.show('done');
    } catch (error) {
      const code = codeOf(error);
      if (PASSWORD.includes(code)) {
        this.passwordError.set(say(code));
        document.getElementById('password')?.focus();
      } else {
        this.problem.set(say(code));
      }
    }
  }

  private show(step: 'sent' | 'done'): void {
    this.step.set(step);
    setTimeout(() => document.getElementById(step + '-title')?.focus());
  }
}
