import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  OnChanges,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ApplicationsApi, ContractView, LastStepView } from './applications-api';

const STATES: Readonly<Record<string, string>> = {
  None: 'No rate yet',
  Proposed: 'HR checks the rate',
  Sent: 'Waits for the vendor',
  Returned: 'Sent back',
  Signed: 'Signed',
  Cancelled: 'Cancelled',
};

/** Rate, MSA and SOW of an application, and what the last step still needs. */
@Component({
  selector: 'vms-contract-panel',
  imports: [DatePipe, ReactiveFormsModule],
  template: `
    @if (contract(); as c) {
      <section class="panel card" aria-labelledby="contract-title">
        <div class="row between">
          <h2 id="contract-title">Contract and rate</h2>
          <span
            class="tag"
            [class.good]="c.state === 'Signed'"
            [class.warn]="c.state === 'Proposed' || c.state === 'Sent'"
            [class.bad]="c.state === 'Returned'"
            >{{ states[c.state] }}</span
          >
        </div>
        <dl class="facts">
          @for (term of c.terms; track term.label) {
            <dt>{{ term.label }}</dt>
            <dd>{{ term.value }}</dd>
          }
          <dt>MSA</dt>
          <dd>
            {{
              c.msa === 'Signed' ? 'Signed' : c.msa === 'Sent' ? 'Waits for the vendor' : 'Not sent'
            }}
          </dd>
          @if (c.signedAt) {
            <dt>SOW signed on</dt>
            <dd>{{ c.signedAt | date: 'dd-MMM-y' }}</dd>
          }
        </dl>
        @if (c.hidden) {
          <p class="small muted">The rate is hidden for your role.</p>
        }
        @if (c.files.length) {
          <div class="row">
            @for (file of c.files; track file.kind) {
              <a
                class="btn"
                download
                [href]="'/api/applications/' + key() + '/files/' + file.kind"
                >{{ file.label }}</a
              >
            }
          </div>
        }
        @if (c.actions.includes('propose')) {
          <form class="stack" [formGroup]="form" (submit)="propose($event)" novalidate>
            <h3>{{ c.terms?.length ? 'Enter the rate again' : 'Enter the agreed rate' }}</h3>
            <div class="grid">
              <div class="field">
                <label for="rate">Rate *</label>
                <input
                  id="rate"
                  inputmode="decimal"
                  autocomplete="off"
                  aria-required="true"
                  aria-describedby="rate-error"
                  [attr.aria-invalid]="errors()['rate'] ? true : null"
                  formControlName="rate"
                />
                <span class="error" id="rate-error">{{ errors()['rate'] }}</span>
              </div>
              <div class="field">
                <label for="currency">Currency *</label>
                <select
                  id="currency"
                  aria-required="true"
                  aria-describedby="terms-error"
                  formControlName="currency"
                >
                  <option value="">Choose</option>
                  @for (item of c.currencies; track item.code) {
                    <option [value]="item.code">{{ item.name }} ({{ item.code }})</option>
                  }
                </select>
              </div>
              <div class="field">
                <label for="rate-unit">For each *</label>
                <select
                  id="rate-unit"
                  aria-required="true"
                  aria-describedby="terms-error"
                  formControlName="unit"
                >
                  <option value="">Choose</option>
                  @for (item of c.units; track item.code) {
                    <option [value]="item.code">{{ item.name }}</option>
                  }
                </select>
              </div>
              <div class="field">
                <label for="payment">Payment *</label>
                <select
                  id="payment"
                  aria-required="true"
                  aria-describedby="terms-error"
                  formControlName="paymentTerm"
                >
                  <option value="">Choose</option>
                  @for (item of c.paymentTerms; track item.code) {
                    <option [value]="item.code">{{ item.name }}</option>
                  }
                </select>
              </div>
              <div class="field">
                <label for="hours">Budget hours (optional, for staff)</label>
                <input
                  id="hours"
                  inputmode="decimal"
                  autocomplete="off"
                  aria-describedby="hours-error"
                  [attr.aria-invalid]="errors()['hours'] ? true : null"
                  formControlName="budgetHours"
                />
                <span class="error" id="hours-error">{{ errors()['hours'] }}</span>
              </div>
            </div>
            <span class="error" id="terms-error">{{ errors()['terms'] }}</span>
            <div><button class="btn primary" type="submit">Send to HR</button></div>
          </form>
        }
        @if (c.actions.includes('send')) {
          <div>
            <button class="btn primary" type="button" (click)="send()">
              Send MSA and SOW to the vendor
            </button>
          </div>
        }
        @if (c.actions.includes('return')) {
          <form class="stack" (submit)="back($event)" novalidate>
            <div class="field">
              <label for="back">{{
                c.state === 'Sent' ? 'Take it back, with a reason' : 'Send it back, with a reason'
              }}</label>
              <textarea
                id="back"
                rows="2"
                maxlength="1000"
                aria-describedby="back-error"
                [attr.aria-invalid]="errors()['back'] ? true : null"
                [formControl]="reason"
              ></textarea>
              <span class="error" id="back-error">{{ errors()['back'] }}</span>
            </div>
            <div><button class="btn" type="submit">To the BU Head</button></div>
          </form>
        }
        <p class="small muted">
          MSA means master service agreement, SOW means statement of work. The BU Head enters the
          rate, and HR as a second person sends it.
        </p>
      </section>
    }
    @if (last(); as s) {
      <section class="panel card" aria-labelledby="last-title">
        <h2 id="last-title">Bank details and capacity</h2>
        <dl class="facts">
          <dt>Bank details</dt>
          <dd>{{ !s.needsBank ? 'Not needed' : s.hasBank ? 'Given' : 'Not given yet' }}</dd>
          <dt>Capacity in a day</dt>
          <dd>
            {{ s.capacity ? s.capacity.perDay + ' ' + s.capacity.unitName : 'Not given yet' }}
          </dd>
        </dl>
        @if (s.maySetCapacity) {
          <form class="row ask" (submit)="capacity($event)" novalidate>
            <div class="field">
              <label for="per-day">Capacity in a day</label>
              <input
                id="per-day"
                inputmode="decimal"
                autocomplete="off"
                aria-describedby="capacity-error"
                [attr.aria-invalid]="errors()['capacity'] ? true : null"
                [formControl]="perDay"
              />
            </div>
            <div class="field">
              <label for="capacity-unit">Counted in</label>
              <select id="capacity-unit" [formControl]="unit">
                @for (item of s.units; track item.code) {
                  <option [value]="item.code">{{ item.name }}</option>
                }
              </select>
            </div>
            <button class="btn" type="submit">Save the capacity</button>
          </form>
          <span class="error" id="capacity-error">{{ errors()['capacity'] }}</span>
        }
      </section>
    }
    <p class="error" role="alert">{{ problem() }}</p>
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
    .ask {
      align-items: flex-end;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(170px, 100%), 1fr));
      gap: 8px 12px;
    }
    h3 {
      margin: 6px 0 0;
      font-size: var(--text);
    }
    textarea {
      width: 100%;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ContractPanel implements OnChanges {
  private readonly api = inject(ApplicationsApi);
  readonly key = input.required<string>();
  readonly contract = input.required<ContractView | null>();
  readonly last = input.required<LastStepView | null>();
  readonly changed = output<string>();
  protected readonly states = STATES;
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly form = new FormGroup({
    rate: new FormControl('', { nonNullable: true }),
    currency: new FormControl('', { nonNullable: true }),
    unit: new FormControl('', { nonNullable: true }),
    paymentTerm: new FormControl('', { nonNullable: true }),
    budgetHours: new FormControl('', { nonNullable: true }),
  });
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly perDay = new FormControl('', { nonNullable: true });
  protected readonly unit = new FormControl('', { nonNullable: true });

  ngOnChanges(): void {
    const last = this.last();
    if (!this.unit.value) {
      this.unit.setValue(last?.capacity?.unit ?? last?.units[0]?.code ?? '');
    }
  }

  protected async propose(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const value = this.form.getRawValue();
    const rate = number(value.rate);
    const hours = number(value.budgetHours);
    if (!(rate > 0)) {
      this.fail('rate', 'rate');
    } else if (!value.currency || !value.unit || !value.paymentTerm) {
      this.fail('terms', !value.currency ? 'currency' : !value.unit ? 'rate-unit' : 'payment');
    } else if (value.budgetHours && !(hours > 0)) {
      this.fail('hours', 'hours');
    } else {
      await this.step('The rate was sent to HR.', {
        action: 'propose',
        terms: { ...value, rate, budgetHours: value.budgetHours ? hours : null },
      });
    }
  }

  protected send(): Promise<void> {
    return this.step('The contract was sent to the vendor.', { action: 'send' });
  }

  protected async back(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    if (this.reason.value.trim().length < 3) {
      this.fail('back', 'back', 'reason');
      return;
    }
    await this.step('It went back to the BU Head.', {
      action: 'return',
      reason: this.reason.value,
    });
  }

  protected async capacity(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const perDay = number(this.perDay.value);
    if (!(perDay > 0)) {
      this.fail('capacity', 'per-day');
      return;
    }
    await this.run('The capacity was saved.', () =>
      this.api.put(`applications/${this.key()}/capacity`, { unit: this.unit.value, perDay }),
    );
  }

  private step(done: string, body: object): Promise<void> {
    return this.run(done, () =>
      this.api.post(`applications/${this.key()}/contract`, {
        ...body,
        termId: this.contract()!.termId,
      }),
    );
  }

  private fail(field: string, focus: string, code = field): void {
    this.errors.set({ [field]: say(code) });
    document.getElementById(focus)?.focus();
  }

  private async run(done: string, work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    try {
      await work();
      this.form.reset();
      this.reason.setValue('');
      this.perDay.setValue('');
      this.changed.emit(done);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}

const number = (text: string): number => Number(text.trim().replace(',', '.'));
