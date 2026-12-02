import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { JobOptions, JobsApi, Made, NEEDS, size } from './jobs-api';

interface Row {
  id: number;
  file: File;
  article: FormControl<string>;
  units: FormControl<string>;
  state: 'new' | 'sending' | 'done' | 'failed';
  text: string;
  key: string;
}

/** One or many files. Each makes a job and shows its own result. */
@Component({
  selector: 'vms-add-jobs',
  imports: [ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <p><a routerLink="/jobs">Jobs and allocation</a></p>
    <h1 id="title" tabindex="-1">Add files</h1>
    <p>Each file becomes a job, which the rules of the title allocate at once.</p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (options(); as o) {
      @if (!o.ownTitles.length) {
        <p>There is no open title that you manage. A BU Head adds titles under Customers.</p>
      } @else {
        <form
          class="panel card"
          aria-labelledby="common"
          [formGroup]="form"
          (submit)="send($event)"
          novalidate
        >
          <h2 id="common">For all files</h2>
          <div class="grid">
            <div class="field">
              <label for="job-title">Title *</label>
              <select
                id="job-title"
                aria-required="true"
                aria-describedby="job-title-error"
                [attr.aria-invalid]="errors()['job-title'] ? true : null"
                formControlName="title"
              >
                <option value="">Choose</option>
                @for (t of o.ownTitles; track t.id) {
                  <option [value]="t.id">{{ t.name }} ({{ t.customer }})</option>
                }
              </select>
              <span class="error" id="job-title-error">{{ errors()['job-title'] }}</span>
            </div>
            <div class="field">
              <label for="service">Service *</label>
              <select
                id="service"
                aria-required="true"
                aria-describedby="service-error"
                [attr.aria-invalid]="errors()['service'] ? true : null"
                formControlName="service"
                (change)="serviceChanged()"
              >
                <option value="">Choose</option>
                @for (s of o.services; track s.code) {
                  <option [value]="s.code">{{ s.name }}</option>
                }
              </select>
              <span class="error" id="service-error">{{ errors()['service'] }}</span>
            </div>
            <div class="field">
              <label for="unit">Counted in *</label>
              <select id="unit" aria-required="true" formControlName="unit">
                @for (u of units(); track u.code) {
                  <option [value]="u.code">{{ u.name }}</option>
                }
              </select>
            </div>
            <div class="field">
              <label for="due">Due date *</label>
              <input
                id="due"
                type="date"
                aria-required="true"
                aria-describedby="due-error"
                [attr.aria-invalid]="errors()['due'] ? true : null"
                formControlName="due"
              />
              <span class="error" id="due-error">{{ errors()['due'] }}</span>
            </div>
            <div class="field">
              <label for="priority">Priority *</label>
              <select id="priority" formControlName="priority">
                <option>High</option>
                <option>Medium</option>
                <option>Low</option>
              </select>
            </div>
          </div>
          <div class="row">
            <label class="btn file" for="files">Choose files</label>
            <input
              id="files"
              class="visually-hidden"
              type="file"
              multiple
              aria-describedby="files-hint files-error"
              (change)="choose($event)"
            />
          </div>
          <span class="small muted" id="files-hint"
            >Word, PDF, Excel, PowerPoint, XML, TeX, ePub, zip, PNG or JPEG. We scan each for
            viruses first.</span
          >
          <span class="error" id="files-error">{{ errors()['files'] }}</span>
          @if (rows().length) {
            <div class="scroll" tabindex="0" role="region" aria-labelledby="list">
              <h3 id="list">{{ rows().length }} {{ rows().length === 1 ? 'file' : 'files' }}</h3>
              <table class="table">
                <thead>
                  <tr>
                    <th scope="col">File</th>
                    <th scope="col">Article or chapter *</th>
                    <th scope="col">Amount *</th>
                    <th scope="col">Result</th>
                    <th scope="col">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of rows(); track row.id) {
                    <tr>
                      <th scope="row">{{ row.file.name }} ({{ bytes(row.file.size) }})</th>
                      <td>
                        <div class="field">
                          <input
                            [id]="'article-' + row.id"
                            autocomplete="off"
                            [attr.aria-label]="'Article or chapter of ' + row.file.name"
                            aria-required="true"
                            [attr.aria-describedby]="'result-' + row.id"
                            [formControl]="row.article"
                          />
                        </div>
                      </td>
                      <td>
                        <div class="field">
                          <input
                            [id]="'units-' + row.id"
                            inputmode="decimal"
                            autocomplete="off"
                            [attr.aria-label]="'Amount of ' + row.file.name"
                            aria-required="true"
                            [attr.aria-describedby]="'result-' + row.id"
                            [formControl]="row.units"
                          />
                        </div>
                      </td>
                      <td [id]="'result-' + row.id">
                        @if (row.state === 'sending') {
                          Sending
                        } @else if (row.state === 'failed') {
                          <span class="error">{{ row.text }}</span>
                        } @else if (row.state === 'done') {
                          <a [routerLink]="['/jobs', row.key]">{{ row.key }}</a>: {{ row.text }}
                        }
                      </td>
                      <td>
                        @if (row.state === 'new' || row.state === 'failed') {
                          <button class="btn" type="button" (click)="drop(row)">
                            Remove<span class="visually-hidden"> {{ row.file.name }}</span>
                          </button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
          <div>
            <button class="btn primary" type="submit" [attr.aria-disabled]="busy()">
              Send the files
            </button>
          </div>
        </form>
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
      grid-template-columns: repeat(auto-fit, minmax(min(180px, 100%), 1fr));
      gap: 8px 12px;
    }
    .ask {
      align-items: flex-end;
    }
    .error:empty {
      display: none;
    }
    th a,
    td a {
      display: inline-block;
      min-height: 24px;
      font-weight: 600;
      white-space: nowrap;
    }
    td .btn {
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
      margin: 4px 0;
      font-size: var(--text);
    }
    td .field {
      min-width: 90px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AddJobs {
  private readonly api = inject(JobsApi);
  private last = 0;
  protected readonly options = signal<JobOptions | null>(null);
  protected readonly rows = signal<Row[]>([]);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly bytes = size;
  protected readonly form = new FormGroup({
    title: new FormControl('', { nonNullable: true }),
    service: new FormControl('', { nonNullable: true }),
    unit: new FormControl('', { nonNullable: true }),
    due: new FormControl('', { nonNullable: true }),
    priority: new FormControl('Medium', { nonNullable: true }),
  });
  private readonly service = toSignal(this.form.controls.service.valueChanges, {
    initialValue: '',
  });
  protected readonly units = computed(
    () => this.options()?.services.find((s) => s.code === this.service())?.units ?? [],
  );

  constructor() {
    this.api.get<JobOptions>('jobs/options').then(
      (o) => this.options.set(o),
      (error: unknown) => this.problem.set(say(codeOf(error))),
    );
  }

  protected serviceChanged(): void {
    this.form.controls.unit.setValue(this.units()[0]?.code ?? '');
  }

  protected choose(event: Event): void {
    const input = event.target as HTMLInputElement;
    const added = [...(input.files ?? [])].map((file) => ({
      id: ++this.last,
      file,
      article: new FormControl(
        file.name
          .replace(/\.[^.]+$/, '')
          .replace(/[^A-Za-z0-9._-]+/g, '-')
          .replace(/^[^A-Za-z0-9]+/, '')
          .slice(0, 60),
        { nonNullable: true },
      ),
      units: new FormControl('', { nonNullable: true }),
      state: 'new' as const,
      text: '',
      key: '',
    }));
    input.value = '';
    this.rows.update((r) => [...r, ...added]);
    this.said.set(
      `${added.length} ${added.length === 1 ? 'file was' : 'files were'} added to the list.`,
    );
  }

  protected drop(row: Row): void {
    this.rows.update((r) => r.filter((x) => x !== row));
    document.getElementById('files')?.focus();
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }
    const v = this.form.getRawValue();
    const open = this.rows().filter((r) => r.state === 'new' || r.state === 'failed');
    this.errors.set({});
    this.said.set('');
    if (!v.title) {
      this.fail('job-title', say('choose'), 'job-title');
    } else if (!v.service) {
      this.fail('service', say('choose'), 'service');
    } else if (!v.due) {
      this.fail('due', say('due-day'), 'due');
    } else if (!open.length) {
      this.fail('files', 'Choose at least one file.', 'files');
    } else {
      this.busy.set(true);
      let done = 0;
      for (const row of open) {
        if (await this.sendOne(row, v)) {
          done++;
        }
      }
      this.busy.set(false);
      this.said.set(`${done} of ${open.length} files were sent.`);
      const wrong = this.rows().find((r) => r.state === 'failed');
      document.getElementById(wrong ? 'units-' + wrong.id : 'title')?.focus();
    }
  }

  private async sendOne(row: Row, v: Record<string, string>): Promise<boolean> {
    const units = Number(row.units.value.trim().replace(',', '.'));
    if (!(units > 0)) {
      this.set(row, 'failed', say('units'));
      return false;
    }
    this.set(row, 'sending', '');
    try {
      const made = await this.api.upload<Made>('jobs', row.file, {
        title: v['title'],
        service: v['service'],
        article: row.article.value,
        units: String(units),
        unit: v['unit'],
        due: v['due'],
        priority: v['priority'],
      });
      row.article.disable();
      row.units.disable();
      this.set(
        row,
        'done',
        made.vendor
          ? `Assigned to ${made.vendor}`
          : `Needs a person (${NEEDS[made.need ?? ''] ?? ''})`,
        made.key,
      );
      return true;
    } catch (error) {
      this.set(row, 'failed', say(codeOf(error)));
      return false;
    }
  }

  private set(row: Row, state: Row['state'], text: string, key = ''): void {
    this.rows.update((r) => r.map((x) => (x.id === row.id ? { ...x, state, text, key } : x)));
  }

  private fail(field: string, text: string, focus: string): void {
    this.errors.set({ [field]: text });
    document.getElementById(focus)?.focus();
  }
}
