import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';

interface Row {
  key: string;
  customer: string;
  service: string;
  from: string;
  to: string;
  state: string;
  label: string;
  payBy: string | null;
  total: number | null;
  currencyCode: string | null;
}

@Component({
  selector: 'vms-my-invoices',
  imports: [DatePipe, DecimalPipe, ErrorSummary, RouterLink],
  template: `
    <h1 id="title" tabindex="-1">My invoices</h1>
    <p>
      VMS prepares your invoices from your completed jobs. Check them, and accept or reject them.
    </p>
    <vms-error-summary [message]="problem()" />
    @if (rows(); as list) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found">{{ list.length }} {{ list.length === 1 ? 'invoice' : 'invoices' }}</h2>
        @if (list.length) {
          <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
            <table class="table">
              <thead>
                <tr>
                  <th scope="col">Key</th>
                  <th scope="col">Customer</th>
                  <th scope="col">Service</th>
                  <th scope="col">Period</th>
                  <th scope="col">Status</th>
                  <th scope="col">Payment expected by</th>
                  <th scope="col" class="num">Amount</th>
                </tr>
              </thead>
              <tbody>
                @for (i of list; track i.key) {
                  <tr>
                    <th scope="row">
                      <a [routerLink]="['/my-invoices', i.key]">{{ i.key }}</a>
                    </th>
                    <td>{{ i.customer }}</td>
                    <td>{{ i.service }}</td>
                    <td>{{ i.from | date: 'dd-MMM-y' }} to {{ i.to | date: 'dd-MMM-y' }}</td>
                    <td>
                      <span
                        class="tag"
                        [class.warn]="i.state === 'VendorReview'"
                        [class.good]="i.state === 'Paid'"
                        >{{ i.state === 'VendorReview' ? 'Waits for you' : i.label }}</span
                      >
                    </td>
                    <td>{{ i.payBy | date: 'dd-MMM-y' }}</td>
                    <td class="num">{{ i.total | number: '1.2-2' }} {{ i.currencyCode }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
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
export class MyInvoices {
  protected readonly rows = signal<Row[] | null>(null);
  protected readonly problem = signal('');

  constructor() {
    inject(Api)
      .get<Row[]>('my-invoices')
      .then(
        (rows) => this.rows.set(rows),
        (error: unknown) => this.problem.set(say(codeOf(error))),
      );
  }
}
