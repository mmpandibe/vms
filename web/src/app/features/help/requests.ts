import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';

interface Row {
  key: string;
  category: string;
  state: string;
  label: string;
  createdAt: string;
  by: string | null;
}

@Component({
  selector: 'vms-help-requests',
  imports: [DatePipe, ErrorSummary, RouterLink],
  template: `
    <h1 id="title" tabindex="-1">{{ own ? 'My help requests' : 'Help requests' }}</h1>
    @if (own) {
      <div><a class="btn primary" routerLink="/help">New help request</a></div>
    }
    <vms-error-summary [message]="problem()" />
    @if (rows(); as list) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found">{{ list.length }} {{ list.length === 1 ? 'request' : 'requests' }}</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Key</th>
                <th scope="col">About</th>
                @if (!own) {
                  <th scope="col">Vendor</th>
                }
                <th scope="col">Status</th>
                <th scope="col">Sent</th>
              </tr>
            </thead>
            <tbody>
              @for (r of list; track r.key) {
                <tr>
                  <th scope="row">
                    <a [routerLink]="[own ? '/my-help' : '/help/requests', r.key]">{{ r.key }}</a>
                  </th>
                  <td>{{ r.category }}</td>
                  @if (!own) {
                    <td>{{ r.by }}</td>
                  }
                  <td>
                    <span class="tag" [class.warn]="r.state === (own ? 'Answered' : 'Open')">{{
                      r.label
                    }}</span>
                  </td>
                  <td>{{ r.createdAt | date: 'dd-MMM-y, HH:mm' }}</td>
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
    .num {
      text-align: right;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HelpRequests {
  protected readonly own = inject(ActivatedRoute).snapshot.routeConfig?.path === 'my-help';
  protected readonly rows = signal<Row[] | null>(null);
  protected readonly problem = signal('');

  constructor() {
    inject(Api)
      .get<Row[]>(this.own ? 'my-help' : 'help/requests')
      .then(
        (rows) => this.rows.set(rows),
        (error: unknown) => this.problem.set(say(codeOf(error))),
      );
  }
}
