import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { FeedbackApi, Row } from './feedback-api';

/** The vendor's own feedback. */
@Component({
  selector: 'vms-my-feedback',
  imports: [DatePipe, ErrorSummary, RouterLink],
  template: `
    <h1 id="title" tabindex="-1">My feedback</h1>
    <p>
      The Project Manager gives feedback about your results. You can reply until the feedback is
      closed.
    </p>
    <vms-error-summary [message]="problem()" />
    @if (rows(); as list) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found">
          {{ waiting() }} {{ waiting() === 1 ? 'entry waits' : 'entries wait' }} for your answer
        </h2>
        @if (list.length) {
          <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
            <table class="table">
              <thead>
                <tr>
                  <th scope="col">Key</th>
                  <th scope="col">Article</th>
                  <th scope="col">Title</th>
                  <th scope="col">Type</th>
                  <th scope="col">Status</th>
                  <th scope="col">Given</th>
                  <th scope="col">Please answer by</th>
                </tr>
              </thead>
              <tbody>
                @for (t of list; track t.key) {
                  <tr>
                    <th scope="row">
                      <a [routerLink]="['/my-feedback', t.key]">{{ t.key }}</a>
                    </th>
                    <td>{{ t.article }}</td>
                    <td>{{ t.title }}</td>
                    <td>{{ t.type }}</td>
                    <td>
                      <span class="tag" [class.warn]="t.state === 'WaitingForVendor'">{{
                        t.state === 'WaitingForVendor' ? 'Waits for you' : t.label
                      }}</span>
                    </td>
                    <td>{{ t.openedAt | date: 'dd-MMM-y' }}</td>
                    <td>{{ t.due | date: 'dd-MMM-y' }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else {
          <p>You have no feedback yet.</p>
        }
      </section>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    p,
    li {
      overflow-wrap: anywhere;
    }
    th a {
      display: inline-block;
      min-height: 24px;
      font-weight: 600;
      white-space: nowrap;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyFeedback {
  protected readonly rows = signal<Row[] | null>(null);
  protected readonly problem = signal('');

  constructor() {
    inject(FeedbackApi)
      .get<Row[]>('my-feedback')
      .then(
        (rows) => this.rows.set(rows),
        (error: unknown) => this.problem.set(say(codeOf(error))),
      );
  }

  protected waiting(): number {
    return this.rows()!.filter((r) => r.state === 'WaitingForVendor').length;
  }
}
