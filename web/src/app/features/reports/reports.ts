import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { saveFile } from '../../core/save-file';
import { ErrorSummary } from '../../ui/error-summary';
import { Item } from '../jobs/jobs-api';

interface Table {
  name: string;
  columns: string[];
  rows: string[][];
}

@Component({
  selector: 'vms-reports',
  imports: [ErrorSummary, ReactiveFormsModule],
  template: `
    <h1 id="title" tabindex="-1">Reports</h1>
    <p>Reports hold counts and no names of people. They show what your role may see.</p>
    <vms-error-summary [message]="problem()" />
    @if (reports().length) {
      <section class="panel card" aria-labelledby="choose">
        <h2 id="choose" class="visually-hidden">Choose a report</h2>
        <form class="filters" [formGroup]="form" (submit)="show($event)">
          <div class="field">
            <label for="report">Report</label>
            <select id="report" formControlName="report">
              @for (r of reports(); track r.code) {
                <option [value]="r.code">{{ r.name }}</option>
              }
            </select>
          </div>
          <div class="field">
            <label for="from">From</label>
            <input id="from" type="date" formControlName="from" />
          </div>
          <div class="field">
            <label for="to">To</label>
            <input id="to" type="date" formControlName="to" />
          </div>
          <div class="row">
            <button class="btn primary" type="submit">Show</button>
            <button class="btn" type="button" (click)="csv()">Save as CSV</button>
          </div>
        </form>
      </section>
    }
    @if (table(); as t) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found" tabindex="-1">{{ t.name }}</h2>
        @if (t.rows.length) {
          <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
            <table class="table">
              <thead>
                <tr>
                  @for (c of t.columns; track $index) {
                    <th scope="col">{{ c }}</th>
                  }
                </tr>
              </thead>
              <tbody>
                @for (row of t.rows; track $index) {
                  <tr>
                    @for (cell of row; track $index) {
                      @if ($first) {
                        <th scope="row">{{ cell }}</th>
                      } @else {
                        <td>{{ cell }}</td>
                      }
                    }
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else {
          <p>Nothing in this period.</p>
        }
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
    .num {
      text-align: right;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Reports {
  private readonly api = inject(Api);
  protected readonly reports = signal<Item[]>([]);
  protected readonly table = signal<Table | null>(null);
  protected readonly problem = signal('');
  protected readonly form = new FormGroup({
    report: new FormControl('', { nonNullable: true }),
    from: new FormControl('', { nonNullable: true }),
    to: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    this.api.get<{ from: string; to: string; reports: Item[] }>('reports').then(
      (r) => {
        this.reports.set(r.reports);
        this.form.setValue({ report: r.reports[0]?.code ?? '', from: r.from, to: r.to });
      },
      (error: unknown) => this.problem.set(say(codeOf(error))),
    );
  }

  protected async show(event: Event): Promise<void> {
    event.preventDefault();
    await this.run(async (url, body) => {
      this.table.set(await this.api.post<Table>(url, body));
      setTimeout(() => document.getElementById('found')?.focus());
    });
  }

  protected async csv(): Promise<void> {
    await this.run(async (url, body) => {
      saveFile(await this.api.file(url + '/csv', body), this.form.value.report + '.csv');
    });
  }

  private async run(work: (url: string, body: object) => Promise<void>): Promise<void> {
    this.problem.set('');
    const v = this.form.getRawValue();
    try {
      await work('reports/' + v.report, { from: v.from || null, to: v.to || null });
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
