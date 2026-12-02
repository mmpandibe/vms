import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { PerformanceApi, RuleRow } from './performance-api';

/** Score rules per customer (KPI-03). */
@Component({
  selector: 'vms-score-rules',
  imports: [ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <p><a routerLink="/performance">Vendor performance</a></p>
    <h1 id="title" tabindex="-1">Score rules of customers</h1>
    <p>
      The standard rule counts 365 days, needs 5 files and gives every part the weight 1. A customer
      can have its own rule, which the open pool of its titles then uses. Vendors see the rule.
    </p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (rows(); as list) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found">{{ list.length }} {{ list.length === 1 ? 'customer' : 'customers' }}</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Customer</th>
                <th scope="col">Rule</th>
                <th scope="col">Days</th>
                <th scope="col">Least files</th>
                <th scope="col">On time</th>
                <th scope="col">Positive</th>
                <th scope="col">Negative</th>
                <th scope="col">Customer negative</th>
                <th scope="col"><span class="visually-hidden">Change</span></th>
              </tr>
            </thead>
            <tbody>
              @for (r of list; track r.id) {
                <tr>
                  <th scope="row">{{ r.name }}</th>
                  <td>
                    {{ r.isOwn ? 'Own, version ' + r.version : 'Standard'
                    }}{{ r.ownFilesOnly ? ', only its files' : '' }}
                  </td>
                  <td>{{ r.periodDays }}</td>
                  <td>{{ r.minFiles }}</td>
                  <td>{{ r.tat }}</td>
                  <td>{{ r.positive }}</td>
                  <td>{{ r.negative }}</td>
                  <td>{{ r.customerNegative }}</td>
                  <td>
                    <button class="btn" type="button" (click)="open(r)">
                      Change<span class="visually-hidden"> the rule of {{ r.name }}</span>
                    </button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>
    }
    @if (editing(); as r) {
      <form
        class="panel card"
        aria-labelledby="edit-title"
        [formGroup]="form"
        (submit)="save($event)"
        novalidate
      >
        <h2 id="edit-title" tabindex="-1">Rule of {{ r.name }}</h2>
        <div class="grid">
          <div class="field">
            <label for="periodDays">Days that count *</label>
            <input
              id="periodDays"
              type="number"
              inputmode="decimal"
              min="30"
              max="365"
              step="1"
              formControlName="periodDays"
            />
          </div>
          <div class="field">
            <label for="minFiles">Least files for a score *</label>
            <input
              id="minFiles"
              type="number"
              inputmode="decimal"
              min="1"
              max="1000"
              step="1"
              formControlName="minFiles"
            />
          </div>
          <div class="field">
            <label for="tat">Weight of on time *</label>
            <input
              id="tat"
              type="number"
              inputmode="decimal"
              min="0"
              max="2"
              step="0.01"
              formControlName="tat"
            />
          </div>
          <div class="field">
            <label for="positive">Weight of positive *</label>
            <input
              id="positive"
              type="number"
              inputmode="decimal"
              min="0"
              max="2"
              step="0.01"
              formControlName="positive"
            />
          </div>
          <div class="field">
            <label for="negative">Weight of negative *</label>
            <input
              id="negative"
              type="number"
              inputmode="decimal"
              min="0"
              max="2"
              step="0.01"
              formControlName="negative"
            />
          </div>
          <div class="field">
            <label for="customerNegative">Weight of customer negative *</label>
            <input
              id="customerNegative"
              type="number"
              inputmode="decimal"
              min="0"
              max="2"
              step="0.01"
              formControlName="customerNegative"
            />
          </div>
        </div>
        <label class="pick"
          ><input type="checkbox" formControlName="ownFilesOnly" />Only files of this customer
          count</label
        >
        <p class="error" id="rule-error" role="alert">{{ error() }}</p>
        <div class="row">
          <button class="btn primary" type="submit">Save the rule</button>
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
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ScoreRules {
  private readonly api = inject(PerformanceApi);
  protected readonly rows = signal<RuleRow[] | null>(null);
  protected readonly editing = signal<RuleRow | null>(null);
  protected readonly problem = signal('');
  protected readonly error = signal('');
  protected readonly said = signal('');
  protected readonly form = new FormGroup({
    periodDays: new FormControl<number | null>(null),
    minFiles: new FormControl<number | null>(null),
    ownFilesOnly: new FormControl(false, { nonNullable: true }),
    tat: new FormControl<number | null>(null),
    positive: new FormControl<number | null>(null),
    negative: new FormControl<number | null>(null),
    customerNegative: new FormControl<number | null>(null),
  });

  constructor() {
    void this.load();
  }

  protected open(r: RuleRow): void {
    this.error.set('');
    this.said.set('');
    this.form.patchValue(r);
    this.editing.set(r);
    setTimeout(() => document.getElementById('edit-title')?.focus());
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const r = this.editing()!;
    this.error.set('');
    try {
      await this.api.put('performance/rules/' + r.id, {
        ...this.form.getRawValue(),
        version: r.version,
      });
      this.editing.set(null);
      await this.load();
      this.said.set('The rule was saved.');
      setTimeout(() => document.getElementById('title')?.focus());
    } catch (error) {
      const code = codeOf(error);
      this.error.set(say(code === 'failed' ? 'rule-values' : code));
      document.getElementById('periodDays')?.focus();
      if (code === 'changed-elsewhere') {
        await this.load();
      }
    }
  }

  private async load(): Promise<void> {
    try {
      this.rows.set(await this.api.get<RuleRow[]>('performance/rules'));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
