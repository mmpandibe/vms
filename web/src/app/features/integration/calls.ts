import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';
import { SetupApi } from '../setup/setup-api';

interface Call {
  id: string;
  client: string | null;
  direction: string;
  operation: string;
  externalId: string | null;
  result: string;
  httpStatus: number;
  durationMs: number;
  calledAt: string;
  hasBody: boolean;
}

interface Page {
  total: number;
  pages: number;
  calls: Call[];
}

const RESULTS: Readonly<Record<string, string>> = {
  ok: 'Success',
  repeated: 'Repeated, first answer given',
  refused: 'Refused',
  failed: 'Failed',
  error: 'Error',
};

@Component({
  selector: 'vms-calls',
  imports: [DatePipe, Dialog, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <p><a routerLink="/admin/systems">Connected systems</a></p>
    <h1>Call log</h1>
    <p>Calls are kept for 90 days. Names and texts are masked. Opening a content is logged.</p>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="filter">
      <h2 id="filter" class="visually-hidden">Filter</h2>
      <form class="filters" role="search" [formGroup]="form" (submit)="find($event)">
        <div class="field">
          <label for="result">Result</label>
          <select id="result" formControlName="result">
            <option value="">Any result</option>
            <option value="ok">Success</option>
            <option value="repeated">Repeated</option>
            <option value="refused">Refused</option>
            <option value="failed">Failed</option>
            <option value="error">Error</option>
          </select>
        </div>
        <div class="field">
          <label for="direction">Direction</label>
          <select id="direction" formControlName="direction">
            <option value="">Both</option>
            <option value="in">To VMS</option>
            <option value="out">From VMS</option>
          </select>
        </div>
        <div class="row"><button class="btn" type="submit">Show</button></div>
      </form>
    </section>
    @if (data(); as d) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found" tabindex="-1">{{ d.total }} {{ d.total === 1 ? 'call' : 'calls' }}</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Time</th>
                <th scope="col">System</th>
                <th scope="col">Direction</th>
                <th scope="col">Call</th>
                <th scope="col">Job</th>
                <th scope="col">Result</th>
                <th scope="col">Duration</th>
                <th scope="col">Content</th>
              </tr>
            </thead>
            <tbody>
              @for (c of d.calls; track c.id) {
                <tr>
                  <th scope="row">{{ c.calledAt | date: 'dd-MMM-y, HH:mm:ss' }}</th>
                  <td>{{ c.client ?? 'Unknown' }}</td>
                  <td>{{ c.direction === 'in' ? 'To VMS' : 'From VMS' }}</td>
                  <td>{{ c.operation }}</td>
                  <td>{{ c.externalId }}</td>
                  <td>
                    <span
                      class="tag"
                      [class.good]="c.result === 'ok'"
                      [class.bad]="c.result === 'error' || c.result === 'failed'"
                      [class.warn]="c.result === 'refused'"
                      >{{ results[c.result] ?? c.result }}</span
                    >
                    {{ c.httpStatus || 'not reached' }}
                  </td>
                  <td>{{ c.durationMs }} ms</td>
                  <td>
                    @if (c.hasBody) {
                      <button class="btn" type="button" (click)="open(c)">
                        Show<span class="visually-hidden">
                          the masked content of {{ c.operation }} {{ c.externalId }}</span
                        >
                      </button>
                    }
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
    <vms-dialog
      dialogId="body"
      heading="Masked content"
      [open]="body() !== null"
      (closed)="body.set(null)"
    >
      <p class="long">
        <code>{{ body() }}</code>
      </p>
      <div><button class="btn" type="button" (click)="body.set(null)">Close</button></div>
    </vms-dialog>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(200px, 100%), 1fr));
      gap: 8px 12px;
    }
    .ask {
      align-items: flex-end;
    }
    .error:empty {
      display: none;
    }
    td .btn {
      white-space: nowrap;
    }
    .long {
      overflow-wrap: anywhere;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Calls {
  private readonly api = inject(SetupApi);
  protected readonly data = signal<Page | null>(null);
  protected readonly page = signal(0);
  protected readonly body = signal<string | null>(null);
  protected readonly problem = signal('');
  protected readonly results = RESULTS;
  protected readonly form = new FormGroup({
    result: new FormControl('', { nonNullable: true }),
    direction: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  protected async find(event: Event): Promise<void> {
    event.preventDefault();
    await this.go(0, true);
  }

  protected async go(page: number, fresh = false): Promise<void> {
    if (!fresh && (page < 0 || page >= (this.data()?.pages ?? 1))) {
      return;
    }
    this.page.set(page);
    await this.load();
    setTimeout(() => document.getElementById('found')?.focus());
  }

  protected async open(call: Call): Promise<void> {
    this.problem.set('');
    try {
      this.body.set(
        (await this.api.get<{ body: string }>(`integration/calls/${call.id}/body`)).body,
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
        await this.api.post<Page>('integration/calls/search', {
          result: v.result || null,
          direction: v.direction || null,
          page: this.page(),
        }),
      );
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
