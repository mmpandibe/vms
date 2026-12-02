import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';
import { FeedbackApi, SENSITIVE, Thread } from './feedback-api';

/** One feedback with its messages, for staff and for the vendor. */
@Component({
  selector: 'vms-feedback-thread',
  imports: [DatePipe, Dialog, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <p>
      <a [routerLink]="own ? '/my-feedback' : '/feedback'">{{
        own ? 'My feedback' : 'Feedback'
      }}</a>
    </p>
    @if (missing()) {
      <h1>Feedback not found</h1>
      <p>It does not exist, or it is not yours to see.</p>
    }
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      <div class="row">
        <h1 id="title" tabindex="-1">{{ v.key }} Feedback for {{ v.article }}</h1>
        <span class="tag">{{
          own && v.state === 'WaitingForVendor' ? 'Waits for you' : v.label
        }}</span>
      </div>
      <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
      <section class="panel card" aria-labelledby="facts">
        <h2 id="facts">Details</h2>
        <dl class="facts">
          @if (!own) {
            <dt>Job</dt>
            <dd>
              <a [routerLink]="['/jobs', v.job]">{{ v.job }}</a>
            </dd>
            <dt>Vendor</dt>
            <dd>{{ v.vendor }}</dd>
          }
          <dt>Title</dt>
          <dd>{{ v.title }}</dd>
          <dt>Service</dt>
          <dd>{{ v.service }}</dd>
          <dt>Type</dt>
          <dd>{{ v.typeName }}</dd>
          @if (v.due) {
            <dt>Answer expected by</dt>
            <dd>{{ v.due | date: 'dd-MMM-y' }}</dd>
          }
          @if (v.closedAt) {
            <dt>Closed</dt>
            <dd>{{ v.closedAt | date: 'dd-MMM-y' }}</dd>
          }
        </dl>
        @if (!own && v.mayWrite) {
          <form class="row ask" (submit)="change($event)">
            <div class="field">
              <label for="type">Type of feedback</label>
              <select id="type" [formControl]="type">
                @for (t of v.types; track t.code) {
                  <option [value]="t.code">{{ t.name }}</option>
                }
              </select>
            </div>
            <button class="btn" type="submit">Change the type</button>
          </form>
        }
      </section>
      <section class="panel card" aria-labelledby="messages">
        <h2 id="messages">Messages</h2>
        <ol>
          @for (m of v.messages; track $index) {
            <li [class.vendor]="m.isVendor">
              <strong>{{ m.by }}</strong>
              <span class="small muted">
                {{ m.isVendor ? 'Vendor' : 'Staff' }},
                {{ m.sentAt | date: 'dd-MMM-y, HH:mm' }}</span
              >
              <p class="text">{{ m.text }}</p>
            </li>
          }
        </ol>
      </section>
      @if (v.mayWrite) {
        <form class="panel card" aria-labelledby="reply-title" (submit)="send($event)" novalidate>
          <h2 id="reply-title">{{ own ? 'Reply' : 'Write to the vendor' }}</h2>
          <div class="field">
            <label for="reply">Message *</label>
            <textarea
              id="reply"
              rows="4"
              maxlength="4000"
              aria-required="true"
              aria-describedby="reply-error"
              [attr.aria-invalid]="error() ? true : null"
              [formControl]="text"
            ></textarea>
            <span class="error" id="reply-error">{{ error() }}</span>
          </div>
          @if (unsure()) {
            <p class="note" id="warning" tabindex="-1">{{ sensitive }}</p>
          }
          <div class="row">
            <button class="btn primary" type="submit">{{ own ? 'Send the reply' : 'Send' }}</button>
            @if (unsure()) {
              <button class="btn" type="button" (click)="post(true)">Send it as it is</button>
            }
            @if (!own) {
              <button class="btn" type="button" (click)="asking.set(true)">
                Close the feedback
              </button>
            }
          </div>
        </form>
      }
    }
    <vms-dialog
      dialogId="close"
      heading="Close the feedback?"
      [open]="asking()"
      (closed)="asking.set(false)"
    >
      <p>Nobody can write in it any more. New feedback can be given on the same job.</p>
      <div class="row">
        <button class="btn primary" type="button" (click)="close()">Close it</button>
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
    li {
      overflow-wrap: anywhere;
    }
    .ask {
      align-items: flex-end;
    }
    ol {
      list-style: none;
      margin: 0;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 8px;
    }
    li {
      border-left: 3px solid var(--brand);
      padding: 2px 10px;
    }
    li.vendor {
      border-left-color: var(--line);
    }
    .text {
      margin: 2px 0 0;
      white-space: pre-wrap;
    }
    dd a {
      display: inline-block;
      min-height: 24px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FeedbackThread {
  private readonly api = inject(FeedbackApi);
  private readonly route = inject(ActivatedRoute);
  protected readonly own = this.route.snapshot.routeConfig?.path?.startsWith('my-') ?? false;
  private readonly url =
    (this.own ? 'my-feedback/' : 'feedback/') +
    encodeURIComponent(this.route.snapshot.paramMap.get('key')!);
  protected readonly view = signal<Thread | null>(null);
  protected readonly missing = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly error = signal('');
  protected readonly unsure = signal(false);
  protected readonly asking = signal(false);
  protected readonly sensitive = SENSITIVE;
  protected readonly text = new FormControl('', { nonNullable: true });
  protected readonly type = new FormControl('', { nonNullable: true });

  constructor() {
    void this.load();
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    await this.post(false);
  }

  protected async post(sure: boolean): Promise<void> {
    this.error.set('');
    this.unsure.set(false);
    if (this.text.value.trim().length < 3) {
      this.error.set(say('feedback-text'));
      document.getElementById('reply')?.focus();
      return;
    }
    const done = this.own ? 'Your reply was sent.' : 'The message was sent.';
    await this.run(done, async (version) => {
      await this.api.post(this.url + '/messages', { text: this.text.value, sure, version });
      this.text.setValue('');
    });
  }

  protected async change(event: Event): Promise<void> {
    event.preventDefault();
    await this.run('The type was changed.', (version) =>
      this.api.put(this.url + '/type', { type: this.type.value, version }),
    );
  }

  protected async close(): Promise<void> {
    this.asking.set(false);
    await this.run('The feedback is closed.', (version) =>
      this.api.post(this.url + '/close', { version }),
    );
  }

  private async run(done: string, work: (version: string) => Promise<unknown>): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work(this.view()!.version);
      await this.load();
      this.said.set(done);
      setTimeout(() => document.getElementById('title')?.focus());
    } catch (error) {
      const code = codeOf(error);
      if (code === 'sensitive') {
        this.unsure.set(true);
        setTimeout(() => document.getElementById('warning')?.focus());
        return;
      }
      if (code === 'changed-elsewhere') {
        await this.load();
      }
      this.problem.set(say(code));
    }
  }

  private async load(): Promise<void> {
    try {
      const view = await this.api.get<Thread>(this.url);
      this.view.set(view);
      this.type.setValue(view.type);
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        this.missing.set(true);
      } else {
        this.problem.set(say(codeOf(error)));
      }
    }
  }
}
