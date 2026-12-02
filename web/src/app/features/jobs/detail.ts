import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Session } from '../../core/session';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';
import { dueText } from '../applications/applications-api';
import { FeedbackPanel } from '../feedback/feedback-panel';
import { JobDetail as View, JobsApi, NEEDS, RESULTS, size } from './jobs-api';
import { ResultPanel } from './result-panel';

const CODES: Readonly<Record<string, string>> = {
  rule: 'by the rule',
  person: 'by a person',
  download: 'the vendor downloaded the files',
  external: 'by the other system',
  upload: 'the vendor uploaded a result',
  qc: 'by the quality check',
  ...NEEDS,
};

@Component({
  selector: 'vms-job',
  imports: [
    DatePipe,
    Dialog,
    ErrorSummary,
    FeedbackPanel,
    ReactiveFormsModule,
    ResultPanel,
    RouterLink,
  ],
  template: `
    <p><a routerLink="/jobs">Jobs and allocation</a></p>
    @if (missing()) {
      <h1>Job not found</h1>
      <p>It does not exist, or it is not yours to see.</p>
    }
    @if (view(); as v) {
      <div class="row">
        <h1 id="title" tabindex="-1">{{ v.key }} {{ v.article }}: {{ v.service }}</h1>
        <span class="tag" [class.warn]="v.state === 'NeedsPerson'">{{ v.label }}</span>
      </div>
      <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
      <vms-error-summary [message]="problem()" />
      <section class="panel card" aria-labelledby="facts">
        <h2 id="facts">Details</h2>
        <dl class="facts">
          <dt>Title</dt>
          <dd>{{ v.title.name }}, {{ v.title.customer }}</dd>
          <dt>Amount</dt>
          <dd>{{ v.units }} {{ v.unitName }}</dd>
          <dt>Complexity</dt>
          <dd>{{ v.complexity }}</dd>
          <dt>Priority</dt>
          <dd>{{ v.priority }}</dd>
          <dt>Due</dt>
          <dd>
            {{ v.due | date: 'dd-MMM-y' }}
            @if (late(v); as text) {
              <span class="tag bad">{{ text }}</span>
            }
          </dd>
          @if (v.external) {
            <dt>Name in the other system</dt>
            <dd>{{ v.external }}{{ v.isPartnerAllocated ? ', which also allocates' : '' }}</dd>
          }
          <dt>Project Manager</dt>
          <dd>{{ v.pm ?? 'Unnamed' }}</dd>
          <dt>Vendor</dt>
          <dd>{{ v.vendor ?? 'None' }}</dd>
        </dl>
        @if (v.files.length) {
          <h3>Files (opening is logged)</h3>
          <div class="row">
            @for (f of v.files; track f.id) {
              <a class="btn" download [href]="'/api/jobs/' + v.key + '/files/' + f.id"
                >{{ f.name }} ({{ bytes(f.size) }})</a
              >
            }
          </div>
        }
        @if (v.mayManage) {
          <div class="row">
            <label class="btn file" for="more">Add a file</label>
            <input id="more" class="visually-hidden" type="file" (change)="addFile($event)" />
          </div>
        }
      </section>
      <vms-result-panel [job]="v" (changed)="changed($event)" />
      @if (session.can('feedback.read')) {
        <vms-feedback-panel [job]="v" />
      }
      @if (v.mayAssign) {
        <form class="panel card" aria-labelledby="assign-title" (submit)="check($event)" novalidate>
          <h2 id="assign-title" tabindex="-1">
            {{ v.vendor ? 'Assign to another vendor' : 'Assign to a vendor' }}
          </h2>
          @if (v.need) {
            <p>{{ needText(v.need) }}</p>
          }
          @if (v.ai; as ai) {
            <div class="ai">
              @switch (ai.state) {
                @case ('Requested') {
                  <p role="status">AI is working on it.</p>
                  <progress aria-label="Suggestion"></progress>
                }
                @case ('Ready') {
                  <p>
                    <strong>AI suggestion:</strong> {{ ai.vendor }}. {{ ai.reason }}
                    <span class="small muted">You decide. Names were not sent.</span>
                  </p>
                  <div>
                    <button class="btn" type="button" (click)="useAi(ai.vendorId!)">
                      Choose this vendor in my form
                    </button>
                  </div>
                }
                @default {
                  <div class="row">
                    <button class="btn" type="button" (click)="askAi()">
                      {{ ai.state ? 'Ask AI again' : 'Ask AI for a suggestion' }}
                    </button>
                    @if (ai.state === 'Failed') {
                      <span>AI is not available, please continue manually.</span>
                    }
                  </div>
                }
              }
            </div>
          }
          @if (v.candidates.length) {
            <div class="row ask">
              <div class="field">
                <label for="vendor">Vendor *</label>
                <select
                  id="vendor"
                  aria-required="true"
                  aria-describedby="vendor-error"
                  [attr.aria-invalid]="errors()['vendor'] ? true : null"
                  [formControl]="vendor"
                >
                  <option value="">Choose</option>
                  @for (c of v.candidates; track c.vendorId) {
                    @if (c.vendorId !== v.vendorId && c.result !== 'unit' && c.result !== 'away') {
                      <option [value]="c.vendorId">
                        {{ c.name }}: {{ results[c.result] }}, {{ c.free }} free
                      </option>
                    }
                  }
                </select>
                <span class="error" id="vendor-error">{{ errors()['vendor'] }}</span>
              </div>
              @if (v.vendor) {
                <div class="field">
                  <label for="reason">Reason, which the vendor before sees *</label>
                  <input
                    id="reason"
                    maxlength="1000"
                    autocomplete="off"
                    aria-required="true"
                    aria-describedby="reason-error"
                    [attr.aria-invalid]="errors()['reason'] ? true : null"
                    [formControl]="reason"
                  />
                  <span class="error" id="reason-error">{{ errors()['reason'] }}</span>
                </div>
              }
              <button class="btn primary" type="submit">Assign</button>
              @if (!v.vendor) {
                <button class="btn" type="button" (click)="retry()">Try the rules again</button>
              }
            </div>
          } @else {
            <p>No vendor can take this job. A BU Head adds vendors on the page of the customer.</p>
          }
        </form>
      }
      @if (v.why; as why) {
        <section class="panel card" aria-labelledby="why">
          <h2 id="why">Why, by the rule</h2>
          <p>
            Rule version {{ why.ruleVersion }}, {{ why.decidedAt | date: 'dd-MMM-y, HH:mm' }}:
            {{ why.chosen ? why.chosen + ' was chosen.' : 'nobody could be chosen.' }} No AI takes
            part in this.
          </p>
          <ol>
            @for (c of why.candidates; track $index) {
              <li>
                {{ c.vendor }}: {{ results[c.result] ?? c.result }}, {{ c.free }} free{{
                  c.score !== null ? ', score ' + c.score : ''
                }}
              </li>
            }
          </ol>
        </section>
      }
      <section class="panel card" aria-labelledby="activity">
        <h2 id="activity">Activity</h2>
        <ul>
          @for (a of v.activity; track $index) {
            <li>
              <strong>{{ a.to }}</strong>{{ a.code ? ', ' + (codes[a.code] ?? a.code) : '' }}
              <span class="small muted">
                {{ a.at | date: 'dd-MMM-y, HH:mm' }}{{ a.by ? ', ' + a.by : '' }}</span
              >
              @if (a.reason) {
                <br />{{ a.reason }}
              }
            </li>
          }
        </ul>
        @if (v.assignments.length > 1) {
          <h3>Vendors so far</h3>
          <ul>
            @for (a of v.assignments; track $index) {
              <li>
                {{ a.vendor }}, {{ codes[a.mode] }}, {{ a.assignedAt | date: 'dd-MMM-y'
                }}{{ a.endedAt ? ' to ' + (a.endedAt | date: 'dd-MMM-y') : '' }}
              </li>
            }
          </ul>
        }
      </section>
    }
    <vms-dialog
      dialogId="over"
      heading="Assign above the capacity?"
      [open]="asking()"
      (closed)="asking.set(false)"
    >
      <p>
        The vendor has not enough free capacity until the due date. The rest is booked on the last
        day.
      </p>
      <div class="row">
        <button class="btn primary" type="button" (click)="assign(true)">Assign anyway</button>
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
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(180px, 100%), 1fr));
      gap: 8px 12px;
    }
    .ask {
      align-items: flex-end;
    }
    .error:empty {
      display: none;
    }
    th a {
      display: inline-block;
      min-height: 24px;
      font-weight: 600;
      white-space: nowrap;
    }
    td {
      overflow-wrap: anywhere;
      min-width: 70px;
    }
    .file:has(+ input:focus-visible) {
      outline: 2px solid var(--brand);
      outline-offset: 2px;
    }
    h3 {
      margin: 4px 0 0;
      font-size: var(--text);
    }
    ul,
    ol {
      margin: 0;
      padding-left: 22px;
    }
    li {
      overflow-wrap: anywhere;
    }
    .ai {
      padding-left: 8px;
      border-left: 3px solid var(--ai);
    }
    progress {
      width: 100%;
      accent-color: var(--brand);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobView {
  protected readonly session = inject(Session);
  private readonly api = inject(JobsApi);
  private readonly key = inject(ActivatedRoute).snapshot.paramMap.get('key')!;
  private timer: ReturnType<typeof setTimeout> | undefined;
  private gone = false;
  protected readonly view = signal<View | null>(null);
  protected readonly missing = signal(false);
  protected readonly asking = signal(false);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly vendor = new FormControl('', { nonNullable: true });
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly results = RESULTS;
  protected readonly codes = CODES;
  protected readonly bytes = size;

  constructor() {
    void this.load();
    inject(DestroyRef).onDestroy(() => {
      this.gone = true;
      clearTimeout(this.timer);
    });
  }

  protected late(v: View): string {
    return dueText(v.due, v.now);
  }

  protected needText(need: string): string {
    return need === 'rejected'
      ? 'No other vendor could be chosen by the rules after a rejection.'
      : need === 'withdrawn'
        ? 'It was taken back from a vendor, so a person decides.'
        : need === 'full'
          ? 'All vendors of the rule are full until the due date, so a person decides.'
          : need === 'files'
            ? 'The other system has not sent all files yet.'
            : need === 'service'
              ? 'The other system named a service that VMS does not know.'
              : need === 'manual'
                ? 'The rule of this title says that a person chooses.'
                : 'This title has no rule for this service, so a person decides.';
  }

  protected async changed(text: string): Promise<void> {
    await this.load();
    this.said.set(text);
    document.getElementById('title')?.focus();
  }

  protected useAi(vendor: string): void {
    this.vendor.setValue(vendor);
    this.said.set('The suggested vendor is in the form. Please check it.');
    document.getElementById('vendor')?.focus();
  }

  protected askAi(): Promise<void> {
    return this.run('', () => this.api.post(`jobs/${this.key}/ai`), 'assign-title');
  }

  protected retry(): Promise<void> {
    return this.run('The rules found a vendor.', () => this.api.post(`jobs/${this.key}/retry`));
  }

  protected async addFile(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (file) {
      await this.run('The file was added.', () => this.api.upload(`jobs/${this.key}/files`, file));
    }
  }

  protected async check(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const v = this.view()!;
    const chosen = v.candidates.find((c) => c.vendorId === this.vendor.value);
    if (!chosen) {
      this.fail('vendor', say('choose'));
    } else if (v.vendor && this.reason.value.trim().length < 3) {
      this.fail('reason', say('reason'));
    } else if (chosen.result === 'full') {
      this.asking.set(true);
    } else {
      await this.assign(false);
    }
  }

  protected async assign(over: boolean): Promise<void> {
    this.asking.set(false);
    this.problem.set('');
    try {
      await this.api.post(`jobs/${this.key}/assign`, {
        vendorId: this.vendor.value,
        reason: this.reason.value || null,
        over,
        version: this.view()!.version,
      });
      this.vendor.setValue('');
      this.reason.setValue('');
      await this.load();
      this.said.set('The job was assigned and the vendor was told.');
      document.getElementById('title')?.focus();
    } catch (error) {
      if (codeOf(error) === 'over') {
        await this.load();
        this.asking.set(true);
      } else {
        this.problem.set(say(codeOf(error)));
        if (codeOf(error) === 'changed-elsewhere') {
          await this.load();
        }
      }
    }
  }

  private fail(field: string, text: string): void {
    this.errors.set({ [field]: text });
    document.getElementById(field)?.focus();
  }

  private async run(done: string, work: () => Promise<unknown>, focus = 'title'): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work();
      await this.load();
      this.said.set(done);
      document.getElementById(focus)?.focus();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    clearTimeout(this.timer);
    try {
      const view = await this.api.get<View>('jobs/' + this.key);
      this.view.set(view);
      if (view.ai?.state === 'Requested' && !this.gone) {
        this.timer = setTimeout(() => void this.load(), 1500);
      }
    } catch {
      this.missing.set(true);
    }
  }
}
