import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { Rule, SetupApi, TitleView } from './setup-api';
import { TitleForm } from './title-form';

/** The ways that fit together. */
const WAYS: readonly { value: string; label: string }[] = [
  {
    value: 'auto|dedicated|round-robin',
    label: 'Automatic, dedicated vendors in turn (round robin)',
  },
  {
    value: 'auto|dedicated|primary-secondary',
    label: 'Automatic, dedicated vendors in order (primary, secondary)',
  },
  { value: 'auto|open|performance', label: 'Automatic, open pool by performance' },
  { value: 'manual|dedicated|by-hand', label: 'Manual, a Project Manager chooses' },
];

const QC: readonly { value: string; label: string }[] = [
  { value: 'none', label: 'No file' },
  { value: 'all', label: 'All files' },
  { value: 'random', label: 'Random files, on average one of' },
  { value: 'every', label: 'Every Xth file, X is' },
];

@Component({
  selector: 'vms-title',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, RouterLink, TitleForm],
  template: `
    @if (missing()) {
      <h1>Title not found</h1>
      <p>It does not exist, or it is not in your business unit.</p>
    }
    @if (view(); as v) {
      <p>
        <a routerLink="/customers">Customers</a>,
        <a [routerLink]="['/customers', v.customer.id]">{{ v.customer.name }}</a>
      </p>
      <div class="row">
        <h1 id="title" tabindex="-1">{{ v.name }}</h1>
        <span class="tag" [class.good]="v.isActive">{{ v.isActive ? 'Active' : 'Closed' }}</span>
        <span class="small muted">{{ v.code }}</span>
      </div>
      <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
      <vms-error-summary [message]="problem()" />
      <section class="panel card" aria-labelledby="rules">
        <h2 id="rules">Allocation and quality check</h2>
        <p>
          Rules allocate the files, never AI. Only vendors that the BU Head added to the customer
          can be chosen.
        </p>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="rules">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Service</th>
                <th scope="col">Allocation</th>
                <th scope="col">Vendors</th>
                <th scope="col">Quality check</th>
                <th scope="col">Version</th>
                @if (v.mayManage) {
                  <th scope="col">Actions</th>
                }
              </tr>
            </thead>
            <tbody>
              @for (s of v.services; track s.code) {
                <tr>
                  <th scope="row">{{ s.name }}</th>
                  @if (s.rule; as r) {
                    <td>{{ way(r) }}</td>
                    <td>
                      @for (x of r.vendors; track x.vendorId) {
                        {{ $index + 1 }}. {{ x.name ?? 'Vendor' }}<br />
                      } @empty {
                        {{ r.pool === 'open' ? 'All vendors of the customer' : 'None' }}
                      }
                    </td>
                    <td>{{ check(r) }}</td>
                    <td>{{ r.version }}, {{ r.effectiveFrom | date: 'dd-MMM-y' }}</td>
                  } @else {
                    <td colspan="4">No rule yet. Files need a person.</td>
                  }
                  @if (v.mayManage) {
                    <td>
                      <button class="btn" type="button" (click)="edit(s.code)">
                        {{ s.rule ? 'Change' : 'Set up'
                        }}<span class="visually-hidden"> the rule for {{ s.name }}</span>
                      </button>
                    </td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>
      @if (editing(); as s) {
        <form
          class="panel card"
          aria-labelledby="rule-form"
          [formGroup]="form"
          (submit)="save($event)"
          novalidate
        >
          <h2 id="rule-form" tabindex="-1">Rule for {{ s.name }}</h2>
          <fieldset aria-describedby="way-error">
            <legend>Allocation *</legend>
            <div class="stack">
              @for (w of ways; track w.value) {
                <label class="pick"
                  ><input
                    type="radio"
                    name="way"
                    [checked]="form.value.way === w.value"
                    (change)="form.controls.way.setValue(w.value)"
                    [attr.id]="$first ? 'way' : null"
                  />{{ w.label }}</label
                >
              }
            </div>
            <span class="error" id="way-error">{{ errors()['rule'] }}</span>
          </fieldset>
          @if (form.value.way?.startsWith('auto|dedicated')) {
            <fieldset aria-describedby="chosen-error">
              <legend>Vendors, in this order *</legend>
              <ol>
                @for (id of chosen(); track id) {
                  <li>
                    <span class="row">
                      <span>{{ vendorName(id) }}</span>
                      <button
                        class="btn"
                        type="button"
                        [attr.aria-disabled]="$first"
                        [id]="'up-' + id"
                        (click)="move($index, -1)"
                      >
                        Up<span class="visually-hidden">: {{ vendorName(id) }}</span>
                      </button>
                      <button
                        class="btn"
                        type="button"
                        [attr.aria-disabled]="$last"
                        [id]="'down-' + id"
                        (click)="move($index, 1)"
                      >
                        Down<span class="visually-hidden">: {{ vendorName(id) }}</span>
                      </button>
                      <button class="btn" type="button" (click)="drop(id)">
                        Remove<span class="visually-hidden">: {{ vendorName(id) }}</span>
                      </button>
                    </span>
                  </li>
                }
              </ol>
              @if (left().length) {
                <div class="row ask">
                  <div class="field">
                    <label for="more">Vendor</label>
                    <select id="more" formControlName="more" aria-describedby="chosen-error">
                      <option value="">Choose</option>
                      @for (x of left(); track x.vendorId) {
                        <option [value]="x.vendorId">{{ x.name ?? 'Vendor' }}</option>
                      }
                    </select>
                  </div>
                  <button class="btn" type="button" id="add-vendor" (click)="pick()">
                    Add to the list
                  </button>
                </div>
              } @else if (!chosen().length) {
                <p class="small">
                  No vendor was added to this customer for this service. The BU Head does this on
                  the page of the customer.
                </p>
              }
              <span class="error" id="chosen-error">{{ errors()['rule-vendors'] }}</span>
              <span class="visually-hidden" role="status">{{ moved() }}</span>
            </fieldset>
          }
          <div class="row ask">
            <div class="field">
              <label for="qc">Quality check</label>
              <select id="qc" formControlName="qc">
                @for (q of checks; track q.value) {
                  <option [value]="q.value">{{ q.label }}</option>
                }
              </select>
            </div>
            @if (form.value.qc === 'random' || form.value.qc === 'every') {
              <div class="field">
                <label for="every">Number of files *</label>
                <input
                  id="every"
                  inputmode="numeric"
                  autocomplete="off"
                  aria-required="true"
                  aria-describedby="every-error"
                  [attr.aria-invalid]="errors()['qc'] ? true : null"
                  formControlName="every"
                />
              </div>
            }
          </div>
          <span class="error" id="every-error">{{ errors()['qc'] }}</span>
          <div class="row">
            <button class="btn primary" type="submit">Save as a new version</button>
            <button class="btn" type="button" (click)="close()">Cancel</button>
          </div>
          @if (s.history.length) {
            <details>
              <summary>Earlier versions</summary>
              <ul>
                @for (r of s.history; track r.version) {
                  <li>
                    {{ r.version }}: {{ way(r) }}, {{ check(r) }},
                    {{ r.effectiveFrom | date: 'dd-MMM-y, HH:mm' }} to
                    {{ r.effectiveTo | date: 'dd-MMM-y, HH:mm' }}{{ r.by ? ', ' + r.by : '' }}
                  </li>
                }
              </ul>
            </details>
          }
        </form>
      }
      @if (v.options; as options) {
        <vms-title-form
          [options]="options"
          [title]="v"
          [mayChangePeople]="v.mayChangePeople"
          (saved)="saved()"
        />
      } @else {
        <section class="panel card" aria-labelledby="facts">
          <h2 id="facts">Settings</h2>
          <dl class="facts">
            <dt>Activity</dt>
            <dd>{{ v.activityName }}</dd>
            <dt>Complexity</dt>
            <dd>{{ v.complexity }}</dd>
            <dt>Project Manager</dt>
            <dd>{{ v.pmName ?? 'Unnamed' }}</dd>
            <dt>Account Manager</dt>
            <dd>{{ v.accountManager ? (v.accountManagerName ?? 'Unnamed') : 'None' }}</dd>
            <dt>Threshold</dt>
            <dd>{{ v.thresholdValue ? v.thresholdValue + ' ' + v.thresholdUnitName : 'None' }}</dd>
            <dt>Invoice</dt>
            <dd>{{ v.cycleName }}, alert {{ v.alertDays }} days before</dd>
          </dl>
        </section>
      }
    }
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
    ol,
    ul {
      margin: 0;
      padding-left: 22px;
    }
    li {
      padding: 2px 0;
    }
    summary {
      min-height: 24px;
      cursor: pointer;
    }
    td {
      min-width: 90px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Title {
  private readonly api = inject(SetupApi);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;
  protected readonly view = signal<TitleView | null>(null);
  protected readonly missing = signal(false);
  protected readonly service = signal('');
  protected readonly editing = computed(
    () => this.view()?.services.find((s) => s.code === this.service()) ?? null,
  );
  protected readonly chosen = signal<string[]>([]);
  protected readonly left = computed(() =>
    (this.editing()?.vendors ?? []).filter((v) => !this.chosen().includes(v.vendorId)),
  );
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly moved = signal('');
  protected readonly ways = WAYS;
  protected readonly checks = QC;
  protected readonly form = new FormGroup({
    way: new FormControl('', { nonNullable: true }),
    more: new FormControl('', { nonNullable: true }),
    qc: new FormControl('none', { nonNullable: true }),
    every: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  protected way(r: Rule): string {
    return WAYS.find((w) => w.value === [r.mode, r.pool, r.method].join('|'))?.label ?? r.method;
  }

  protected check(r: Rule): string {
    const label = QC.find((q) => q.value === r.qc)?.label ?? r.qc;
    return r.qcEvery ? `${label} ${r.qcEvery}` : label;
  }

  protected vendorName(id: string): string {
    const s = this.editing();
    return (
      (s?.vendors.find((v) => v.vendorId === id) ?? s?.rule?.vendors.find((v) => v.vendorId === id))
        ?.name ?? 'Vendor'
    );
  }

  protected edit(code: string): void {
    this.errors.set({});
    this.said.set('');
    this.service.set(code);
    const r = this.editing()?.rule;
    this.form.setValue({
      way: r ? [r.mode, r.pool, r.method].join('|') : '',
      more: '',
      qc: r?.qc ?? 'none',
      every: r?.qcEvery ? String(r.qcEvery) : '',
    });
    this.chosen.set(r ? r.vendors.filter((v) => v.inScope).map((v) => v.vendorId) : []);
    setTimeout(() => document.getElementById('rule-form')?.focus());
  }

  protected close(): void {
    this.service.set('');
    document.getElementById('title')?.focus();
  }

  protected pick(): void {
    const id = this.form.controls.more.value;
    if (id) {
      this.chosen.update((c) => [...c, id]);
      this.form.controls.more.setValue('');
      this.moved.set(`${this.vendorName(id)} is now number ${this.chosen().length}.`);
    }
    document.getElementById('more')?.focus();
  }

  protected drop(id: string): void {
    this.chosen.update((c) => c.filter((x) => x !== id));
    this.moved.set(`${this.vendorName(id)} was removed.`);
    setTimeout(() => document.getElementById('more')?.focus());
  }

  protected move(index: number, by: number): void {
    const list = [...this.chosen()];
    const to = index + by;
    if (to < 0 || to >= list.length) {
      return;
    }
    [list[index], list[to]] = [list[to], list[index]];
    this.chosen.set(list);
    this.moved.set(`${this.vendorName(list[to])} is now number ${to + 1}.`);
    // Moving the line in the page takes the focus away from its button.
    setTimeout(() => document.getElementById((by < 0 ? 'up-' : 'down-') + list[to])?.focus());
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const s = this.editing()!;
    const v = this.form.getRawValue();
    const [mode, pool, method] = v.way.split('|');
    const counted = v.qc === 'random' || v.qc === 'every';
    const every = Number(v.every);
    const dedicated = mode === 'auto' && pool === 'dedicated';
    if (!v.way) {
      this.fail('rule', 'way');
    } else if (dedicated && !this.chosen().length) {
      this.fail('rule-vendors', 'more');
    } else if (counted && !(Number.isInteger(every) && every >= 2 && every <= 100)) {
      this.fail('qc', 'every');
    } else {
      this.problem.set('');
      try {
        await this.api.put(`titles/${this.id}/rules/${s.code}`, {
          mode,
          pool,
          method,
          qc: v.qc,
          qcEvery: counted ? every : null,
          vendors: dedicated ? this.chosen() : [],
          version: s.rule?.version ?? 0,
        });
        await this.load();
        this.service.set('');
        this.said.set(`${s.name}: the rule was saved.`);
        document.getElementById('title')?.focus();
      } catch (error) {
        this.problem.set(say(codeOf(error)));
        if (codeOf(error) === 'changed-elsewhere') {
          await this.load();
          this.service.set('');
        }
      }
    }
  }

  protected async saved(): Promise<void> {
    await this.load();
    this.said.set('The settings were saved.');
    document.getElementById('title')?.focus();
  }

  private fail(code: string, focus: string): void {
    this.errors.set({ [code]: say(code) });
    document.getElementById(focus)?.focus();
  }

  private async load(): Promise<void> {
    try {
      this.view.set(await this.api.get<TitleView>('titles/' + this.id));
    } catch {
      this.missing.set(true);
    }
  }
}
