import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Session, safeNext } from '../../core/session';
import { AuthFrame } from '../../shell/auth-frame';
import { ErrorSummary } from '../../ui/error-summary';
import { PolicyTexts } from './policy-texts';

@Component({
  selector: 'vms-accept-policies',
  imports: [AuthFrame, ErrorSummary, PolicyTexts],
  template: `
    <vms-auth-frame>
      <div hero>
        <h2>Please read these first</h2>
        <p class="lead">They are new, or have changed since you last accepted them.</p>
      </div>
      <form class="panel auth" (submit)="accept($event)" novalidate>
        <h1>Policies to accept</h1>
        <vms-error-summary [message]="problem()" />
        <vms-policy-texts (loaded)="loaded.set(true)" />
        @if (loaded()) {
          <div class="field">
            <label class="pick" for="agree">
              <input
                id="agree"
                type="checkbox"
                aria-describedby="agree-error"
                [attr.aria-invalid]="error() ? true : null"
                [checked]="agreed()"
                (change)="agreed.set(!agreed())"
              />I have read the security policy and the privacy notice.</label
            >
            <span class="error" id="agree-error">{{ error() }}</span>
          </div>
          <button class="btn primary" type="submit">Accept and continue</button>
        }
        <button class="btn link" type="button" (click)="cancel()">Cancel and sign out</button>
      </form>
    </vms-auth-frame>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AcceptPolicies {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly session = inject(Session);
  protected readonly loaded = signal(false);
  protected readonly agreed = signal(false);
  protected readonly error = signal('');
  protected readonly problem = signal('');

  protected async accept(event: Event): Promise<void> {
    event.preventDefault();
    this.problem.set('');
    this.error.set('');
    if (!this.agreed()) {
      this.error.set('Read the texts and tick this box to continue.');
      document.getElementById('agree')?.focus();
      return;
    }
    try {
      await firstValueFrom(this.http.post('/api/identity/policies/accept', {}));
      await this.session.load();
      await this.router.navigateByUrl(safeNext(this.route.snapshot.queryParamMap.get('next')));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  protected async cancel(): Promise<void> {
    await this.session.signOut();
    await this.router.navigateByUrl('/sign-in');
  }
}
