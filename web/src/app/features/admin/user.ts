import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Session } from '../../core/session';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';
import { AdminApi, Lists, UserDetails, stateClass } from './admin-api';

interface Question {
  heading: string;
  text: string;
  button: string;
  done: string;
  work: () => Promise<unknown>;
}

@Component({
  selector: 'vms-user',
  imports: [DatePipe, Dialog, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <p><a routerLink="/admin/users">Users and roles</a></p>
    @if (user(); as u) {
      <div class="row">
        <h1>{{ title(u) }}</h1>
        <span class="tag" [class]="stateClass(u.state)">{{ u.state }}</span>
      </div>
    } @else {
      <h1>User</h1>
    }
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (user(); as u) {
      <section class="panel card" aria-labelledby="account">
        <h2 id="account">Account</h2>
        <dl class="facts">
          <dt>Kind</dt>
          <dd>{{ u.userType === 'Vendor' ? 'Freelancer or vendor' : 'Staff' }}</dd>
          <dt>Email</dt>
          <dd>{{ u.email ?? 'Hidden for your role' }}</dd>
          <dt>Business unit</dt>
          <dd>{{ u.businessUnit ?? 'None' }}</dd>
          <dt>Last sign-in</dt>
          <dd>{{ u.lastSignInAt ? (u.lastSignInAt | date: 'd MMM y, HH:mm') : 'Never' }}</dd>
          <dt>Second step</dt>
          <dd>
            {{ u.hasSecondStep ? 'Set up' : 'Not set up'
            }}{{ u.isMfaRequired ? ', required by the role' : '' }}
          </dd>
        </dl>
        @if (session.can('users.manage')) {
          <div class="row">
            @if (u.state === 'Active') {
              <button class="btn" type="button" (click)="suspend(u)">Suspend</button>
            }
            @if (u.state === 'Suspended') {
              <button class="btn" type="button" (click)="reactivate(u)">Reactivate</button>
            }
            @if (u.state === 'Invited' && u.roles.length) {
              <button class="btn" type="button" (click)="invite(u)">Send a new invitation</button>
            }
          </div>
        }
      </section>
      @if (u.userType === 'Staff') {
        <section class="panel card" aria-labelledby="roles">
          <h2 id="roles">Roles</h2>
          @for (role of u.roles; track role.id) {
            <div class="row between line">
              <span>
                <strong>{{ role.name }}</strong>
                <span class="small muted"> since {{ role.grantedAt | date: 'd MMM y' }}</span>
              </span>
              @if (session.can('users.manage')) {
                <button class="btn" type="button" (click)="end(role.id, role.name)">
                  Take away<span class="visually-hidden"> {{ role.name }}</span>
                </button>
              }
            </div>
          }
          @for (request of u.openRequests; track request.id) {
            <div class="row line">
              <strong>{{ request.name }}</strong>
              <span class="tag warn">Waiting for approval</span>
              <span class="small muted">asked {{ request.requestedAt | date: 'd MMM y' }}</span>
            </div>
          }
          @if (!u.roles.length && !u.openRequests.length) {
            <p>No roles.</p>
          }
          @if (session.can('roles.request')) {
            <form class="row ask" (submit)="ask($event)" novalidate>
              <div class="field">
                <label for="role">Ask for another role</label>
                <select
                  id="role"
                  [formControl]="role"
                  aria-describedby="role-error"
                  [attr.aria-invalid]="roleError() ? true : null"
                >
                  <option value="">Choose</option>
                  @for (item of lists()?.roles; track item.roleCode) {
                    <option [value]="item.roleCode">{{ item.name }}</option>
                  }
                </select>
                <span class="error" id="role-error">{{ roleError() }}</span>
              </div>
              @if (lists()?.units?.length) {
                <div class="field">
                  <label for="unit">For the business unit</label>
                  <select id="unit" [formControl]="unit">
                    <option value="">No unit</option>
                    @for (item of lists()?.units; track item.id) {
                      <option [value]="item.id">{{ item.name }}</option>
                    }
                  </select>
                </div>
              }
              <button class="btn" type="submit">Ask for approval</button>
            </form>
            <p class="small muted">
              BU Heads, Managers, Team Leaders and Project Managers see applications only of their
              business units.
            </p>
          }
        </section>
      }
    }
    <vms-dialog
      dialogId="question"
      [heading]="question()?.heading ?? ''"
      [open]="question() !== null"
      (closed)="question.set(null)"
    >
      <p>{{ question()?.text }}</p>
      <div class="row">
        <button class="btn primary" type="button" (click)="yes()">{{ question()?.button }}</button>
        <button class="btn" type="button" (click)="question.set(null)">Cancel</button>
      </div>
    </vms-dialog>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .line {
      padding: 4px 0;
      border-top: 1px solid var(--line);
    }
    .ask {
      align-items: flex-end;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UserDetail {
  private readonly api = inject(AdminApi);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;
  protected readonly session = inject(Session);
  protected readonly user = signal<UserDetails | null>(null);
  protected readonly lists = signal<Lists | null>(null);
  protected readonly question = signal<Question | null>(null);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly roleError = signal('');
  protected readonly role = new FormControl('', { nonNullable: true });
  protected readonly unit = new FormControl('', { nonNullable: true });
  protected readonly stateClass = stateClass;

  constructor() {
    void this.start();
  }

  protected title(user: UserDetails): string {
    return user.name ?? (user.userType === 'Vendor' ? 'Freelancer or vendor' : 'User');
  }

  protected suspend(user: UserDetails): void {
    this.question.set({
      heading: 'Suspend this account?',
      text: 'All sessions end now and signing in stops working until you reactivate it.',
      button: 'Suspend',
      done: 'The account is suspended.',
      work: () => this.api.post(`/api/admin/users/${user.id}/suspend`),
    });
  }

  protected reactivate(user: UserDetails): Promise<void> {
    return this.run('The account is active again.', () =>
      this.api.post(`/api/admin/users/${user.id}/reactivate`),
    );
  }

  protected invite(user: UserDetails): Promise<void> {
    return this.run('A new invitation was sent. The earlier link no longer works.', () =>
      this.api.post(`/api/admin/users/${user.id}/invite`),
    );
  }

  protected end(id: string, name: string): void {
    this.question.set({
      heading: `Take away ${name}?`,
      text: 'The person is signed out. Giving the role back needs a new approval.',
      button: 'Take away',
      done: `${name} was taken away.`,
      work: () => this.api.delete('/api/admin/user-roles/' + id),
    });
  }

  protected async yes(): Promise<void> {
    const question = this.question();
    this.question.set(null);
    if (question) {
      await this.run(question.done, question.work);
    }
  }

  protected async ask(event: Event): Promise<void> {
    event.preventDefault();
    this.roleError.set('');
    if (!this.role.value) {
      this.roleError.set('Choose a role.');
      document.getElementById('role')?.focus();
      return;
    }
    await this.run('The HR Team now sees this request.', async () => {
      await this.api.post(`/api/admin/users/${this.id}/roles`, {
        role: this.role.value,
        businessUnitId: this.unit.value || null,
      });
      this.role.setValue('');
    });
  }

  private async start(): Promise<void> {
    try {
      await this.load();
      if (this.session.can('roles.request')) {
        this.lists.set(await this.api.lists());
      }
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    this.user.set(await this.api.user(this.id));
  }

  private async run(done: string, work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work();
      await this.load();
      this.said.set(done);
    } catch (error) {
      if (codeOf(error) !== 'prove-again') {
        const code = codeOf(error);
        this.problem.set(say(code === 'already' ? 'role-already' : code));
      }
    }
  }
}
