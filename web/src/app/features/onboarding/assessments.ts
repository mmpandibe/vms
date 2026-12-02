import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';

interface Row {
  id: string;
  key: string;
  service: string;
  test: string;
  assignedAt: string;
  due: string;
  open: boolean;
  late: boolean;
  file: string | null;
  status: string;
  corrections: boolean;
}

@Component({
  selector: 'vms-assessments',
  imports: [DatePipe, Dialog, ErrorSummary],
  template: `
    <h1 id="title" tabindex="-1">Assessments</h1>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @for (row of rows(); track row.id) {
      <section class="panel card" [attr.aria-labelledby]="'a-' + row.id">
        <div class="row between">
          <h2 [id]="'a-' + row.id">{{ row.service }}: {{ row.test }}</h2>
          <span class="row">
            <span class="small muted">{{ row.key }}</span>
            <span
              class="tag"
              [class.warn]="row.open"
              [class.good]="row.status === 'Passed'"
              [class.bad]="row.status === 'Not passed'"
              >{{ row.status }}</span
            >
          </span>
        </div>
        <p>
          Assigned {{ row.assignedAt | date: 'dd-MMM-y' }}, due {{ row.due | date: 'dd-MMM-y' }}.
          @if (row.late) {
            <span class="tag bad">The date has passed</span>
          }
        </p>
        <div class="row">
          <a class="btn" download [href]="'/api/assessments/' + row.id + '/files/test-file'"
            >Download the test file<span class="visually-hidden"> for {{ row.service }}</span></a
          >
          @if (row.file && !row.open) {
            <a class="btn" download [href]="'/api/assessments/' + row.id + '/files/test-result'"
              >Download my result<span class="visually-hidden"> for {{ row.service }}</span></a
            >
          }
          @if (row.corrections) {
            <a class="btn" download [href]="'/api/assessments/' + row.id + '/files/corrections'"
              >Download the corrections<span class="visually-hidden">
                for {{ row.service }}</span
              ></a
            >
          }
        </div>
        @if (row.open) {
          <p>
            Your result: <strong class="name">{{ row.file ?? 'nothing uploaded yet' }}</strong>
          </p>
          @if (busy() === row.id) {
            <p role="status">Sending, scanning and encrypting your file.</p>
          }
          <div class="row">
            <label class="btn file" [for]="'file-' + row.id"
              >{{ row.file ? 'Replace the result' : 'Upload the result'
              }}<span class="visually-hidden"> for {{ row.service }}</span></label
            >
            <input
              class="visually-hidden"
              type="file"
              accept=".pdf,.docx,.xlsx"
              [id]="'file-' + row.id"
              [attr.aria-describedby]="'hint-' + row.id"
              (change)="upload(row, $event)"
            />
            @if (row.file) {
              <button class="btn primary" type="button" (click)="asking.set(row)">
                Send the result<span class="visually-hidden"> for {{ row.service }}</span>
              </button>
            }
          </div>
          <span class="small muted" [id]="'hint-' + row.id"
            >PDF, Word (.docx) or Excel (.xlsx), up to 10 MB. We scan it for viruses first.</span
          >
        }
      </section>
    } @empty {
      <p>You have no assessments.</p>
    }
    <vms-dialog
      dialogId="send"
      heading="Send the result?"
      [open]="asking() !== null"
      (closed)="asking.set(null)"
    >
      <p>You cannot change it afterwards.</p>
      <div class="row">
        <button class="btn primary" type="button" (click)="send()">Send</button>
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
    .name {
      overflow-wrap: anywhere;
    }
    .file:has(+ input:focus-visible) {
      outline: 2px solid var(--brand);
      outline-offset: 2px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Assessments {
  private readonly http = inject(HttpClient);
  protected readonly rows = signal<Row[]>([]);
  protected readonly asking = signal<Row | null>(null);
  protected readonly busy = signal('');
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load();
  }

  protected async upload(row: Row, event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || this.busy()) {
      return;
    }
    this.busy.set(row.id);
    await this.run('Your result was uploaded. Send it when you are ready.', () =>
      firstValueFrom(
        this.http.put(`/api/assessments/${row.id}/result`, file, {
          headers: {
            'X-File-Name': encodeURIComponent(file.name),
            'Content-Type': 'application/octet-stream',
          },
        }),
      ),
    );
    this.busy.set('');
  }

  protected async send(): Promise<void> {
    const row = this.asking()!;
    this.asking.set(null);
    await this.run('Your result was sent.', () =>
      firstValueFrom(this.http.post(`/api/assessments/${row.id}/send`, {})),
    );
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
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    try {
      this.rows.set(await firstValueFrom(this.http.get<Row[]>('/api/assessments')));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
