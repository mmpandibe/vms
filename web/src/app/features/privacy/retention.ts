import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';

interface Rule {
  code: string;
  groupCode: string;
  trigger: string;
  months: number;
  data: string;
  approvedAt: string | null;
  approvedBy: string | null;
  changedBy: string | null;
  isRun: boolean;
}

/** How long records are kept (PRV-04). */
@Component({
  selector: 'vms-retention',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <p><a routerLink="/privacy/requests">Privacy requests</a></p>
    <h1 id="title" tabindex="-1">Retention rules</h1>
    <p>
      A Technology Admin changes a period, and the CEO approves it in place of a DPO. Only approved
      rules delete anything. A lawyer or DPO must check them before real data is used.
    </p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (rules(); as list) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found">{{ list.length }} rules</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Rule</th>
                <th scope="col">Data</th>
                <th scope="col">Months</th>
                <th scope="col">Approved</th>
                <th scope="col">Deletes by itself</th>
                <th scope="col"><span class="visually-hidden">Actions</span></th>
              </tr>
            </thead>
            <tbody>
              @for (r of list; track r.code) {
                <tr>
                  <th scope="row">{{ r.code }}</th>
                  <td>{{ r.data }}</td>
                  <td>{{ r.months }}</td>
                  <td>
                    @if (r.approvedAt) {
                      {{ r.approvedAt | date: 'dd-MMM-y'
                      }}{{ r.approvedBy ? ', ' + r.approvedBy : '' }}
                    } @else {
                      <span class="tag warn">Not approved</span>
                    }
                  </td>
                  <td>{{ r.isRun ? 'Yes, when approved' : 'Not yet' }}</td>
                  <td>
                    <span class="row">
                      @if (mayChange()) {
                        <button class="btn" type="button" (click)="edit(r)">
                          Change<span class="visually-hidden"> {{ r.code }}</span>
                        </button>
                      }
                      @if (mayApprove() && !r.approvedAt) {
                        <button class="btn" type="button" (click)="approve(r)">
                          Approve<span class="visually-hidden"> {{ r.code }}</span>
                        </button>
                      }
                    </span>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>
    }
    @if (editing(); as r) {
      <form class="panel card" aria-labelledby="edit-title" (submit)="save($event)" novalidate>
        <h2 id="edit-title" tabindex="-1">Change {{ r.code }}</h2>
        <div class="field narrow">
          <label for="months">Months *</label>
          <input
            id="months"
            type="number"
            inputmode="numeric"
            min="1"
            max="240"
            aria-describedby="months-error"
            [attr.aria-invalid]="error() ? true : null"
            [formControl]="months"
          />
          <span class="error" id="months-error">{{ error() }}</span>
        </div>
        <div class="row">
          <button class="btn primary" type="submit">Save</button>
          <button class="btn" type="button" (click)="editing.set(null)">Cancel</button>
        </div>
      </form>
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
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RetentionRules {
  private readonly api = inject(Api);
  protected readonly rules = signal<Rule[] | null>(null);
  protected readonly mayChange = signal(false);
  protected readonly mayApprove = signal(false);
  protected readonly editing = signal<Rule | null>(null);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly error = signal('');
  protected readonly months = new FormControl<number | null>(null);

  constructor() {
    void this.load();
  }

  protected edit(r: Rule): void {
    this.error.set('');
    this.months.setValue(r.months);
    this.editing.set(r);
    setTimeout(() => document.getElementById('edit-title')?.focus());
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const r = this.editing()!;
    this.error.set('');
    try {
      await this.api.put('privacy/retention/' + r.code, { months: this.months.value });
      this.editing.set(null);
      await this.load();
      this.said.set(`${r.code} was changed and needs a new approval.`);
      setTimeout(() => document.getElementById('title')?.focus());
    } catch (error) {
      this.error.set(say(codeOf(error)));
      document.getElementById('months')?.focus();
    }
  }

  protected async approve(r: Rule): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await this.api.post(`privacy/retention/${r.code}/approve`);
      await this.load();
      this.said.set(`${r.code} was approved.`);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    try {
      const v = await this.api.get<{ mayChange: boolean; mayApprove: boolean; rules: Rule[] }>(
        'privacy/retention',
      );
      this.rules.set(v.rules);
      this.mayChange.set(v.mayChange);
      this.mayApprove.set(v.mayApprove);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
