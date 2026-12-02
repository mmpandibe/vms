import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { CONTEST_STATES, PerformanceApi } from './performance-api';

interface Row {
  key: string;
  vendor: string;
  service: string;
  kind: string;
  level: number | null;
  state: string;
  createdAt: string;
}

@Component({
  selector: 'vms-contests',
  imports: [DatePipe, ErrorSummary, RouterLink],
  template: `
    <p><a routerLink="/performance">Vendor performance</a></p>
    <h1 id="title" tabindex="-1">Contested results</h1>
    <vms-error-summary [message]="problem()" />
    @if (rows(); as list) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found">{{ list.length }} {{ list.length === 1 ? 'result' : 'results' }}</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Key</th>
                <th scope="col">Vendor</th>
                <th scope="col">Service</th>
                <th scope="col">What</th>
                <th scope="col">Status</th>
                <th scope="col">Sent</th>
              </tr>
            </thead>
            <tbody>
              @for (r of list; track r.key) {
                <tr>
                  <th scope="row">
                    <a [routerLink]="['/performance/contests', r.key]">{{ r.key }}</a>
                  </th>
                  <td>{{ r.vendor }}</td>
                  <td>{{ r.service }}</td>
                  <td>{{ r.kind === 'score' ? 'Score of level ' + r.level : 'Ratings' }}</td>
                  <td>
                    <span class="tag" [class.warn]="r.state === 'Open'">{{ states[r.state] }}</span>
                  </td>
                  <td>{{ r.createdAt | date: 'dd-MMM-y' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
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
    h3 {
      margin: 4px 0 0;
      font-size: var(--text);
    }
    th a,
    li a,
    dd a {
      display: inline-block;
      min-width: 24px;
      min-height: 24px;
    }
    td .btn {
      white-space: nowrap;
    }
    ul {
      margin: 0;
      padding-left: 18px;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(190px, 100%), 1fr));
      gap: 8px 12px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Contests {
  protected readonly rows = signal<Row[] | null>(null);
  protected readonly problem = signal('');
  protected readonly states = CONTEST_STATES;

  constructor() {
    inject(PerformanceApi)
      .get<Row[]>('performance/contests')
      .then(
        (rows) => this.rows.set(rows),
        (error: unknown) => this.problem.set(say(codeOf(error))),
      );
  }
}
