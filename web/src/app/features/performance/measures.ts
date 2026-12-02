import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { PerformanceApi } from './performance-api';

interface View {
  from: string;
  to: string;
  units: { id: string; name: string }[];
  rows: { code: string; name: string; who: string; items: number; averageDays: number | null }[];
}

/** Average days per stage (KPI-04). */
@Component({
  selector: 'vms-measures',
  imports: [ErrorSummary, ReactiveFormsModule],
  template: `
    <h1 id="title" tabindex="-1">Onboarding measures</h1>
    <p>Average calendar days in each stage. What was finished in the period counts.</p>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="filter">
      <h2 id="filter" class="visually-hidden">Filter</h2>
      <form class="filters" role="search" [formGroup]="form" (submit)="find($event)">
        <div class="field">
          <label for="from">From</label>
          <input id="from" type="date" formControlName="from" />
        </div>
        <div class="field">
          <label for="to">To</label>
          <input id="to" type="date" formControlName="to" />
        </div>
        <div class="field">
          <label for="unit">Business unit</label>
          <select id="unit" formControlName="unit">
            <option value="">All of yours</option>
            @for (u of data()?.units; track u.id) {
              <option [value]="u.id">{{ u.name }}</option>
            }
          </select>
        </div>
        <div class="row">
          <button class="btn" type="submit">Show</button>
        </div>
      </form>
    </section>
    @if (data(); as d) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found" tabindex="-1">Average days per stage</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Measure</th>
                <th scope="col">Responsible</th>
                <th scope="col">Finished</th>
                <th scope="col">Average days</th>
              </tr>
            </thead>
            <tbody>
              @for (r of d.rows; track r.code) {
                <tr>
                  <th scope="row">{{ r.name }}</th>
                  <td>{{ r.who }}</td>
                  <td>{{ r.items }}</td>
                  <td>{{ r.averageDays ?? 'None' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>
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
export class Measures {
  private readonly api = inject(PerformanceApi);
  protected readonly data = signal<View | null>(null);
  protected readonly problem = signal('');
  protected readonly form = new FormGroup({
    from: new FormControl('', { nonNullable: true }),
    to: new FormControl('', { nonNullable: true }),
    unit: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  protected async find(event: Event): Promise<void> {
    event.preventDefault();
    if (await this.load()) {
      setTimeout(() => document.getElementById('found')?.focus());
    }
  }

  private async load(): Promise<boolean> {
    this.problem.set('');
    const v = this.form.getRawValue();
    try {
      const data = await this.api.post<View>('performance/measures', {
        from: v.from || null,
        to: v.to || null,
        unit: v.unit || null,
      });
      this.data.set(data);
      this.form.patchValue({ from: data.from, to: data.to });
      return true;
    } catch (error) {
      this.problem.set(say(codeOf(error)));
      return false;
    }
  }
}
