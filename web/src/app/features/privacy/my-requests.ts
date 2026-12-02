import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { saveFile } from '../../core/save-file';
import { Dialog } from '../../ui/dialog';

interface Row {
  key: string;
  type: string;
  typeName: string;
  state: string;
  label: string;
  receivedAt: string;
  dueAt: string;
  closedAt: string | null;
  answer: string | null;
  mayWithdraw: boolean;
}

/** Copies and requests about the person's own data (PRV-01). */
@Component({
  selector: 'vms-my-requests',
  imports: [DatePipe, Dialog, ReactiveFormsModule],
  template: `
    <section class="panel card" aria-labelledby="copy">
      <h2 id="copy">A copy of your data</h2>
      <p>
        One file with everything VMS holds about you, also data that others wrote about you. You may
        be asked to confirm that it is you.
      </p>
      <div><button class="btn" type="button" (click)="copy()">Download my data</button></div>
    </section>
    <form
      class="panel card"
      aria-labelledby="ask"
      [formGroup]="form"
      (submit)="send($event)"
      novalidate
    >
      <h2 id="ask">Ask for a change</h2>
      <p>
        You get an email with a link to follow the request. We answer within 30 days. A deletion
        closes your account. Contracts, bank details and invoices are kept as long as the law asks,
        and deleted then.
      </p>
      <fieldset aria-describedby="type-error">
        <legend>What do you want? *</legend>
        <div class="stack">
          @for (t of types; track t[0]) {
            <label class="pick"
              ><input
                type="radio"
                name="type"
                formControlName="type"
                [id]="'type-' + t[0]"
                [value]="t[0]"
              />{{ t[1] }}</label
            >
          }
        </div>
        <span class="error" id="type-error">{{ errors()['type'] }}</span>
      </fieldset>
      <div class="field">
        <label for="details">{{
          form.value.type === 'deletion' ? 'Anything we should know' : 'What should change? *'
        }}</label>
        <textarea
          id="details"
          rows="3"
          maxlength="4000"
          aria-describedby="details-error"
          [attr.aria-invalid]="errors()['details'] ? true : null"
          formControlName="details"
        ></textarea>
        <span class="error" id="details-error">{{ errors()['details'] }}</span>
      </div>
      <p class="error" role="alert">{{ problem() }}</p>
      <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
      <div><button class="btn primary" type="submit">Send the request</button></div>
    </form>
    @if (rows().length) {
      <section class="panel card" aria-labelledby="mine">
        <h2 id="mine">Your requests</h2>
        <ul>
          @for (r of rows(); track r.key) {
            <li>
              <strong>{{ r.key }} {{ r.typeName }}</strong
              >, {{ r.receivedAt | date: 'd MMMM y' }}
              <span class="tag">{{ r.label }}</span>
              @if (r.answer) {
                <br />Answer: {{ r.answer }}
              }
              @if (r.mayWithdraw) {
                <br /><button class="btn" type="button" (click)="asking.set(r.key)">
                  Withdraw<span class="visually-hidden"> {{ r.key }}</span>
                </button>
              }
            </li>
          }
        </ul>
      </section>
    }
    <vms-dialog
      dialogId="withdraw"
      heading="Withdraw the request?"
      [open]="!!asking()"
      (closed)="asking.set(null)"
    >
      <p>It stops here. You can ask again later.</p>
      <div class="row">
        <button class="btn primary" type="button" (click)="withdraw()">Withdraw it</button>
        <button class="btn" type="button" (click)="asking.set(null)">Cancel</button>
      </div>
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
    ul {
      margin: 0;
      padding-left: 18px;
    }
    li {
      overflow-wrap: anywhere;
      padding: 4px 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyRequests {
  private readonly api = inject(Api);
  protected readonly rows = signal<Row[]>([]);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly asking = signal<string | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly types = [
    ['correction', 'Correct my data'],
    ['restriction', 'Restrict or object to a use of my data'],
    ['deletion', 'Delete my data and close my account'],
  ];
  protected readonly form = new FormGroup({
    type: new FormControl('', { nonNullable: true }),
    details: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  protected async copy(): Promise<void> {
    this.problem.set('');
    try {
      saveFile(await this.api.file('privacy/my-data', {}), 'my-data.json');
      this.said.set('Your data was downloaded.');
      await this.load();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    this.problem.set('');
    this.said.set('');
    const v = this.form.getRawValue();
    if (!v.type) {
      this.fail('type', say('choose'), 'type-correction');
    } else if (v.type !== 'deletion' && v.details.trim().length < 3) {
      this.fail('details', say('request-text'), 'details');
    } else {
      try {
        const { key } = await this.api.post<{ key: string }>('privacy/my-requests', v);
        this.form.reset();
        await this.load();
        this.said.set(`Your request ${key} was sent. The email has a link to follow it.`);
      } catch (error) {
        this.problem.set(say(codeOf(error)));
      }
    }
  }

  protected async withdraw(): Promise<void> {
    const key = this.asking()!;
    this.asking.set(null);
    try {
      await this.api.post(`privacy/my-requests/${key}/withdraw`);
      await this.load();
      this.said.set(`${key} was withdrawn.`);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private fail(field: string, text: string, focus: string): void {
    this.errors.set({ [field]: text });
    document.getElementById(focus)?.focus();
  }

  private async load(): Promise<void> {
    try {
      this.rows.set(await this.api.get<Row[]>('privacy/my-requests'));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
