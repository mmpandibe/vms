import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Session } from '../../core/session';
import { AuthFrame } from '../../shell/auth-frame';
import { PolicyTexts } from './policy-texts';

@Component({
  selector: 'vms-read-policies',
  imports: [AuthFrame, PolicyTexts, RouterLink],
  template: `
    <vms-auth-frame>
      <div hero>
        <h2>How we treat your data</h2>
        <p class="lead">Read these before you create an account. You can read them at any time.</p>
      </div>
      <div class="panel auth">
        <h1>Security policy and privacy notice</h1>
        <vms-policy-texts />
        <p>
          @if (session.stage() === 'full') {
            <a routerLink="/my-privacy">Back to my privacy</a>
          } @else {
            <a routerLink="/sign-in">Go to sign in</a>
          }
        </p>
      </div>
    </vms-auth-frame>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReadPolicies {
  protected readonly session = inject(Session);
}
