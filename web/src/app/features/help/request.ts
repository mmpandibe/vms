import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';

interface View {
  key: string;
  category: string;
  state: string;
  label: string;
  mayWrite: boolean;
  messages: { isStaff: boolean; by: string; sentAt: string; text: string }[];
  version: string;
}

@Component({
  selector: 'vms-help-request',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <p>
      <a [routerLink]="own ? '/my-help' : '/help/requests'">{{
        own ? 'My help requests' : 'Help requests'
      }}</a>
    </p>
    @if (missing()) {
      <h1>Help request not found</h1>
      <p>It does not exist, or it is not yours to see.</p>
    }
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      <div class="row">
        <h1 id="title" tabindex="-1">{{ v.key }}: {{ v.category }}</h1>
        <span class="tag">{{ v.label }}</span>
      </div>
      <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
      <section class="panel card" aria-labelledby="messages">
        <h2 id="messages">Messages</h2>
        <ol>
          @for (m of v.messages; track $index) {
            <li [class.vendor]="!m.isStaff">
              <strong>{{ m.by }}</strong>
              <span class="small muted">
                {{ m.isStaff ? 'Staff' : 'Vendor' }}, {{ m.sentAt | date: 'dd-MMM-y, HH:mm' }}</span
              >
              <p class="text">{{ m.text }}</p>
            </li>
          }
        </ol>
      </section>
      @if (v.mayWrite) {
        <form class="panel card" aria-labelledby="reply-title" (submit)="send($event)" novalidate>
          <h2 id="reply-title">Reply</h2>
          <div class="field">
            <label for="reply">Message *</label>
            <textarea
              id="reply"
              rows="4"
              maxlength="4000"
              aria-describedby="reply-error"
              [attr.aria-invalid]="error() ? true : null"
              [formControl]="text"
            ></textarea>
            <span class="error" id="reply-error">{{ error() }}</span>
          </div>
          <div class="row">
            <button class="btn primary" type="submit">Send</button>
            <button class="btn" type="button" (click)="post(true)">
              {{ text.value ? 'Send and close the request' : 'Close the request' }}
            </button>
          </div>
        </form>
      }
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
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HelpRequest {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  protected readonly own = this.route.snapshot.routeConfig?.path?.startsWith('my-') ?? false;
  private readonly url =
    (this.own ? 'my-help/' : 'help/requests/') +
    encodeURIComponent(this.route.snapshot.paramMap.get('key')!);
  protected readonly view = signal<View | null>(null);
  protected readonly missing = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly error = signal('');
  protected readonly text = new FormControl('', { nonNullable: true });

  constructor() {
    void this.load();
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    await this.post(false);
  }

  protected async post(close: boolean): Promise<void> {
    this.error.set('');
    this.problem.set('');
    this.said.set('');
    const text = this.text.value.trim();
    if ((text || !close) && text.length < 3) {
      this.error.set(say('help-text'));
      document.getElementById('reply')?.focus();
      return;
    }
    try {
      await this.api.post(this.url, {
        text: text || null,
        close,
        version: this.view()!.version,
      });
      this.text.setValue('');
      await this.load();
      this.said.set(close ? 'The request is closed.' : 'Your message was sent.');
      setTimeout(() => document.getElementById('title')?.focus());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
      if (codeOf(error) === 'changed-elsewhere') {
        await this.load();
      }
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
