import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { AiItem, ApplicationsApi } from './applications-api';

const NAMES: Readonly<Record<string, string>> = {
  'AI-02': 'Summary of the application',
  'AI-03': 'Match with the service',
  'AI-04': 'Suggested evaluation of the test',
};
const FIELDS: Readonly<Record<string, string>> = {
  summary: 'Summary',
  notFound: 'Not found in the form',
  matching: 'Matches',
  gaps: 'Gaps',
  otherServices: 'Services named',
  errors: 'Errors found',
  comment: 'Comment',
};

/** Suggestions for the reviewer. They are labelled, and nothing follows from them by itself. */
@Component({
  selector: 'vms-ai-help',
  template: `
    <section class="panel card" aria-labelledby="ai-title">
      <h2 id="ai-title" tabindex="-1">AI help (suggestions)</h2>
      @if (!allowed()) {
        <p>The vendor has not allowed AI for the review. Please review as usual.</p>
      } @else {
        <p class="small muted">
          Based on the submitted form and files. Name, gender, age and address are not used. A
          person decides.
        </p>
        <p class="error" role="alert">{{ problem() }}</p>
        @for (item of items(); track item.purpose) {
          <div class="item">
            <div class="row between">
              <h3>{{ names[item.purpose] }}</h3>
              @if (item.state !== 'Requested') {
                <button class="btn" type="button" (click)="ask(item.purpose)">
                  {{ item.state ? 'Ask again' : 'Ask AI'
                  }}<span class="visually-hidden">: {{ names[item.purpose] }}</span>
                </button>
              }
            </div>
            @switch (item.state) {
              @case (null) {}
              @case ('Requested') {
                <p role="status">AI is working on it.</p>
                <progress [attr.aria-label]="names[item.purpose]"></progress>
              }
              @case ('Failed') {
                <p>AI is not available, please continue manually.</p>
              }
              @case ('Expired') {
                <p>The suggestion has expired.</p>
              }
              @default {
                <dl class="facts">
                  @for (value of item.values; track value.field) {
                    <dt>{{ fields[value.field] ?? value.field }}</dt>
                    <dd>
                      {{ value.value }}
                      <span class="small muted"
                        >({{ value.evidence }}{{ value.isUnsure ? ', not sure' : '' }})</span
                      >
                    </dd>
                  }
                </dl>
                @if (hasRatings(item)) {
                  <div>
                    <button class="btn" type="button" (click)="use.emit(item.ratings)">
                      Copy the suggested ratings into my form
                    </button>
                  </div>
                }
                @if (item.state === 'Ready' && item.purpose !== 'AI-04') {
                  <div class="row">
                    <span class="small muted">Was this useful?</span>
                    <button class="btn" type="button" (click)="judge(item.purpose, true)">
                      Yes<span class="visually-hidden">, {{ names[item.purpose] }} was useful</span>
                    </button>
                    <button class="btn" type="button" (click)="judge(item.purpose, false)">
                      No<span class="visually-hidden"
                        >, {{ names[item.purpose] }} was not useful</span
                      >
                    </button>
                  </div>
                } @else if (item.purpose !== 'AI-04') {
                  <p class="small muted">
                    {{ item.state === 'Rejected' ? 'Marked as not useful.' : 'Marked as useful.' }}
                  </p>
                }
              }
            }
          </div>
        }
      }
    </section>
  `,
  styles: `
    .item {
      padding: 4px 0;
      border-top: 1px solid var(--line);
      border-left: 3px solid var(--ai);
      padding-left: 8px;
    }
    h3 {
      margin: 0;
      font-size: var(--text);
    }
    progress {
      width: 100%;
      accent-color: var(--brand);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AiHelp {
  private readonly api = inject(ApplicationsApi);
  readonly key = input.required<string>();
  readonly allowed = input.required<boolean>();
  readonly items = input.required<AiItem[]>();
  readonly changed = output();
  readonly use = output<Record<string, number>>();
  protected readonly problem = signal('');
  protected readonly names = NAMES;
  protected readonly fields = FIELDS;

  protected hasRatings(item: AiItem): boolean {
    return Object.keys(item.ratings).length > 0;
  }

  protected ask(purpose: string): Promise<void> {
    return this.run(() => this.api.post(`applications/${this.key()}/ai/${purpose}`));
  }

  protected judge(purpose: string, useful: boolean): Promise<void> {
    return this.run(() => this.api.put(`applications/${this.key()}/ai/${purpose}`, { useful }));
  }

  private async run(work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    try {
      await work();
      this.changed.emit();
      setTimeout(() => document.getElementById('ai-title')?.focus());
    } catch (error) {
      const code = codeOf(error);
      this.problem.set(code === 'no-text' ? 'The text of the files could not be read.' : say(code));
    }
  }
}
