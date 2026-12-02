import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';

interface View {
  key: string;
  requestType: string;
  typeName: string;
  state: string;
  label: string;
  receivedAt: string;
  dueAt: string;
  requester: string;
  details: string | null;
  answer: string | null;
  steps: { step: string; doneAt: string; by: string | null }[];
  openJobs: number;
  openInvoices: number;
  data: { group: string; name: string; rows: number; kept: boolean }[];
  holds: { group: string; holdUntil: string }[];
  findings: { table: string; group: string; rows: number }[] | null;
  may: { answer: boolean; refuse: boolean; approve: boolean; partners: boolean; verify: boolean };
  version: string;
}

@Component({
  selector: 'vms-privacy-request',
  imports: [DatePipe, Dialog, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <p><a routerLink="/privacy/requests">Privacy requests</a></p>
    @if (missing()) {
      <h1>Request not found</h1>
    }
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      <div class="row">
        <h1 id="title" tabindex="-1">{{ v.key }} {{ v.typeName }}</h1>
        <span class="tag">{{ v.label }}</span>
      </div>
      <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
      <section class="panel card" aria-labelledby="facts">
        <h2 id="facts">Details</h2>
        <dl class="facts">
          <dt>From</dt>
          <dd>{{ v.requester }}, identity confirmed by a fresh sign-in</dd>
          <dt>Received</dt>
          <dd>{{ v.receivedAt | date: 'dd-MMM-y, HH:mm' }}</dd>
          <dt>Due</dt>
          <dd>{{ v.dueAt | date: 'dd-MMM-y' }}</dd>
          @if (v.details) {
            <dt>Request</dt>
            <dd>{{ v.details }}</dd>
          }
          @if (v.answer) {
            <dt>Answer</dt>
            <dd>{{ v.answer }}</dd>
          }
        </dl>
      </section>
      @if (v.requestType === 'deletion') {
        <section class="panel card" aria-labelledby="data">
          <h2 id="data">Data of the person</h2>
          @if (v.data.length) {
            <ul>
              @for (d of v.data; track d.group) {
                <li>
                  {{ d.name }}: {{ d.rows }} {{ d.rows === 1 ? 'record' : 'records' }},
                  {{ d.kept ? 'kept as long as the law asks' : 'deleted' }}
                </li>
              }
            </ul>
          } @else {
            <p>No readable data is left.</p>
          }
          @if (v.holds.length) {
            <h3>Kept by law</h3>
            <ul>
              @for (h of v.holds; track h.group) {
                <li>{{ h.group }} until {{ h.holdUntil | date: 'dd-MMM-y' }}</li>
              }
            </ul>
          }
          @if (v.openJobs || v.openInvoices) {
            <p class="note bad">
              Open: {{ v.openJobs }} {{ v.openJobs === 1 ? 'job' : 'jobs' }} and
              {{ v.openInvoices }} {{ v.openInvoices === 1 ? 'invoice' : 'invoices' }}. They are
              settled before the deletion.
            </p>
          }
          @if (v.findings; as f) {
            <h3>Check of the deletion</h3>
            @if (f.length) {
              <ul>
                @for (x of f; track x.table + x.group) {
                  <li>
                    {{ x.table }}: {{ x.rows }} readable {{ x.rows === 1 ? 'record' : 'records' }}
                  </li>
                }
              </ul>
            } @else {
              <p class="note good">
                Nothing readable of the deleted groups is left, and their keys are gone.
              </p>
            }
          }
        </section>
      }
      @if (v.may.approve || v.may.partners || v.may.verify) {
        <section class="panel card" aria-labelledby="actions">
          <h2 id="actions">Next step</h2>
          <div class="row">
            @if (v.may.approve) {
              <button class="btn primary" type="button" (click)="asking.set(true)">
                Approve the deletion
              </button>
            }
            @if (v.may.partners) {
              <button class="btn" type="button" (click)="partners()">
                Connected systems and partners were told
              </button>
            }
            @if (v.may.verify) {
              <button class="btn primary" type="button" (click)="verify()">
                Confirm the check
              </button>
            }
          </div>
        </section>
      }
      @if (v.may.answer || v.may.refuse) {
        <form
          class="panel card"
          aria-labelledby="answer-title"
          (submit)="answer($event)"
          novalidate
        >
          <h2 id="answer-title">{{ v.may.answer ? 'Answer' : 'Refuse the request' }}</h2>
          <div class="field">
            <label for="answer">{{
              v.may.answer ? 'Answer, which the person sees *' : 'Reason, which the person sees *'
            }}</label>
            <textarea
              id="answer"
              rows="3"
              maxlength="2000"
              aria-describedby="answer-error"
              [attr.aria-invalid]="error() ? true : null"
              [formControl]="text"
            ></textarea>
            <span class="error" id="answer-error">{{ error() }}</span>
          </div>
          <div class="row">
            @if (v.may.answer) {
              <button class="btn primary" type="submit">Send the answer and close</button>
            }
            <button class="btn" type="button" (click)="send(true)">Refuse it</button>
          </div>
        </form>
      }
      <section class="panel card" aria-labelledby="steps">
        <h2 id="steps">Steps</h2>
        <ol>
          @for (s of v.steps; track $index) {
            <li>
              {{ s.step }}
              <span class="small muted"
                >{{ s.doneAt | date: 'dd-MMM-y, HH:mm' }}{{ s.by ? ', ' + s.by : '' }}</span
              >
            </li>
          }
        </ol>
      </section>
    }
    <vms-dialog
      dialogId="approve"
      heading="Delete the data now?"
      [open]="asking()"
      (closed)="asking.set(false)"
    >
      <p>
        The keys are destroyed first, so this cannot be undone. Groups the law keeps are held until
        their date. A Technology Admin checks it afterwards.
      </p>
      <div class="row">
        <button class="btn primary" type="button" (click)="approve()">Delete now</button>
        <button class="btn" type="button" (click)="asking.set(false)">Cancel</button>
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
    h3 {
      margin: 6px 0 0;
      font-size: var(--text);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PrivacyRequest {
  private readonly api = inject(Api);
  private readonly url =
    'privacy/requests/' + encodeURIComponent(inject(ActivatedRoute).snapshot.paramMap.get('key')!);
  protected readonly view = signal<View | null>(null);
  protected readonly missing = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly error = signal('');
  protected readonly asking = signal(false);
  protected readonly text = new FormControl('', { nonNullable: true });

  constructor() {
    void this.load();
  }

  protected async answer(event: Event): Promise<void> {
    event.preventDefault();
    await this.send(false);
  }

  protected async send(refuse: boolean): Promise<void> {
    this.error.set('');
    if (this.text.value.trim().length < 3) {
      this.error.set(say('reason'));
      document.getElementById('answer')?.focus();
      return;
    }
    await this.run(refuse ? 'The request was refused.' : 'The answer was sent.', (version) =>
      this.api.post(this.url + (refuse ? '/refuse' : '/answer'), {
        text: this.text.value,
        version,
      }),
    );
  }

  protected async approve(): Promise<void> {
    this.asking.set(false);
    await this.run('The data was deleted. A Technology Admin checks it now.', (version) =>
      this.api.post(this.url + '/approve', { version }),
    );
  }

  protected async partners(): Promise<void> {
    await this.run('Noted.', (version) => this.api.post(this.url + '/partners', { version }));
  }

  protected async verify(): Promise<void> {
    await this.run(
      'The deletion is confirmed. The person sees it on the tracking link.',
      (version) => this.api.post(this.url + '/verify', { version }),
    );
  }

  private async run(done: string, work: (version: string) => Promise<unknown>): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work(this.view()!.version);
      this.text.setValue('');
      await this.load();
      this.said.set(done);
      setTimeout(() => document.getElementById('title')?.focus());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
      await this.load();
    }
  }

  private async load(): Promise<void> {
    try {
      this.view.set(await this.api.get<View>(this.url));
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        this.missing.set(true);
      } else {
        this.problem.set(say(codeOf(error)));
      }
    }
  }
}
