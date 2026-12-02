import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';
import { Item } from '../jobs/jobs-api';

interface Line {
  id: string;
  job: string | null;
  article: string | null;
  title: string | null;
  agreedUnits: number;
  sentUnits: number;
  units: number;
  amount: number | null;
}

interface View {
  key: string;
  vendor: string;
  customer: string;
  service: string;
  from: string;
  to: string;
  unitName: string;
  state: string;
  label: string;
  due: string | null;
  payBy: string | null;
  currencyCode: string | null;
  paymentTerm: string | null;
  rateSource: string | null;
  rate: number | null;
  total: number | null;
  seesAmounts: boolean;
  lines: Line[];
  activity: { step: string; at: string; by: string; reason: string | null }[];
  payment: { paidOn: string; reference: string | null } | null;
  currencies: Item[];
  paymentTerms: Item[];
  may: {
    check: boolean;
    rate: boolean;
    finance: boolean;
    pay: boolean;
    ownApproval: boolean;
    answer: boolean;
  };
  ai: { state: string | null; items: string | null } | null;
  version: string;
}

/** One invoice, for staff and for the vendor. */
@Component({
  selector: 'vms-invoice',
  imports: [DatePipe, DecimalPipe, Dialog, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <p>
      <a [routerLink]="own ? '/my-invoices' : '/invoices'">{{
        own ? 'My invoices' : 'Invoices'
      }}</a>
    </p>
    @if (missing()) {
      <h1>Invoice not found</h1>
      <p>It does not exist, or it is not yours to see.</p>
    }
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      <div class="row">
        <h1 id="title" tabindex="-1">{{ v.key }} {{ v.customer }}: {{ v.service }}</h1>
        <span class="tag" [class.good]="v.state === 'Paid'">{{
          own && v.state === 'VendorReview' ? 'Waits for you' : v.label
        }}</span>
      </div>
      <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
      <section class="panel card" aria-labelledby="facts">
        <h2 id="facts">Details</h2>
        <dl class="facts">
          <dt>Vendor</dt>
          <dd>{{ v.vendor }}</dd>
          <dt>Period</dt>
          <dd>{{ v.from | date: 'dd-MMM-y' }} to {{ v.to | date: 'dd-MMM-y' }}</dd>
          @if (v.due) {
            <dt>Due</dt>
            <dd>{{ v.due | date: 'dd-MMM-y' }}</dd>
          }
          @if (v.seesAmounts) {
            <dt>Rate</dt>
            <dd>
              @if (v.rate !== null) {
                {{ v.rate }} {{ v.currencyCode }}, counted in {{ v.unitName }},
                {{ v.rateSource === 'sow' ? 'from the signed SOW' : 'entered by the BU Head' }}
              } @else {
                Missing. No signed SOW has a rate in {{ v.unitName }}.
              }
            </dd>
            @if (v.paymentTerm) {
              <dt>Payment term</dt>
              <dd>{{ v.paymentTerm }}</dd>
            }
          }
          @if (v.payBy) {
            <dt>Pay by</dt>
            <dd>{{ v.payBy | date: 'dd-MMM-y' }}</dd>
          }
          @if (v.payment; as p) {
            <dt>Paid on</dt>
            <dd>
              {{ p.paidOn | date: 'dd-MMM-y' }}{{ p.reference ? ', reference ' + p.reference : '' }}
            </dd>
          }
        </dl>
      </section>
      <section class="panel card" aria-labelledby="lines">
        <h2 id="lines">Files</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="lines">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">File</th>
                <th scope="col">Title</th>
                <th scope="col" class="num">Agreed</th>
                <th scope="col" class="num">Sent</th>
                <th scope="col" class="num">Billed, {{ v.unitName }}</th>
                @if (v.seesAmounts) {
                  <th scope="col" class="num">Amount</th>
                }
                @if (v.may.check) {
                  <th scope="col"><span class="visually-hidden">Correct</span></th>
                }
              </tr>
            </thead>
            <tbody>
              @for (l of v.lines; track l.id) {
                <tr>
                  <th scope="row">
                    @if (!own && l.job) {
                      <a [routerLink]="['/jobs', l.job]">{{ l.article }}</a>
                    } @else {
                      {{ l.article }}
                    }
                  </th>
                  <td>{{ l.title }}</td>
                  <td class="num">{{ l.agreedUnits }}</td>
                  <td class="num">{{ l.sentUnits }}</td>
                  <td class="num">{{ l.units }}</td>
                  @if (v.seesAmounts) {
                    <td class="num">{{ l.amount | number: '1.2-2' }}</td>
                  }
                  @if (v.may.check) {
                    <td>
                      <button class="btn" type="button" (click)="correct(l)">
                        Correct<span class="visually-hidden"> {{ l.article }}</span>
                      </button>
                    </td>
                  }
                </tr>
              }
            </tbody>
            @if (v.total !== null) {
              <tfoot>
                <tr>
                  <th scope="row" colspan="5">Total, without taxes</th>
                  <td class="num">
                    <strong>{{ v.total | number: '1.2-2' }} {{ v.currencyCode }}</strong>
                  </td>
                  @if (v.may.check) {
                    <td></td>
                  }
                </tr>
              </tfoot>
            }
          </table>
        </div>
        @if (v.ai; as ai) {
          <div class="ai" id="ai" tabindex="-1">
            @switch (ai.state) {
              @case ('Requested') {
                <p role="status">AI is working on it.</p>
                <progress aria-label="Suggestion"></progress>
              }
              @case ('Ready') {
                <p>
                  <strong>AI suggestion:</strong> {{ ai.items }}
                  <span class="small muted">You decide. Only amounts were sent, no names.</span>
                </p>
                <div class="row">
                  <button class="btn" type="button" (click)="judge(true)">Useful</button>
                  <button class="btn" type="button" (click)="judge(false)">Not useful</button>
                </div>
              }
              @default {
                <div class="row">
                  <button class="btn" type="button" (click)="ask()">
                    {{ ai.state ? 'Ask AI again' : 'Ask AI what to check' }}
                  </button>
                  @if (ai.state === 'Failed') {
                    <span>AI is not available, please continue manually.</span>
                  }
                </div>
              }
            }
          </div>
        }
      </section>
      @if (v.may.rate) {
        <form
          class="panel card"
          aria-labelledby="rate-title"
          [formGroup]="rateForm"
          (submit)="saveRate($event)"
          novalidate
        >
          <h2 id="rate-title">Rate of this invoice</h2>
          <div class="grid">
            <div class="field">
              <label for="rate">Rate for one unit *</label>
              <input
                id="rate"
                type="number"
                inputmode="decimal"
                min="0"
                step="0.0001"
                formControlName="rate"
              />
            </div>
            <div class="field">
              <label for="currency">Currency *</label>
              <select id="currency" formControlName="currency">
                <option value="">Choose</option>
                @for (c of v.currencies; track c.code) {
                  <option [value]="c.code">{{ c.name }}</option>
                }
              </select>
            </div>
            <div class="field">
              <label for="term">Payment term *</label>
              <select id="term" formControlName="paymentTerm">
                <option value="">Choose</option>
                @for (c of v.paymentTerms; track c.code) {
                  <option [value]="c.code">{{ c.name }}</option>
                }
              </select>
            </div>
            <div class="field">
              <label for="rate-reason">Reason *</label>
              <input
                id="rate-reason"
                maxlength="1000"
                autocomplete="off"
                formControlName="reason"
              />
            </div>
          </div>
          <p class="error" role="alert">{{ errors()['rate'] }}</p>
          <div><button class="btn" type="submit">Save the rate</button></div>
        </form>
      }
      @if (v.may.check) {
        <section class="panel card" aria-labelledby="approve-title">
          <h2 id="approve-title">Approval</h2>
          <p>After your approval the vendor checks the invoice.</p>
          <div>
            <button class="btn primary" type="button" (click)="approve()">
              Approve {{ v.key }}
            </button>
          </div>
        </section>
      }
      @if (v.may.answer || v.may.finance) {
        <form
          class="panel card"
          aria-labelledby="decide-title"
          (submit)="decide($event)"
          novalidate
        >
          <h2 id="decide-title">Your decision</h2>
          <fieldset aria-describedby="accept-error">
            <legend>Decision *</legend>
            <div class="row">
              <label class="pick"
                ><input
                  id="accept"
                  type="radio"
                  name="accept"
                  [checked]="accept() === true"
                  (change)="accept.set(true)"
                />{{ own ? 'Accept the invoice' : 'Approve for payment' }}</label
              >
              <label class="pick"
                ><input
                  type="radio"
                  name="accept"
                  [checked]="accept() === false"
                  (change)="accept.set(false)"
                />{{ own ? 'Reject it' : 'Return it to the Project Manager' }}</label
              >
            </div>
            <span class="error" id="accept-error">{{ errors()['accept'] }}</span>
          </fieldset>
          @if (accept() === false) {
            <div class="field">
              <label for="reason">Reason *</label>
              <textarea
                id="reason"
                rows="3"
                maxlength="1000"
                aria-required="true"
                aria-describedby="reason-error"
                [attr.aria-invalid]="errors()['reason'] ? true : null"
                [formControl]="reason"
              ></textarea>
              <span class="error" id="reason-error">{{ errors()['reason'] }}</span>
            </div>
          }
          <div><button class="btn primary" type="submit">Save the decision</button></div>
        </form>
      }
      @if (v.may.ownApproval) {
        <p class="note">You approved this invoice. Another person in Finance marks it as paid.</p>
      }
      @if (v.may.pay) {
        <form class="panel card" aria-labelledby="pay-title" (submit)="pay($event)" novalidate>
          <h2 id="pay-title">Payment</h2>
          <p>
            Pay outside VMS first. Bank details are in the payee file of Contracts and bank details.
          </p>
          <div class="grid">
            <div class="field">
              <label for="paid-on">Paid on *</label>
              <input
                id="paid-on"
                type="date"
                aria-describedby="paid-error"
                [formControl]="paidOn"
              />
            </div>
            <div class="field">
              <label for="reference">Payment reference, which the vendor sees</label>
              <input id="reference" maxlength="100" autocomplete="off" [formControl]="reference" />
            </div>
          </div>
          <span class="error" id="paid-error">{{ errors()['paid'] }}</span>
          <div><button class="btn primary" type="submit">Mark as paid</button></div>
        </form>
      }
      <section class="panel card" aria-labelledby="activity">
        <h2 id="activity">Activity</h2>
        <ul>
          @for (a of v.activity; track $index) {
            <li>
              <strong>{{ a.step }}</strong>
              <span class="small muted"> {{ a.at | date: 'dd-MMM-y, HH:mm' }}, {{ a.by }}</span>
              @if (a.reason) {
                <br />{{ a.reason }}
              }
            </li>
          }
        </ul>
      </section>
      <div><button class="btn" type="button" (click)="print()">Print</button></div>
    }
    <vms-dialog
      dialogId="correct"
      heading="Correct the billed amount"
      [open]="!!editing()"
      (closed)="editing.set(null)"
    >
      <form class="stack" (submit)="saveUnits($event)" novalidate>
        <div class="field">
          <label for="units">Billed amount of {{ editing()?.article }} *</label>
          <input
            id="units"
            type="number"
            inputmode="decimal"
            min="0"
            step="0.01"
            aria-describedby="units-error"
            [formControl]="units"
          />
          <span class="error" id="units-error">{{ errors()['units'] }}</span>
        </div>
        <div class="field">
          <label for="units-reason">Reason, which the vendor sees *</label>
          <input
            id="units-reason"
            maxlength="1000"
            autocomplete="off"
            aria-describedby="units-reason-error"
            [formControl]="why"
          />
          <span class="error" id="units-reason-error">{{ errors()['why'] }}</span>
        </div>
        <div class="row">
          <button class="btn primary" type="submit">Save the amount</button>
          <button class="btn" type="button" (click)="editing.set(null)">Cancel</button>
        </div>
      </form>
    </vms-dialog>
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
    tfoot th {
      text-align: left;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InvoiceView {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  protected readonly own = this.route.snapshot.routeConfig?.path?.startsWith('my-') ?? false;
  private readonly url =
    (this.own ? 'my-invoices/' : 'invoices/') +
    encodeURIComponent(this.route.snapshot.paramMap.get('key')!);
  protected readonly view = signal<View | null>(null);
  protected readonly missing = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly accept = signal<boolean | null>(null);
  protected readonly editing = signal<Line | null>(null);
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly units = new FormControl<number | null>(null);
  protected readonly why = new FormControl('', { nonNullable: true });
  protected readonly paidOn = new FormControl('', { nonNullable: true });
  protected readonly reference = new FormControl('', { nonNullable: true });
  protected readonly rateForm = new FormGroup({
    rate: new FormControl<number | null>(null),
    currency: new FormControl('', { nonNullable: true }),
    paymentTerm: new FormControl('', { nonNullable: true }),
    reason: new FormControl('', { nonNullable: true }),
  });
  private timer?: ReturnType<typeof setTimeout>;
  private gone = false;

  constructor() {
    void this.load();
    inject(DestroyRef).onDestroy(() => {
      this.gone = true;
      clearTimeout(this.timer);
    });
  }

  protected print(): void {
    window.print();
  }

  protected correct(line: Line): void {
    this.errors.set({});
    this.units.setValue(line.units);
    this.why.setValue('');
    this.editing.set(line);
  }

  protected async saveUnits(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const units = this.units.value;
    if (units === null || units < 0) {
      this.fail('units', say('invoice-units'), 'units');
    } else if (this.why.value.trim().length < 3) {
      this.fail('why', say('reason'), 'units-reason');
    } else {
      const line = this.editing()!.id;
      this.editing.set(null);
      await this.run('The amount was corrected.', (version) =>
        this.api.put(`${this.url}/lines/${line}`, { units, reason: this.why.value, version }),
      );
    }
  }

  protected async saveRate(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const r = this.rateForm.getRawValue();
    if (!r.rate || r.rate <= 0 || !r.currency || !r.paymentTerm) {
      this.fail(
        'rate',
        say('invoice-rate'),
        !r.rate || r.rate <= 0 ? 'rate' : !r.currency ? 'currency' : 'term',
      );
    } else if (r.reason.trim().length < 3) {
      this.fail('rate', say('reason'), 'rate-reason');
    } else {
      await this.run('The rate was saved.', (version) =>
        this.api.put(this.url + '/rate', { ...r, version }),
      );
    }
  }

  protected async approve(): Promise<void> {
    await this.run('The invoice was approved and the vendor was told.', (version) =>
      this.api.post(this.url + '/approve', { version }),
    );
  }

  protected async decide(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const accept = this.accept();
    if (accept === null) {
      this.fail('accept', say('choose'), 'accept');
    } else if (!accept && this.reason.value.trim().length < 3) {
      this.fail('reason', say('reason'), 'reason');
    } else {
      await this.run('Your decision was saved.', (version) =>
        this.api.post(this.url + (this.own ? '/answer' : '/finance'), {
          accept,
          reason: this.reason.value || null,
          version,
        }),
      );
    }
  }

  protected async pay(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    if (!this.paidOn.value) {
      this.fail('paid', say('invoice-paid-on'), 'paid-on');
      return;
    }
    await this.run('The invoice was marked as paid and the vendor was told.', (version) =>
      this.api.post(this.url + '/paid', {
        paidOn: this.paidOn.value,
        reference: this.reference.value || null,
        version,
      }),
    );
  }

  protected async ask(): Promise<void> {
    await this.quiet(() => this.api.post(this.url + '/ai'));
    setTimeout(() => document.getElementById('ai')?.focus());
  }

  protected async judge(useful: boolean): Promise<void> {
    await this.quiet(() => this.api.put(this.url + '/ai', { useful }));
    setTimeout(() => document.getElementById('ai')?.focus());
  }

  private fail(field: string, text: string, focus: string): void {
    this.errors.set({ [field]: text });
    document.getElementById(focus)?.focus();
  }

  private async quiet(work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    try {
      await work();
      await this.load();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async run(done: string, work: (version: string) => Promise<unknown>): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work(this.view()!.version);
      this.accept.set(null);
      this.reason.setValue('');
      await this.load();
      this.said.set(done);
      setTimeout(() => document.getElementById('title')?.focus());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
      if (codeOf(error) === 'changed-elsewhere') {
        await this.load();
      }
    }
  }

  private async load(): Promise<void> {
    clearTimeout(this.timer);
    try {
      const view = await this.api.get<View>(this.url);
      this.view.set(view);
      if (view.ai?.state === 'Requested' && !this.gone) {
        this.timer = setTimeout(() => void this.load(), 1500);
      }
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        this.missing.set(true);
      } else {
        this.problem.set(say(codeOf(error)));
      }
    }
  }
}
