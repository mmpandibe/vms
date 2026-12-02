import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { AuthFrame } from '../../shell/auth-frame';
import { ErrorSummary } from '../../ui/error-summary';

/** The page behind the link of an invitation. */
@Component({
  selector: 'vms-answer',
  imports: [AuthFrame, ErrorSummary, RouterLink],
  template: `
    <vms-auth-frame>
      <div hero>
        <h2>You are invited</h2>
        <p class="lead">You decide. Declining has no effect on you.</p>
      </div>
      <div class="panel auth">
        @switch (step()) {
          @case ('ask') {
            <h1>Invitation</h1>
            <vms-error-summary [message]="problem()" />
            @if (service()) {
              <p>
                We would like to work with you as a vendor for <strong>{{ service() }}</strong>.
              </p>
              <p>
                If you accept, you create an account with the email address that received this
                invitation, and complete your details.
              </p>
              <div class="row">
                <button class="btn primary" type="button" (click)="answer('accept')">Accept</button>
                <button class="btn" type="button" (click)="answer('decline')">Decline</button>
              </div>
            }
          }
          @case ('accepted') {
            <h1 id="done" tabindex="-1">Thank you for accepting</h1>
            <p>Please create your account with the same email address.</p>
            <a class="btn primary" routerLink="/sign-up">Create a vendor account</a>
            <p>Already registered? <a routerLink="/sign-in">Sign in</a></p>
          }
          @case ('declined') {
            <h1 id="done" tabindex="-1">You declined</h1>
            <p>Thank you for your answer. You do not need to do anything else.</p>
          }
        }
        <p><a routerLink="/privacy">Privacy notice</a></p>
      </div>
    </vms-auth-frame>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Answer {
  private readonly http = inject(HttpClient);
  private readonly link = new URLSearchParams(inject(ActivatedRoute).snapshot.fragment ?? '');
  protected readonly service = signal('');
  protected readonly step = signal<'ask' | 'accepted' | 'declined'>('ask');
  protected readonly problem = signal('');

  constructor() {
    // Takes the secret out of the address bar and the history.
    void inject(Router).navigate([], { replaceUrl: true });
    void this.open();
  }

  protected async answer(what: 'accept' | 'decline'): Promise<void> {
    this.problem.set('');
    try {
      await this.post(what);
      this.step.set(what === 'accept' ? 'accepted' : 'declined');
      setTimeout(() => document.getElementById('done')?.focus());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async open(): Promise<void> {
    try {
      this.service.set((await this.post<{ service: string }>('open')).service);
    } catch (error) {
      const code = codeOf(error);
      this.problem.set(
        code === 'link'
          ? 'This invitation is not valid any more. Please ask the person who invited you.'
          : say(code),
      );
    }
  }

  private post<T>(what: string): Promise<T> {
    const body = {
      id: this.link.get('id') ?? '00000000-0000-0000-0000-000000000000',
      key: this.link.get('key'),
    };
    return firstValueFrom(this.http.post<T>('/api/invitations/answer/' + what, body));
  }
}
