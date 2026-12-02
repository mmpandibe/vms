import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Session, safeNext } from '../../core/session';
import { AuthFrame } from '../../shell/auth-frame';
import { AddMethod } from '../account/add-method';

@Component({
  selector: 'vms-set-up-second-step',
  imports: [AddMethod, AuthFrame],
  template: `
    <vms-auth-frame>
      <div hero>
        <h2>Your role needs a second step</h2>
        <p class="lead">
          It protects people's data. You set it up once, then use it each time you sign in.
        </p>
      </div>
      <div class="panel auth">
        <h1>Set up your second step</h1>
        <vms-add-method (finished)="done()" />
        <button class="btn link" type="button" (click)="cancel()">Cancel and sign out</button>
      </div>
    </vms-auth-frame>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SetUpSecondStep {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly session = inject(Session);

  protected async done(): Promise<void> {
    await this.session.load();
    await this.router.navigateByUrl(safeNext(this.route.snapshot.queryParamMap.get('next')));
  }

  protected async cancel(): Promise<void> {
    await this.session.signOut();
    await this.router.navigateByUrl('/sign-in');
  }
}
