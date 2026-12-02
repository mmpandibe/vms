import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { TextField } from '../../ui/text-field';

interface TestRow {
  id: string;
  name: string;
  service: string;
  unit: string | null;
  versionNo: number;
  attemptCount: number;
  activeFrom: string;
  retiredAt: string | null;
}

interface View {
  units: { id: string; name: string }[];
  services: { code: string; name: string }[];
  tests: TestRow[];
}

@Component({
  selector: 'vms-tests',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, TextField],
  template: `
    <h1 id="title" tabindex="-1">Test files</h1>
    <p>Tests for assessments of your business units. They must not contain personal data.</p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    <form class="panel card" aria-labelledby="new" (submit)="add($event)" novalidate>
      <h2 id="new">Add a test file</h2>
      <div class="grid">
        <vms-text-field
          fieldId="name"
          label="Name *"
          hint="The same name again makes a new version."
          [control]="name"
          [error]="errors()['name'] ?? ''"
        />
        <div class="field">
          <label for="service">Service *</label>
          <select
            id="service"
            aria-required="true"
            aria-describedby="service-error"
            [attr.aria-invalid]="errors()['service'] ? true : null"
            [formControl]="service"
          >
            <option value="">Choose</option>
            @for (item of view()?.services; track item.code) {
              <option [value]="item.code">{{ item.name }}</option>
            }
          </select>
          <span class="error" id="service-error">{{ errors()['service'] }}</span>
        </div>
        <div class="field">
          <label for="unit">Business unit *</label>
          <select
            id="unit"
            aria-required="true"
            aria-describedby="unit-error"
            [attr.aria-invalid]="errors()['unit'] ? true : null"
            [formControl]="unit"
          >
            <option value="">Choose</option>
            @for (item of view()?.units; track item.id) {
              <option [value]="item.id">{{ item.name }}</option>
            }
          </select>
          <span class="error" id="unit-error">{{ errors()['unit'] }}</span>
        </div>
        <div class="field">
          <label for="file">File *</label>
          <input
            id="file"
            type="file"
            accept=".pdf,.docx,.xlsx"
            aria-required="true"
            aria-describedby="file-hint file-error"
            [attr.aria-invalid]="errors()['file'] ? true : null"
            (change)="choose($event)"
          />
          <span class="small muted" id="file-hint">PDF, Word or Excel, up to 10 MB.</span>
          <span class="error" id="file-error">{{ errors()['file'] }}</span>
        </div>
      </div>
      <div>
        <button class="btn primary" type="submit" [attr.aria-disabled]="busy()">Add</button>
      </div>
    </form>
    <section class="panel card" aria-labelledby="list">
      <h2 id="list">Your test files</h2>
      <div class="scroll" tabindex="0" role="region" aria-labelledby="list">
        <table class="table">
          <thead>
            <tr>
              <th scope="col">Name</th>
              <th scope="col">Service</th>
              <th scope="col">Unit</th>
              <th scope="col">Used</th>
              <th scope="col">Since</th>
              <th scope="col">Actions</th>
            </tr>
          </thead>
          <tbody>
            @for (row of view()?.tests; track row.id) {
              <tr>
                <th scope="row">{{ row.name }}, version {{ row.versionNo }}</th>
                <td>{{ row.service }}</td>
                <td>{{ row.unit }}</td>
                <td>{{ row.attemptCount }} {{ row.attemptCount === 1 ? 'time' : 'times' }}</td>
                <td>{{ row.activeFrom | date: 'dd-MMM-y' }}</td>
                <td>
                  <div class="row">
                    <a class="btn" download [href]="'/api/tests/' + row.id + '/file'"
                      >Download<span class="visually-hidden"> {{ row.name }}</span></a
                    >
                    @if (row.retiredAt) {
                      <span>Retired {{ row.retiredAt | date: 'dd-MMM-y' }}</span>
                    } @else {
                      <button class="btn" type="button" (click)="retire(row)">
                        Retire<span class="visually-hidden"> {{ row.name }}</span>
                      </button>
                    }
                  </div>
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(220px, 100%), 1fr));
      gap: 6px 10px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Tests {
  private readonly http = inject(HttpClient);
  private file: File | null = null;
  protected readonly view = signal<View | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly busy = signal(false);
  protected readonly name = new FormControl('', { nonNullable: true });
  protected readonly service = new FormControl('', { nonNullable: true });
  protected readonly unit = new FormControl('', { nonNullable: true });

  constructor() {
    void this.load();
  }

  protected choose(event: Event): void {
    this.file = (event.target as HTMLInputElement).files?.[0] ?? null;
  }

  protected async add(event: Event): Promise<void> {
    event.preventDefault();
    const found: Record<string, string> = {};
    if (!this.name.value.trim()) found['name'] = say('name');
    if (!this.service.value) found['service'] = say('choose');
    if (!this.unit.value) found['unit'] = say('choose');
    if (!this.file) found['file'] = say('test-type');
    this.errors.set(found);
    const first = Object.keys(found)[0];
    if (first) {
      document.getElementById(first)?.focus();
      return;
    }
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    await this.run('The test file was added.', async () => {
      const file = this.file!;
      await firstValueFrom(
        this.http.put('/api/tests', file, {
          params: { name: this.name.value, service: this.service.value, unit: this.unit.value },
          headers: {
            'X-File-Name': encodeURIComponent(file.name),
            'Content-Type': 'application/octet-stream',
          },
        }),
      );
      this.name.setValue('');
      this.file = null;
      (document.getElementById('file') as HTMLInputElement).value = '';
    });
    this.busy.set(false);
  }

  protected retire(row: TestRow): Promise<void> {
    return this.run(`${row.name} was retired. Assessments that use it go on.`, () =>
      firstValueFrom(this.http.post(`/api/tests/${row.id}/retire`, {})),
    );
  }

  private async run(done: string, work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work();
      await this.load();
      this.said.set(done);
      document.getElementById('title')?.focus();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    try {
      this.view.set(await firstValueFrom(this.http.get<View>('/api/tests')));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
