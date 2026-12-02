import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { JobDetail, JobsApi, size } from './jobs-api';

/** Results, quality check, threshold and withdrawal of a job, for staff. */
@Component({
  selector: 'vms-result-panel',
  imports: [DatePipe, Dialog, ReactiveFormsModule],
  template: `
    @if (job().result; as r) {
      <section class="panel card" aria-labelledby="result-title">
        <h2 id="result-title">Result</h2>
        @for (round of r.rounds; track round.round) {
          <h3>Sent on {{ round.submittedAt | date: 'dd-MMM-y, HH:mm' }}</h3>
          <dl class="facts">
            <dt>Amount</dt>
            <dd>
              {{ round.unitsActual }} {{ job().unitName }}
              @if (round.isLate) {
                <span class="tag bad">After the due date</span>
              }
            </dd>
            <dt>Quality check</dt>
            <dd>
              @if (round.check; as c) {
                <span class="tag" [class.good]="c.passed" [class.bad]="!c.passed">{{
                  c.passed ? 'Passed' : 'Not passed'
                }}</span>
                {{ c.checkedAt | date: 'dd-MMM-y' }}{{ c.by ? ', ' + c.by : '' }}
                @if (c.remark) {
                  <br />{{ c.remark }}
                }
              } @else {
                {{ $first && job().state === 'InQc' ? 'Waiting' : 'Not drawn' }}
              }
            </dd>
          </dl>
          @if (round.files.length) {
            <div class="row">
              @for (f of round.files; track f.id) {
                <a class="btn" download [href]="'/api/jobs/' + job().key + '/files/' + f.id"
                  >{{ f.name }} ({{ bytes(f.size) }})</a
                >
              }
            </div>
          }
        }
        @if (r.threshold; as t) {
          <h3>Threshold</h3>
          <p>
            {{ t.requestedValue }} {{ t.unitName }}, agreed are {{ t.limitValue }}. Reason:
            {{ t.reason }}
            <span
              class="tag"
              [class.good]="t.decision === 'approved'"
              [class.warn]="!t.decision"
              [class.bad]="t.decision === 'declined'"
              >{{
                t.decision === 'approved'
                  ? 'Approved'
                  : t.decision === 'declined'
                    ? 'Not approved'
                    : 'Waits for a decision'
              }}</span
            >
            @if (t.remark) {
              <br />{{ t.remark }}
            }
          </p>
        }
        @if (r.unitsFinal !== null) {
          <p>
            <strong>Counts for the invoice: {{ r.unitsFinal }} {{ job().unitName }}</strong>
          </p>
        }
      </section>
    }
    @if (job().mayCheck) {
      <form class="panel card" aria-labelledby="check-title" (submit)="check($event)" novalidate>
        <h2 id="check-title">Quality check</h2>
        <fieldset aria-describedby="pass-error">
          <legend>Result *</legend>
          <div class="row">
            <label class="pick"
              ><input
                id="pass"
                type="radio"
                name="pass"
                [checked]="pass() === true"
                (change)="pass.set(true)"
              />Passed</label
            >
            <label class="pick"
              ><input
                type="radio"
                name="pass"
                [checked]="pass() === false"
                (change)="pass.set(false)"
              />Not passed, back to the vendor</label
            >
          </div>
          <span class="error" id="pass-error">{{ errors()['pass'] }}</span>
        </fieldset>
        <div class="field">
          <label for="remark">{{
            pass() === false ? 'Remarks, which the vendor sees *' : 'Remarks'
          }}</label>
          <textarea
            id="remark"
            rows="3"
            maxlength="2000"
            aria-describedby="remark-error"
            [attr.aria-invalid]="errors()['remark'] ? true : null"
            [formControl]="remark"
          ></textarea>
          <span class="error" id="remark-error">{{ errors()['remark'] }}</span>
        </div>
        @if (pass() === false) {
          <div class="field narrow">
            <label for="new-due">New due date, if it changes</label>
            <input id="new-due" type="date" [formControl]="due" />
          </div>
        }
        <div><button class="btn primary" type="submit">Save the check</button></div>
      </form>
    }
    @if (job().mayDecideThreshold) {
      <form
        class="panel card"
        aria-labelledby="threshold-title"
        (submit)="decide($event)"
        novalidate
      >
        <h2 id="threshold-title">Amount above the threshold</h2>
        <p>
          Check with the customer first. If it is not approved, the threshold counts for the
          invoice.
        </p>
        <fieldset aria-describedby="approve-error">
          <legend>Decision *</legend>
          <div class="row">
            <label class="pick"
              ><input
                id="approve"
                type="radio"
                name="approve"
                [checked]="approve() === true"
                (change)="approve.set(true)"
              />Approve the new amount</label
            >
            <label class="pick"
              ><input
                type="radio"
                name="approve"
                [checked]="approve() === false"
                (change)="approve.set(false)"
              />Do not approve</label
            >
          </div>
          <span class="error" id="approve-error">{{ errors()['approve'] }}</span>
        </fieldset>
        <div class="field">
          <label for="decision-why">{{
            approve() === false ? 'Reason, which the vendor sees *' : 'Remark'
          }}</label>
          <input
            id="decision-why"
            maxlength="1000"
            autocomplete="off"
            aria-describedby="decision-why-error"
            [attr.aria-invalid]="errors()['why'] ? true : null"
            [formControl]="why"
          />
          <span class="error" id="decision-why-error">{{ errors()['why'] }}</span>
        </div>
        <div><button class="btn primary" type="submit">Save the decision</button></div>
      </form>
    }
    @if (job().mayWithdraw) {
      <div><button class="btn" type="button" (click)="ask()">Withdraw the job</button></div>
    }
    <p class="error" role="alert">{{ problem() }}</p>
    <vms-dialog
      dialogId="withdraw"
      heading="Withdraw the job"
      [open]="asking()"
      (closed)="asking.set(false)"
    >
      <form class="stack" (submit)="withdraw($event)" novalidate>
        <fieldset>
          <legend>What should happen?</legend>
          <div class="stack">
            @if (job().vendorId) {
              <label class="pick"
                ><input
                  type="radio"
                  name="permanent"
                  [checked]="!permanent()"
                  (change)="permanent.set(false)"
                />Give it to another vendor by hand</label
              >
            }
            <label class="pick"
              ><input
                type="radio"
                name="permanent"
                [checked]="permanent()"
                (change)="permanent.set(true)"
              />Withdraw it for good</label
            >
          </div>
        </fieldset>
        <div class="field">
          <label for="withdraw-reason">Reason, which the vendor sees *</label>
          <textarea
            id="withdraw-reason"
            rows="2"
            maxlength="1000"
            aria-required="true"
            aria-describedby="withdraw-error"
            [attr.aria-invalid]="errors()['withdraw'] ? true : null"
            [formControl]="reason"
          ></textarea>
          <span class="error" id="withdraw-error">{{ errors()['withdraw'] }}</span>
        </div>
        <div class="row">
          <button class="btn primary" type="submit">Withdraw</button>
          <button class="btn" type="button" (click)="asking.set(false)">Cancel</button>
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
    textarea {
      width: 100%;
    }
    .error:empty {
      display: none;
    }
    p,
    dd {
      overflow-wrap: anywhere;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ResultPanel {
  private readonly api = inject(JobsApi);
  readonly job = input.required<JobDetail>();
  readonly changed = output<string>();
  protected readonly pass = signal<boolean | null>(null);
  protected readonly approve = signal<boolean | null>(null);
  protected readonly permanent = signal(false);
  protected readonly asking = signal(false);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly remark = new FormControl('', { nonNullable: true });
  protected readonly due = new FormControl('', { nonNullable: true });
  protected readonly why = new FormControl('', { nonNullable: true });
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly bytes = size;

  protected async check(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const pass = this.pass();
    if (pass === null) {
      this.fail('pass', say('choose'), 'pass');
    } else if (!pass && this.remark.value.trim().length < 3) {
      this.fail('remark', say('reason'), 'remark');
    } else {
      await this.run(pass ? 'The check was saved.' : 'The job went back to the vendor.', 'check', {
        pass,
        remark: this.remark.value || null,
        dueOn: pass ? null : this.due.value || null,
      });
    }
  }

  protected async decide(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const approve = this.approve();
    if (approve === null) {
      this.fail('approve', say('choose'), 'approve');
    } else if (!approve && this.why.value.trim().length < 3) {
      this.fail('why', say('reason'), 'decision-why');
    } else {
      await this.run('The decision was saved and the vendor was told.', 'threshold', {
        approve,
        remark: this.why.value || null,
      });
    }
  }

  protected ask(): void {
    this.errors.set({});
    this.permanent.set(!this.job().vendorId);
    this.asking.set(true);
  }

  protected async withdraw(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    if (this.reason.value.trim().length < 3) {
      this.fail('withdraw', say('reason'), 'withdraw-reason');
      return;
    }
    this.asking.set(false);
    await this.run('The job was withdrawn.', 'withdraw', {
      reason: this.reason.value,
      permanent: this.permanent(),
    });
  }

  private fail(field: string, text: string, focus: string): void {
    this.errors.set({ [field]: text });
    document.getElementById(focus)?.focus();
  }

  private async run(done: string, action: string, body: object): Promise<void> {
    this.problem.set('');
    try {
      await this.api.post(`jobs/${this.job().key}/${action}`, {
        ...body,
        version: this.job().version,
      });
      this.pass.set(null);
      this.approve.set(null);
      for (const c of [this.remark, this.due, this.why, this.reason]) {
        c.setValue('');
      }
      this.changed.emit(done);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
      if (codeOf(error) === 'changed-elsewhere') {
        this.changed.emit('');
      }
    }
  }
}
