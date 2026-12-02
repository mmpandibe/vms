import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { saveFile } from '../../core/save-file';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';
import { JobsApi, Mine, size } from './jobs-api';

/** The vendor's own jobs: downloads, results, sending and rejecting. */
@Component({
  selector: 'vms-assignments',
  imports: [DatePipe, Dialog, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <div class="row between">
      <h1 id="title" tabindex="-1">My work</h1>
      @if (open().length > 1) {
        <button class="btn" type="button" (click)="zip()">Download all files as zip</button>
      }
    </div>
    <p>The work counts as started when you download the files.</p>
    @if (feedback()) {
      <p class="note">
        {{ feedback() }}
        {{ feedback() === 1 ? 'feedback entry waits' : 'feedback entries wait' }} for your answer.
        <a routerLink="/my-feedback">Open my feedback</a>
      </p>
    }
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @for (job of open(); track job.key) {
      <section class="panel card" [attr.aria-labelledby]="job.key">
        <div class="row between">
          <h2 [id]="job.key">{{ job.article }}: {{ job.service }}</h2>
          <span class="row">
            <span class="small muted">{{ job.key }}</span>
            <span
              class="tag"
              [class.warn]="job.state === 'Assigned'"
              [class.bad]="job.state === 'Returned'"
              >{{ job.state === 'Assigned' ? 'New' : job.label }}</span
            >
          </span>
        </div>
        @if (job.remark) {
          <p class="note bad"><strong>Please correct:</strong> {{ job.remark }}</p>
        }
        <dl class="facts">
          <dt>Title</dt>
          <dd>{{ job.title }}, {{ job.customer }}</dd>
          <dt>Amount</dt>
          <dd>{{ job.units }} {{ job.unitName }}</dd>
          <dt>Priority</dt>
          <dd>{{ job.priority }}</dd>
          <dt>Due</dt>
          <dd>
            {{ job.due | date: 'dd-MMM-y' }}
            @if (job.late) {
              <span class="tag bad">The date has passed</span>
            }
          </dd>
        </dl>
        <div class="row">
          @for (f of job.files; track f.id) {
            <a
              class="btn"
              download
              [href]="'/api/assignments/' + job.key + '/files/' + f.id"
              (click)="soon()"
              >{{ f.name }} ({{ bytes(f.size) }})</a
            >
          }
        </div>
        @if (job.elsewhere) {
          <p>The work is done in the system of the customer. Nothing is uploaded here.</p>
        } @else {
          <h3>Your result</h3>
          @if (job.results.length) {
            <ul>
              @for (f of job.results; track f.id) {
                <li class="row">
                  <a [href]="'/api/assignments/' + job.key + '/files/' + f.id" download
                    >{{ f.name }} ({{ bytes(f.size) }})</a
                  >
                  <button class="btn" type="button" (click)="remove(job, f.id)">
                    Remove<span class="visually-hidden"> {{ f.name }}</span>
                  </button>
                </li>
              }
            </ul>
          } @else {
            <p>Nothing uploaded yet.</p>
          }
          @if (busy() === job.key) {
            <p role="status">Sending, scanning and encrypting your file.</p>
          }
          <div class="row">
            <label class="btn file" [for]="'file-' + job.key"
              >Upload a file<span class="visually-hidden"> for {{ job.article }}</span></label
            >
            <input
              class="visually-hidden"
              type="file"
              multiple
              [id]="'file-' + job.key"
              [attr.aria-describedby]="'hint-' + job.key"
              (change)="upload(job, $event)"
            />
            @if (job.results.length) {
              <button class="btn primary" type="button" (click)="ask(job)">
                Send the result<span class="visually-hidden"> of {{ job.article }}</span>
              </button>
            }
            @if (job.mayReject) {
              <button class="btn" type="button" (click)="refuse(job)">
                Reject the job<span class="visually-hidden"> {{ job.article }}</span>
              </button>
            }
          </div>
          @if (job.expected; as e) {
            <span class="small muted" [id]="'hint-' + job.key"
              >File name: {{ e.name }}{{ e.name.includes('*') ? ' (* is any text)' : '' }}. Types:
              {{ e.types.join(', ') }}. Up to {{ e.maxMegabytes }} MB.</span
            >
          }
        }
      </section>
    } @empty {
      <p>You have no work at the moment. We send you an email when something comes.</p>
    }
    @if (sent().length) {
      <section class="panel card" aria-labelledby="sent">
        <h2 id="sent">Sent</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="sent">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Key</th>
                <th scope="col">Article</th>
                <th scope="col">Service</th>
                <th scope="col">Title</th>
                <th scope="col">Status</th>
              </tr>
            </thead>
            <tbody>
              @for (job of sent(); track job.key) {
                <tr>
                  <th scope="row">{{ job.key }}</th>
                  <td>{{ job.article }}</td>
                  <td>{{ job.service }}</td>
                  <td>{{ job.title }}, {{ job.customer }}</td>
                  <td>
                    <span class="tag" [class.good]="job.state === 'Completed'">{{
                      job.state === 'ThresholdHold' ? 'Amount is being checked' : job.label
                    }}</span>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>
    }
    <vms-dialog
      dialogId="send"
      [heading]="'Send the result of ' + (sending()?.article ?? '') + '?'"
      [open]="sending() !== null"
      (closed)="sending.set(null)"
    >
      <form class="stack" (submit)="send($event)" novalidate>
        <p>You cannot change it afterwards.</p>
        <div class="field">
          <label for="amount">Real amount in {{ sending()?.unitName }} *</label>
          <input
            id="amount"
            inputmode="decimal"
            autocomplete="off"
            aria-required="true"
            aria-describedby="amount-error"
            [attr.aria-invalid]="errors()['amount'] ? true : null"
            [formControl]="amount"
          />
          <span class="error" id="amount-error">{{ errors()['amount'] }}</span>
        </div>
        @if (sending()?.threshold; as t) {
          @if (!t.same) {
            <div class="field">
              <label for="measured">Real amount in {{ t.unit }} *</label>
              <input
                id="measured"
                inputmode="decimal"
                autocomplete="off"
                aria-required="true"
                aria-describedby="measured-error"
                [attr.aria-invalid]="errors()['measured'] ? true : null"
                [formControl]="measured"
              />
              <span class="error" id="measured-error">{{ errors()['measured'] }}</span>
            </div>
          }
          <p class="small">
            Agreed are up to {{ t.value }} {{ t.unit }}. Above it, please give a reason. A Project
            Manager then decides.
          </p>
          <div class="field">
            <label for="reason">Reason, if it is more</label>
            <textarea
              id="reason"
              rows="2"
              maxlength="1000"
              aria-describedby="reason-error"
              [attr.aria-invalid]="errors()['reason'] ? true : null"
              [formControl]="reason"
            ></textarea>
            <span class="error" id="reason-error">{{ errors()['reason'] }}</span>
          </div>
        }
        <div class="row">
          <button class="btn primary" type="submit">Send</button>
          <button class="btn" type="button" (click)="sending.set(null)">Cancel</button>
        </div>
      </form>
    </vms-dialog>
    <vms-dialog
      dialogId="reject"
      [heading]="'Reject ' + (rejecting()?.article ?? '') + '?'"
      [open]="rejecting() !== null"
      (closed)="rejecting.set(null)"
    >
      <form class="stack" (submit)="reject($event)" novalidate>
        <p>The job goes to somebody else, and files you uploaded are removed.</p>
        <div class="field">
          <label for="no">Reason *</label>
          <textarea
            id="no"
            rows="2"
            maxlength="1000"
            aria-required="true"
            aria-describedby="no-hint no-error"
            [attr.aria-invalid]="errors()['no'] ? true : null"
            [formControl]="no"
          ></textarea>
          <span class="small muted" id="no-hint"
            >Please write nothing about your health or family.</span
          >
          <span class="error" id="no-error">{{ errors()['no'] }}</span>
        </div>
        <div class="row">
          <button class="btn primary" type="submit">Reject</button>
          <button class="btn" type="button" (click)="rejecting.set(null)">Cancel</button>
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
    h3 {
      margin: 4px 0 0;
      font-size: var(--text);
    }
    ul {
      margin: 0;
      padding: 0;
      list-style: none;
    }
    li a {
      display: inline-block;
      min-height: 24px;
      overflow-wrap: anywhere;
    }
    textarea {
      width: 100%;
    }
    p {
      overflow-wrap: anywhere;
    }
    .file:has(+ input:focus-visible) {
      outline: 2px solid var(--brand);
      outline-offset: 2px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Assignments {
  private readonly api = inject(JobsApi);
  private readonly rows = signal<Mine[]>([]);
  protected readonly open = computed(() => this.rows().filter((r) => r.open));
  protected readonly sent = computed(() => this.rows().filter((r) => !r.open));
  protected readonly sending = signal<Mine | null>(null);
  protected readonly rejecting = signal<Mine | null>(null);
  protected readonly busy = signal('');
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly amount = new FormControl('', { nonNullable: true });
  protected readonly measured = new FormControl('', { nonNullable: true });
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly no = new FormControl('', { nonNullable: true });
  protected readonly bytes = size;

  protected readonly feedback = signal(0);

  constructor() {
    void this.load();
    this.api.get<{ state: string }[]>('my-feedback').then(
      (rows) => this.feedback.set(rows.filter((r) => r.state === 'WaitingForVendor').length),
      () => undefined,
    );
  }

  /** The state changes with the first download. */
  protected soon(): void {
    setTimeout(() => void this.load(), 1500);
  }

  protected async zip(): Promise<void> {
    await this.run('The files were downloaded.', async () =>
      saveFile(
        await this.api.zip(
          'assignments/zip',
          this.open().map((r) => r.key),
        ),
        'jobs.zip',
      ),
    );
  }

  protected async upload(job: Mine, event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const files = [...(input.files ?? [])];
    input.value = '';
    if (!files.length || this.busy()) {
      return;
    }
    this.busy.set(job.key);
    await this.run('Uploaded. Send the result when you are ready.', async () => {
      for (const file of files) {
        await this.api.upload(`assignments/${job.key}/result`, file);
      }
    });
    this.busy.set('');
  }

  protected remove(job: Mine, file: string): Promise<void> {
    return this.run('The file was removed.', () =>
      this.api.delete(`assignments/${job.key}/result/${file}`),
    );
  }

  protected ask(job: Mine): void {
    this.errors.set({});
    this.amount.setValue(String(job.units));
    this.measured.setValue('');
    this.reason.setValue('');
    this.sending.set(job);
  }

  protected refuse(job: Mine): void {
    this.errors.set({});
    this.no.setValue('');
    this.rejecting.set(job);
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    const job = this.sending()!;
    const t = job.threshold;
    const amount = number(this.amount.value);
    const measured = t ? (t.same ? amount : number(this.measured.value)) : 0;
    this.errors.set({});
    if (!(amount > 0)) {
      this.fail('amount', say('units'), 'amount');
    } else if (t && !(measured > 0)) {
      this.fail('measured', say('threshold-amount'), 'measured');
    } else if (t && measured > t.value && this.reason.value.trim().length < 3) {
      this.fail('reason', say('threshold-reason'), 'reason');
    } else {
      this.sending.set(null);
      await this.run('Your result was sent.', () =>
        this.api.post(`assignments/${job.key}/send`, {
          amount,
          thresholdAmount: t && !t.same ? measured : null,
          reason: this.reason.value || null,
        }),
      );
    }
  }

  protected async reject(event: Event): Promise<void> {
    event.preventDefault();
    const job = this.rejecting()!;
    this.errors.set({});
    if (this.no.value.trim().length < 3) {
      this.fail('no', say('reason'), 'no');
      return;
    }
    this.rejecting.set(null);
    await this.run('You rejected the job.', () =>
      this.api.post(`assignments/${job.key}/reject`, { reason: this.no.value }),
    );
  }

  private fail(field: string, text: string, focus: string): void {
    this.errors.set({ [field]: text });
    document.getElementById(focus)?.focus();
  }

  private async run(done: string, work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work();
      await this.load();
      this.said.set(done);
      document.getElementById('title')?.focus();
    } catch (error) {
      await this.load();
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    try {
      this.rows.set(await this.api.get<Mine[]>('assignments'));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}

const number = (text: string): number => Number(text.trim().replace(',', '.'));
