import { DatePipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { TextField } from '../../ui/text-field';

interface Account {
  id: string;
  state: string;
  currencyCode: string;
  requestedAt: string;
  number: string;
  bankName: string | null;
  reason: string | null;
}

interface View {
  asked: boolean;
  fields: string[];
  currencies: { code: string; name: string }[];
  accounts: Account[];
}

const FIELDS: Readonly<Record<string, { label: string; hint: string; optional?: true }>> = {
  holder: { label: 'Account holder', hint: 'As the bank knows the name' },
  bankName: { label: 'Bank', hint: '' },
  account: { label: 'Account number', hint: '' },
  ifsc: { label: 'IFSC', hint: '11 characters, like HDFC0001234' },
  aba: { label: 'ABA number', hint: '9 digits' },
  sortCode: { label: 'Sort code', hint: '6 digits' },
  iban: { label: 'IBAN', hint: 'Leave it empty when your bank has no IBAN', optional: true },
  swift: { label: 'SWIFT/BIC', hint: '8 or 11 characters' },
  routing: { label: 'Routing number', hint: 'Only if your bank uses one', optional: true },
};

const STATES: Readonly<Record<string, string>> = {
  Waiting: 'Finance checks it',
  Active: 'In use',
  Rejected: 'Not confirmed',
  Replaced: 'Replaced',
};

@Component({
  selector: 'vms-bank',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, TextField],
  template: `
    <h1 id="title" tabindex="-1">Bank details</h1>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" [errors]="summary()" />
    @if (view(); as v) {
      @if (v.accounts.length) {
        <section class="panel card" aria-labelledby="known">
          <h2 id="known">Your accounts</h2>
          <div class="scroll" tabindex="0" role="region" aria-labelledby="known">
            <table class="table">
              <thead>
                <tr>
                  <th scope="col">Account</th>
                  <th scope="col">Bank</th>
                  <th scope="col">Currency</th>
                  <th scope="col">Entered on</th>
                  <th scope="col">Status</th>
                </tr>
              </thead>
              <tbody>
                @for (a of v.accounts; track a.id) {
                  <tr>
                    <th scope="row">{{ a.number }}</th>
                    <td>{{ a.bankName }}</td>
                    <td>{{ a.currencyCode }}</td>
                    <td>{{ a.requestedAt | date: 'dd-MMM-y' }}</td>
                    <td>
                      <span
                        class="tag"
                        [class.good]="a.state === 'Active'"
                        [class.warn]="a.state === 'Waiting'"
                        [class.bad]="a.state === 'Rejected'"
                        >{{ states[a.state] }}</span
                      >
                      @if (a.reason) {
                        <br />Reason: {{ a.reason }}
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
      @if (v.asked) {
        <form class="panel card" aria-labelledby="new" (submit)="save($event)" novalidate>
          <h2 id="new">
            {{ v.accounts.length ? 'Change the bank details' : 'Your bank details' }}
          </h2>
          <p>
            They are encrypted, and screens show the last four characters only. Finance checks them
            before they are used. Until then the account in use stays. You may be asked to confirm
            that it is you.
          </p>
          <div class="grid">
            @for (field of shown(); track field) {
              <vms-text-field
                [fieldId]="field"
                [label]="fields[field].label + (fields[field].optional ? ' (optional)' : ' *')"
                [hint]="fields[field].hint"
                [optional]="!!fields[field].optional"
                [autocomplete]="field === 'holder' ? 'name' : 'off'"
                [control]="controls[field]"
                [error]="errors()[field] ?? ''"
              />
            }
            <div class="field">
              <label for="currency">Currency *</label>
              <select
                id="currency"
                aria-required="true"
                aria-describedby="currency-error"
                [attr.aria-invalid]="errors()['currency'] ? true : null"
                [formControl]="currency"
              >
                <option value="">Choose</option>
                @for (c of v.currencies; track c.code) {
                  <option [value]="c.code">{{ c.name }} ({{ c.code }})</option>
                }
              </select>
              <span class="error" id="currency-error">{{ errors()['currency'] }}</span>
            </div>
          </div>
          <div>
            <button class="btn primary" type="submit" [attr.aria-disabled]="busy()">
              Send to Finance
            </button>
          </div>
        </form>
      } @else {
        <p>We do not need your bank details at the moment.</p>
      }
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(240px, 100%), 1fr));
      gap: 8px 12px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Bank {
  private readonly http = inject(HttpClient);
  protected readonly view = signal<View | null>(null);
  protected readonly fields = FIELDS;
  protected readonly states = STATES;
  protected readonly controls = Object.fromEntries(
    Object.keys(FIELDS).map((f) => [f, new FormControl('', { nonNullable: true })]),
  );
  protected readonly currency = new FormControl('', { nonNullable: true });
  protected readonly shown = computed(() => ['holder', 'bankName', ...(this.view()?.fields ?? [])]);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly summary = computed(() =>
    [...this.shown(), 'currency']
      .filter((f) => this.errors()[f])
      .map((f) => ({ id: f, label: `${FIELDS[f]?.label ?? 'Currency'}: ${this.errors()[f]}` })),
  );
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load();
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.errors.set({});
    this.problem.set('');
    this.said.set('');
    try {
      const values = Object.fromEntries(this.shown().map((f) => [f, this.controls[f].value]));
      await firstValueFrom(
        this.http.post('/api/bank', { ...values, currency: this.currency.value }),
      );
      for (const control of Object.values(this.controls)) {
        control.setValue('');
      }
      await this.load();
      this.said.set('Your bank details were sent to Finance.');
      document.getElementById('title')?.focus();
    } catch (error) {
      const found =
        error instanceof HttpErrorResponse
          ? (error.error as { errors?: Record<string, string[]> } | null)?.errors
          : undefined;
      if (found) {
        this.errors.set(Object.fromEntries(Object.entries(found).map(([k, v]) => [k, say(v[0])])));
      } else if (codeOf(error) !== 'prove-again') {
        this.problem.set(say(codeOf(error)));
      }
    } finally {
      this.busy.set(false);
    }
  }

  private async load(): Promise<void> {
    try {
      this.view.set(await firstValueFrom(this.http.get<View>('/api/bank')));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
