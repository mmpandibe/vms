import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ApplicationsApi, AssessmentView } from './applications-api';

/** The test of an application: files, result, and moving the date. */
@Component({
  selector: 'vms-assessment-panel',
  imports: [DatePipe, ReactiveFormsModule],
  template: `
    <section class="panel card" aria-labelledby="assessment-title">
      <h2 id="assessment-title">Assessment</h2>
      @if (!view().missing) {
        <dl class="facts">
          <dt>Test</dt>
          <dd>{{ view().test }}</dd>
          <dt>Assigned</dt>
          <dd>{{ view().assignedAt | date: 'dd-MMM-y' }}</dd>
          <dt>Due</dt>
          <dd>{{ view().due | date: 'dd-MMM-y' }}</dd>
          <dt>Sent by the vendor</dt>
          <dd>
            {{ view().submittedAt ? (view().submittedAt | date: 'dd-MMM-y, HH:mm') : 'Not yet' }}
          </dd>
          @if (view().result) {
            <dt>Result</dt>
            <dd>{{ view().result === 'pass' ? 'Passed' : 'Not passed' }}</dd>
          }
          @if (view().remarks) {
            <dt>Remarks</dt>
            <dd>{{ view().remarks }}</dd>
          }
          @for (rating of view().ratings; track rating.name) {
            <dt>{{ rating.name }}</dt>
            <dd>{{ rating.rating }} of 5</dd>
          }
        </dl>
        @if (view().files?.length) {
          <div class="row">
            @for (file of view().files; track file.kind) {
              <a
                class="btn"
                download
                [href]="'/api/applications/' + key() + '/files/' + file.kind"
                >{{ file.label }}</a
              >
            }
          </div>
        }
      } @else {
        <p>No test is assigned yet.</p>
      }
      @if (view().processes) {
        <div class="row">
          <label class="btn file" for="corrections">Add a list of corrections (Excel)</label>
          <input
            id="corrections"
            class="visually-hidden"
            type="file"
            accept=".xlsx"
            (change)="add($event)"
          />
        </div>
        <p class="small muted">The vendor can download it only when the test is not passed.</p>
      }
      @if (view().mayExtend || view().missing) {
        <form class="row ask" (submit)="save($event)" novalidate>
          @if (view().missing) {
            <div class="field">
              <label for="late-test">Test file</label>
              <select id="late-test" [formControl]="test">
                <option value="">Choose</option>
                @for (item of view().tests; track item.id) {
                  <option [value]="item.id">{{ item.name }}, version {{ item.versionNo }}</option>
                }
              </select>
            </div>
          }
          <div class="field">
            <label for="new-due">{{ view().missing ? 'Due date' : 'Move the due date to' }}</label>
            <input id="new-due" type="date" [formControl]="due" />
          </div>
          <button class="btn" type="submit">{{ view().missing ? 'Assign' : 'Move' }}</button>
        </form>
      }
      <p class="error" role="alert">{{ problem() }}</p>
    </section>
  `,
  styles: `
    .ask {
      align-items: flex-end;
    }
    .file:has(+ input:focus-visible) {
      outline: 2px solid var(--brand);
      outline-offset: 2px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssessmentPanel {
  private readonly api = inject(ApplicationsApi);
  readonly key = input.required<string>();
  readonly view = input.required<AssessmentView>();
  readonly changed = output<string>();
  protected readonly due = new FormControl('', { nonNullable: true });
  protected readonly test = new FormControl('', { nonNullable: true });
  protected readonly problem = signal('');

  protected async add(event: Event): Promise<void> {
    const field = event.target as HTMLInputElement;
    const file = field.files?.[0];
    field.value = '';
    if (file) {
      await this.run('The corrections were added.', () =>
        this.api.upload(`applications/${this.key()}/corrections`, file),
      );
    }
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    await this.run('The date was saved and the vendor was told.', () =>
      this.api.post(`applications/${this.key()}/test`, {
        testFileId: this.test.value || null,
        dueOn: this.due.value || null,
      }),
    );
  }

  private async run(done: string, work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    try {
      await work();
      this.changed.emit(done);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
