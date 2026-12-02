import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { passkeysWork, usePasskey } from '../../core/passkeys';
import { Session, safeNext } from '../../core/session';
import { AuthFrame } from '../../shell/auth-frame';
import { ErrorSummary } from '../../ui/error-summary';
import { TextField } from '../../ui/text-field';

@Component({
  selector: 'vms-second-step',
  imports: [AuthFrame, ErrorSummary, TextField],
  template: `
    <vms-auth-frame>
      <div hero>
        <h2>One more step</h2>
        <p class="lead">
          A second step keeps your account safe even if someone learns your password.
        </p>
      </div>
      <form class="panel auth" (submit)="submit($event)" novalidate>
        <h1>Confirm it is you</h1>
        <vms-error-summary [message]="problem()" />
        @if (recovery()) {
          <vms-text-field
            fieldId="code"
            label="Recovery code"
            hint="One of the codes you saved. Each works once."
            [control]="code"
          />
        } @else {
          <vms-text-field
            fieldId="code"
            label="Code from your authenticator app"
            inputmode="numeric"
            autocomplete="one-time-code"
            hint="6 digits. You can paste it."
            [control]="code"
          />
        }
        <button class="btn primary" type="submit">Continue</button>
        @if (passkeys) {
          <button class="btn" type="button" (click)="withPasskey()">Use a passkey</button>
        }
        <button class="btn" type="button" (click)="switch()">
          {{ recovery() ? 'Use the authenticator app' : 'Use a recovery code' }}
        </button>
        <button class="btn link" type="button" (click)="cancel()">Cancel and sign out</button>
      </form>
    </vms-auth-frame>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SecondStep {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly session = inject(Session);
  protected readonly code = new FormControl('', { nonNullable: true });
  protected readonly recovery = signal(false);
  protected readonly problem = signal('');
  protected readonly passkeys = passkeysWork();

  protected submit(event: Event): Promise<void> {
    event.preventDefault();
    return this.run(() =>
      this.post('second-step', {
        kind: this.recovery() ? 'recovery' : 'totp',
        code: this.code.value,
      }),
    );
  }

  protected withPasskey(): Promise<void> {
    return this.run(async () => {
      const options = await this.post('passkey/sign-in/options', {});
      const credential = await usePasskey(options);
      await this.post('passkey/sign-in', { credential });
    });
  }

  protected switch(): void {
    this.recovery.set(!this.recovery());
    this.code.setValue('');
    this.problem.set('');
  }

  protected async cancel(): Promise<void> {
    await this.session.signOut();
    await this.router.navigateByUrl('/sign-in');
  }

  private async run(work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    try {
      await work();
      await this.session.load();
      await this.router.navigateByUrl(safeNext(this.route.snapshot.queryParamMap.get('next')));
    } catch (error) {
      this.code.setValue('');
      const code = codeOf(error);
      this.problem.set(say(code === 'failed' ? 'passkey-failed' : code));
    }
  }

  private post(path: string, body: unknown): Promise<unknown> {
    return firstValueFrom(this.http.post('/api/identity/' + path, body));
  }
}
