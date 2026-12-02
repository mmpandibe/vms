import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { passkeysWork, usePasskey } from '../../core/passkeys';
import { Session, firstStop, safeNext } from '../../core/session';
import { AuthFrame } from '../../shell/auth-frame';
import { ErrorSummary } from '../../ui/error-summary';
import { TextField } from '../../ui/text-field';

@Component({
  selector: 'vms-sign-in',
  imports: [AuthFrame, ErrorSummary, ReactiveFormsModule, RouterLink, TextField],
  template: `
    <vms-auth-frame>
      <div hero>
        <h2>Vendor Management System</h2>
        <p class="lead">
          From first resume to final invoice, freelancers, vendor companies and staff work in one
          place.
        </p>
        <ul>
          <li>
            <strong>Register faster.</strong> Upload a resume and check the suggested details.
          </li>
          <li><strong>See every file.</strong> Each job has a status, an owner and a due date.</li>
          <li><strong>Follow your invoices.</strong> Know what is approved and what is paid.</li>
        </ul>
      </div>
      <form class="panel auth" (submit)="submit($event)" novalidate>
        <h1>Sign in</h1>
        @if (session.timedOut()) {
          <p class="note good" role="status">
            You were signed out after the time limit. Sign in to continue.
          </p>
        }
        @if (session.stage() === 'offline') {
          <p class="note bad" role="alert">
            The VMS server does not answer. Please try again later.
          </p>
        }
        <vms-error-summary [message]="problem()" />
        <vms-text-field
          fieldId="email"
          label="Email"
          type="email"
          autocomplete="username"
          [control]="email"
        />
        <vms-text-field
          fieldId="password"
          label="Password"
          [type]="shown() ? 'text' : 'password'"
          autocomplete="current-password"
          hint="You can paste it or use a password manager."
          [control]="password"
        />
        <label class="pick">
          <input type="checkbox" [checked]="shown()" (change)="shown.set(!shown())" />Show password
        </label>
        <button class="btn primary" type="submit" [attr.aria-disabled]="busy()">Sign in</button>
        @if (passkeys) {
          <button class="btn" type="button" (click)="withPasskey()">Sign in with a passkey</button>
        }
        <p><a routerLink="/reset-password">Reset my password</a></p>
        <p>New vendor? <a routerLink="/sign-up">Create a vendor account</a></p>
      </form>
    </vms-auth-frame>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignIn {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly session = inject(Session);
  protected readonly email = new FormControl('', { nonNullable: true });
  protected readonly password = new FormControl('', { nonNullable: true });
  protected readonly shown = signal(false);
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly passkeys = passkeysWork();

  protected submit(event: Event): Promise<void> {
    event.preventDefault();
    return this.run(() =>
      this.post('sign-in', { email: this.email.value, password: this.password.value }),
    );
  }

  protected withPasskey(): Promise<void> {
    return this.run(async () => {
      const options = await this.post('passkey/sign-in/options', {});
      let credential: string;
      try {
        credential = await usePasskey(options);
      } catch {
        this.problem.set(say('passkey-failed'));
        return;
      }
      await this.post('passkey/sign-in', { credential });
    });
  }

  private async run(work: () => Promise<unknown>): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.problem.set('');
    try {
      await work();
      if (!this.problem()) {
        this.session.timedOut.set(false);
        await this.session.load();
        const next = safeNext(this.route.snapshot.queryParamMap.get('next'));
        const stop = firstStop(this.session.stage());
        await (stop
          ? this.router.navigate([stop], { queryParams: { next: next === '/' ? null : next } })
          : this.router.navigateByUrl(next));
      }
    } catch (error) {
      this.password.setValue('');
      this.problem.set(say(codeOf(error)));
    } finally {
      this.busy.set(false);
    }
  }

  private post(path: string, body: unknown): Promise<unknown> {
    return firstValueFrom(this.http.post('/api/identity/' + path, body));
  }
}
