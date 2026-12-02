import {
  ChangeDetectionStrategy,
  Component,
  OnChanges,
  SimpleChanges,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { Options, SetupApi, TitleView, fieldsOf } from './setup-api';

const FIELDS = [
  'activity',
  'code',
  'name',
  'complexity',
  'pm',
  'accountManager',
  'threshold',
  'cycle',
  'alertDays',
];

/** Adds or changes a title. */
@Component({
  selector: 'vms-title-form',
  imports: [ErrorSummary, ReactiveFormsModule],
  template: `
    <form
      class="panel card"
      aria-labelledby="title-form"
      [formGroup]="form"
      (submit)="save($event)"
      novalidate
    >
      <h2 id="title-form">{{ isNew() ? 'Add a title' : 'Settings' }}</h2>
      <vms-error-summary [message]="problem()" />
      <div class="grid">
        <div class="field">
          <label for="activity">Activity *</label>
          <select
            id="activity"
            aria-required="true"
            aria-describedby="activity-error"
            [attr.aria-invalid]="errors()['activity'] ? true : null"
            formControlName="activity"
          >
            <option value="">Choose</option>
            @for (item of options().activities; track item.code) {
              <option [value]="item.code">{{ item.name }}</option>
            }
          </select>
          <span class="error" id="activity-error">{{ errors()['activity'] }}</span>
        </div>
        @if (isNew()) {
          <div class="field">
            <label for="code">Code *</label>
            <input
              id="code"
              type="text"
              autocomplete="off"
              aria-required="true"
              aria-describedby="code-error"
              [attr.aria-invalid]="errors()['code'] ? true : null"
              formControlName="code"
            />
            <span class="error" id="code-error">{{ errors()['code'] }}</span>
          </div>
        }
        <div class="field">
          <label for="name">Name *</label>
          <input
            id="name"
            type="text"
            autocomplete="off"
            aria-required="true"
            aria-describedby="name-error"
            [attr.aria-invalid]="errors()['name'] ? true : null"
            formControlName="name"
          />
          <span class="error" id="name-error">{{ errors()['name'] }}</span>
        </div>
        <div class="field">
          <label for="complexity">Complexity *</label>
          <select
            id="complexity"
            aria-required="true"
            aria-describedby="complexity-error"
            [attr.aria-invalid]="errors()['complexity'] ? true : null"
            formControlName="complexity"
          >
            <option value="">Choose</option>
            <option value="1">1 easy</option>
            <option value="2">2 medium</option>
            <option value="3">3 difficult</option>
          </select>
          <span class="error" id="complexity-error">{{ errors()['complexity'] }}</span>
        </div>
        <div class="field">
          <label for="pm">Project Manager *</label>
          <select
            id="pm"
            aria-required="true"
            aria-describedby="pm-error"
            [attr.aria-invalid]="errors()['pm'] ? true : null"
            formControlName="pm"
          >
            <option value="">Choose</option>
            @for (item of options().pms; track item.id) {
              <option [value]="item.id">{{ item.name ?? 'Unnamed' }}</option>
            }
          </select>
          <span class="error" id="pm-error">{{ errors()['pm'] }}</span>
        </div>
        <div class="field">
          <label for="accountManager">Account Manager</label>
          <select
            id="accountManager"
            aria-describedby="accountManager-error"
            [attr.aria-invalid]="errors()['accountManager'] ? true : null"
            formControlName="accountManager"
          >
            <option value="">None</option>
            @for (item of options().managers; track item.id) {
              <option [value]="item.id">{{ item.name ?? 'Unnamed' }}</option>
            }
          </select>
          <span class="error" id="accountManager-error">{{ errors()['accountManager'] }}</span>
        </div>
        <div class="field">
          <label for="threshold">Threshold</label>
          <input
            id="threshold"
            type="text"
            autocomplete="off"
            inputmode="decimal"
            aria-describedby="threshold-error"
            [attr.aria-invalid]="errors()['threshold'] ? true : null"
            formControlName="thresholdValue"
          />
          <span class="error" id="threshold-error">{{ errors()['threshold'] }}</span>
        </div>
        <div class="field">
          <label for="thresholdUnit">Threshold counted in</label>
          <select
            id="thresholdUnit"
            aria-describedby="thresholdUnit-error"
            [attr.aria-invalid]="errors()['thresholdUnit'] ? true : null"
            formControlName="thresholdUnit"
          >
            <option value="">No threshold</option>
            @for (item of options().units; track item.code) {
              <option [value]="item.code">{{ item.name }}</option>
            }
          </select>
          <span class="error" id="thresholdUnit-error">{{ errors()['thresholdUnit'] }}</span>
        </div>
        <div class="field">
          <label for="cycle">Invoice *</label>
          <select
            id="cycle"
            aria-required="true"
            aria-describedby="cycle-error"
            [attr.aria-invalid]="errors()['cycle'] ? true : null"
            formControlName="cycle"
          >
            <option value="">Choose</option>
            @for (item of options().cycles; track item.code) {
              <option [value]="item.code">{{ item.name }}</option>
            }
          </select>
          <span class="error" id="cycle-error">{{ errors()['cycle'] }}</span>
        </div>
        <div class="field">
          <label for="alertDays">Alert, days before the invoice is due *</label>
          <input
            id="alertDays"
            type="text"
            autocomplete="off"
            inputmode="numeric"
            aria-required="true"
            aria-describedby="alertDays-error"
            [attr.aria-invalid]="errors()['alertDays'] ? true : null"
            formControlName="alertDays"
          />
          <span class="error" id="alertDays-error">{{ errors()['alertDays'] }}</span>
        </div>
      </div>
      @if (!isNew()) {
        <label class="pick" for="active"
          ><input id="active" type="checkbox" formControlName="isActive" />New files can come
          in</label
        >
        @if (!mayChangePeople()) {
          <p class="small muted">
            Only the BU Head changes who the Project Manager and the Account Manager are.
          </p>
        }
      }
      <div>
        <button class="btn primary" type="submit">
          {{ isNew() ? 'Add the title' : 'Save the settings' }}
        </button>
      </div>
      <p class="small muted">
        PM and BU mean Project Manager and business unit. The threshold is the agreed amount for one
        file.
      </p>
    </form>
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
    th a {
      display: inline-block;
      min-height: 24px;
      font-weight: 600;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TitleForm implements OnChanges {
  private readonly api = inject(SetupApi);
  readonly options = input.required<Options>();
  readonly customerId = input<string>('');
  readonly title = input<TitleView | null>(null);
  readonly mayChangePeople = input(true);
  readonly saved = output<string>();
  protected readonly isNew = (): boolean => !this.title();
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly form = new FormGroup({
    activity: new FormControl('', { nonNullable: true }),
    code: new FormControl('', { nonNullable: true }),
    name: new FormControl('', { nonNullable: true }),
    complexity: new FormControl('', { nonNullable: true }),
    pm: new FormControl('', { nonNullable: true }),
    accountManager: new FormControl('', { nonNullable: true }),
    thresholdUnit: new FormControl('', { nonNullable: true }),
    thresholdValue: new FormControl('', { nonNullable: true }),
    cycle: new FormControl('MONTH', { nonNullable: true }),
    alertDays: new FormControl('1', { nonNullable: true }),
    isActive: new FormControl(true, { nonNullable: true }),
  });

  ngOnChanges(changes: SimpleChanges): void {
    const t = this.title();
    if (t && changes['title']) {
      this.form.setValue({
        activity: t.activity,
        code: t.code,
        name: t.name,
        complexity: String(t.complexity),
        pm: t.pm,
        accountManager: t.accountManager ?? '',
        thresholdUnit: t.thresholdUnit ?? '',
        thresholdValue: t.thresholdValue === null ? '' : String(t.thresholdValue),
        cycle: t.cycle,
        alertDays: String(t.alertDays),
        isActive: t.isActive,
      });
    }
    for (const c of [this.form.controls.pm, this.form.controls.accountManager]) {
      if (this.mayChangePeople()) {
        c.enable();
      } else {
        c.disable();
      }
    }
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    this.problem.set('');
    const v = this.form.getRawValue();
    const amount = Number(v.thresholdValue.trim().replace(',', '.'));
    const days = Number(v.alertDays);
    const body = {
      activity: v.activity,
      code: v.code,
      name: v.name,
      complexity: Number(v.complexity) || null,
      pm: v.pm || null,
      accountManager: v.accountManager || null,
      thresholdUnit: v.thresholdUnit || null,
      thresholdValue: v.thresholdValue.trim() ? (Number.isFinite(amount) ? amount : -1) : null,
      cycle: v.cycle,
      alertDays: v.alertDays.trim() && Number.isInteger(days) ? days : null,
      isActive: v.isActive,
      version: this.title()?.version ?? null,
    };
    try {
      const t = this.title();
      if (t) {
        await this.api.put('titles/' + t.id, body);
        this.saved.emit(t.id);
      } else {
        const { id } = await this.api.post<{ id: string }>(
          `customers/${this.customerId()}/titles`,
          body,
        );
        this.saved.emit(id);
      }
    } catch (error) {
      const fields = fieldsOf(error);
      if (fields) {
        this.errors.set(fields);
        const first = FIELDS.find((f) => fields[f]);
        setTimeout(() => document.getElementById(first ?? '')?.focus());
      } else {
        this.problem.set(say(codeOf(error)));
      }
    }
  }
}
