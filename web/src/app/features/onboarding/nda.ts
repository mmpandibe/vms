import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { OnboardingApi } from './onboarding-api';
import { Signature, SignatureForm } from './signature-form';

@Component({
  selector: 'vms-nda',
  imports: [ErrorSummary, RouterLink, SignatureForm],
  template: `
    <h1>Non-disclosure agreement (NDA)</h1>
    <vms-error-summary [message]="problem()" />
    @if (text()) {
      <section class="panel card" aria-labelledby="text-title">
        <h2 id="text-title">Text</h2>
        <p class="text">{{ text() }}</p>
      </section>
      <vms-signature-form what="agreement" [busy]="busy()" (signed)="sign($event)">
        <a class="btn" routerLink="/onboarding">Not now</a>
      </vms-signature-form>
    } @else if (none()) {
      <p>There is nothing to sign. <a routerLink="/onboarding">Onboarding status</a></p>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .text {
      white-space: pre-line;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Nda {
  private readonly api = inject(OnboardingApi);
  private readonly router = inject(Router);
  protected readonly text = signal('');
  protected readonly none = signal(false);
  protected readonly busy = signal(false);
  protected readonly problem = signal('');

  constructor() {
    this.api.nda().then(
      (nda) => this.text.set(nda.text),
      () => this.none.set(true),
    );
  }

  protected async sign(signature: Signature): Promise<void> {
    this.problem.set('');
    this.busy.set(true);
    try {
      await this.api.sign(signature);
      await this.router.navigateByUrl('/onboarding');
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    } finally {
      this.busy.set(false);
    }
  }
}
