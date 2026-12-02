import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { dueText } from '../applications/applications-api';

interface Page {
  total: number;
  pages: number;
  now: string;
  mayPrepare: boolean;
  invoices: {
    key: string;
    vendor: string;
    customer: string;
    service: string;
    from: string;
    to: string;
    state: string;
    label: string;
    due: string | null;
    payBy: string | null;
    total: number | null;
    currencyCode: string | null;
  }[];
}

@Component({
  selector: 'vms-invoices',
  imports: [DatePipe, DecimalPipe, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <h1 id="title" tabindex="-1">Invoices</h1>
    <p>Nothing is approved automatically. If a date passes, the BU Head is told.</p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="filter">
      <h2 id="filter" class="visually-hidden">Filter</h2>
      <form class="filters" role="search" [formGroup]="form" (submit)="find($event)">
        <div class="field">
          <label for="text">Key, vendor or customer</label>
          <input id="text" type="search" autocomplete="off" formControlName="text" />
        </div>
        <div class="field">
          <label for="state">Status</label>
          <select id="state" formControlName="state">
            <option value="">Any status</option>
            <option value="PmReview">Waits for the Project Manager</option>
            <option value="VendorReview">Waits for the vendor</option>
            <option value="FinanceReview">Waits for Finance</option>
            <option value="Approved">Approved, to be paid</option>
            <option value="Paid">Paid</option>
          </select>
        </div>
        <div class="row">
          <button class="btn" type="submit">Show</button>
        </div>
      </form>
    </section>
    @if (data(); as d) {
      @if (d.mayPrepare) {
        <section class="panel card" aria-labelledby="prepare">
          <h2 id="prepare">Prepare invoices</h2>
          <p>
            VMS prepares the invoices when a month or half month is over. You can also do it now.
          </p>
          <div class="row">
            <button class="btn" type="button" (click)="prepare(false)">
              Prepare for periods that are over
            </button>
            <button class="btn" type="button" (click)="prepare(true)">
              Prepare also for the running period
            </button>
          </div>
        </section>
      }
      <section class="panel card" aria-labelledby="found">
        <h2 id="found" tabindex="-1">{{ d.total }} {{ d.total === 1 ? 'invoice' : 'invoices' }}</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Key</th>
                <th scope="col">Vendor</th>
                <th scope="col">Customer</th>
                <th scope="col">Service</th>
                <th scope="col">Period</th>
                <th scope="col">Status</th>
                <th scope="col">Due</th>
                <th scope="col" class="num">Amount</th>
              </tr>
            </thead>
            <tbody>
              @for (i of d.invoices; track i.key) {
                <tr>
                  <th scope="row">
                    <a [routerLink]="['/invoices', i.key]">{{ i.key }}</a>
                  </th>
                  <td>{{ i.vendor }}</td>
                  <td>{{ i.customer }}</td>
                  <td>{{ i.service }}</td>
                  <td>{{ i.from | date: 'dd-MMM-y' }} to {{ i.to | date: 'dd-MMM-y' }}</td>
                  <td>
                    <span class="tag" [class.good]="i.state === 'Paid'">{{ i.label }}</span>
                  </td>
                  <td>
                    {{ i.payBy && i.state === 'Approved' ? 'Pay by ' : ''
                    }}{{ (i.state === 'Approved' ? i.payBy : i.due) | date: 'dd-MMM-y' }}
                    @if (late(i.due, d.now); as text) {
                      <span class="tag bad">{{ text }}</span>
                    }
                  </td>
                  <td class="num">
                    {{ i.total | number: '1.2-2' }}
                    {{ i.total === null ? 'No rate' : i.currencyCode }}
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        @if (d.pages > 1) {
          <nav class="row" aria-label="Pages">
            <button
              class="btn"
              type="button"
              [attr.aria-disabled]="page() === 0"
              (click)="go(page() - 1)"
            >
              Previous
            </button>
            <span>Page {{ page() + 1 }} of {{ d.pages }}</span>
            <button
              class="btn"
              type="button"
              [attr.aria-disabled]="page() + 1 >= d.pages"
              (click)="go(page() + 1)"
            >
              Next
            </button>
          </nav>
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
export class InvoiceList {
  private readonly api = inject(Api);
  protected readonly data = signal<Page | null>(null);
  protected readonly page = signal(0);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly late = dueText;
  protected readonly form = new FormGroup({
    text: new FormControl('', { nonNullable: true }),
    state: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  protected async find(event: Event): Promise<void> {
    event.preventDefault();
    this.page.set(0);
    await this.load();
    setTimeout(() => document.getElementById('found')?.focus());
  }

  protected async go(page: number): Promise<void> {
    if (page < 0 || page >= (this.data()?.pages ?? 1)) {
      return;
    }
    this.page.set(page);
    await this.load();
    setTimeout(() => document.getElementById('found')?.focus());
  }

  protected async prepare(running: boolean): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      const { made } = await this.api.post<{ made: number }>('invoices/prepare', { running });
      await this.load();
      this.said.set(
        made === 0
          ? 'There was nothing to prepare.'
          : `${made} ${made === 1 ? 'invoice was' : 'invoices were'} prepared.`,
      );
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    this.problem.set('');
    const v = this.form.getRawValue();
    try {
      this.data.set(
        await this.api.post<Page>('invoices/search', {
          text: v.text || null,
          state: v.state || null,
          page: this.page(),
        }),
      );
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
