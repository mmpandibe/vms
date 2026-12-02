import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { AdminApi, RoleRequest } from './admin-api';

@Component({
  selector: 'vms-requests',
  imports: [DatePipe, ErrorSummary],
  template: `
    <h1>Role requests</h1>
    <p>A role works only after a second person approves it.</p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="open">
      <h2 id="open" tabindex="-1">{{ list().length }} waiting</h2>
      @if (list().length) {
        <div class="scroll" tabindex="0" role="region" aria-labelledby="open">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Person</th>
                <th scope="col">Role</th>
                <th scope="col">Asked by</th>
                <th scope="col">Asked on</th>
                <th scope="col">Decision</th>
              </tr>
            </thead>
            <tbody>
              @for (item of list(); track item.id) {
                <tr>
                  <th scope="row">{{ item.person ?? 'Unnamed' }}</th>
                  <td>{{ item.role }}{{ item.isMfaRequired ? ' (second step required)' : '' }}</td>
                  <td>{{ item.requestedBy ?? 'Unnamed' }}</td>
                  <td>{{ item.requestedAt | date: 'd MMM y, HH:mm' }}</td>
                  <td>
                    @if (item.mayDecide) {
                      <div class="row">
                        <button class="btn primary" type="button" (click)="decide(item, true)">
                          Approve<span class="visually-hidden">
                            {{ item.role }} for {{ item.person }}</span
                          >
                        </button>
                        <button class="btn" type="button" (click)="decide(item, false)">
                          Refuse<span class="visually-hidden">
                            {{ item.role }} for {{ item.person }}</span
                          >
                        </button>
                      </div>
                    } @else {
                      Another person must decide
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <p>Nothing to decide.</p>
      }
    </section>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Requests {
  private readonly api = inject(AdminApi);
  protected readonly list = signal<RoleRequest[]>([]);
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load();
  }

  protected async decide(item: RoleRequest, approve: boolean): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await this.api.post(`/api/admin/role-requests/${item.id}/${approve ? 'approve' : 'refuse'}`);
      await this.load();
      this.said.set(
        `${item.role} for ${item.person ?? 'this person'} was ${approve ? 'approved' : 'refused'}.`,
      );
      document.getElementById('open')?.focus();
    } catch (error) {
      if (codeOf(error) !== 'prove-again') {
        this.problem.set(say(codeOf(error)));
      }
    }
  }

  private async load(): Promise<void> {
    try {
      this.list.set(await this.api.requests());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
