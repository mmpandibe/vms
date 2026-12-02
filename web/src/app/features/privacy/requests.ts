import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { dueText } from '../applications/applications-api';

interface View {
  now: string;
  kpis: { name: string; value: number | null; unit: string }[];
  requests: {
    key: string;
    typeName: string;
    state: string;
    label: string;
    receivedAt: string;
    dueAt: string;
    closedAt: string | null;
  }[];
}

@Component({
  selector: 'vms-privacy-requests',
  imports: [DatePipe, ErrorSummary, RouterLink],
  template: `
    <div class="row between">
      <h1 id="title" tabindex="-1">Privacy requests</h1>
      <a class="btn" routerLink="/privacy/retention">Retention rules</a>
    </div>
    <p>
      HR answers and approves. A Technology Admin checks every deletion. Copies are ready at once
      and not listed.
    </p>
    <vms-error-summary [message]="problem()" />
    @if (data(); as d) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found">
          {{ d.requests.length }} {{ d.requests.length === 1 ? 'request' : 'requests' }}
        </h2>
        @if (d.requests.length) {
          <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
            <table class="table">
              <thead>
                <tr>
                  <th scope="col">Key</th>
                  <th scope="col">Type</th>
                  <th scope="col">Status</th>
                  <th scope="col">Received</th>
                  <th scope="col">Due</th>
                </tr>
              </thead>
              <tbody>
                @for (r of d.requests; track r.key) {
                  <tr>
                    <th scope="row">
                      <a [routerLink]="['/privacy/requests', r.key]">{{ r.key }}</a>
                    </th>
                    <td>{{ r.typeName }}</td>
                    <td>
                      <span
                        class="tag"
                        [class.warn]="r.state === 'Open' || r.state === 'Verifying'"
                        >{{ r.label }}</span
                      >
                    </td>
                    <td>{{ r.receivedAt | date: 'dd-MMM-y' }}</td>
                    <td>
                      {{ r.dueAt | date: 'dd-MMM-y' }}
                      @if (!r.closedAt && late(r.dueAt, d.now); as text) {
                        <span class="tag bad">{{ text }}</span>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </section>
      <section class="panel card" aria-labelledby="kpis">
        <h2 id="kpis">Deletion KPIs</h2>
        <dl class="facts">
          @for (k of d.kpis; track k.name) {
            <dt>{{ k.name }}</dt>
            <dd>{{ k.value === null ? 'No data yet' : k.value + ' ' + k.unit }}</dd>
          }
        </dl>
      </section>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .error:empty {
      display: none;
    }
    textarea {
      width: 100%;
    }
    p,
    dd,
    li {
      overflow-wrap: anywhere;
    }
    th a,
    li a,
    dd a,
    p a {
      display: inline-block;
      min-width: 24px;
      min-height: 24px;
    }
    td .btn {
      white-space: nowrap;
    }
    ul,
    ol {
      margin: 0;
      padding-left: 18px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PrivacyRequests {
  protected readonly data = signal<View | null>(null);
  protected readonly problem = signal('');
  protected readonly late = dueText;

  constructor() {
    inject(Api)
      .get<View>('privacy/requests')
      .then(
        (d) => this.data.set(d),
        (error: unknown) => this.problem.set(say(codeOf(error))),
      );
  }
}
