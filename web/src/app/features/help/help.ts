import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { Item } from '../jobs/jobs-api';

interface View {
  topics: { code: string; title: string; text: string; path: string | null }[];
  isVendor: boolean;
  categories: Item[];
  aiIsOn: boolean;
  ai: { state: string; answer: string | null; topic: string | null; path: string | null } | null;
}

@Component({
  selector: 'vms-help',
  imports: [ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <h1 id="title" tabindex="-1">Help</h1>
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      @if (v.aiIsOn) {
        <section class="panel card" aria-labelledby="assistant">
          <h2 id="assistant">Ask the help assistant</h2>
          <form class="stack" (submit)="ask($event)" novalidate>
            <div class="field">
              <label for="question">Your question *</label>
              <input
                id="question"
                maxlength="500"
                autocomplete="off"
                aria-describedby="question-hint question-error"
                [attr.aria-invalid]="errors()['question'] ? true : null"
                [formControl]="question"
              />
              <span class="small muted" id="question-hint"
                >AI answers from the texts on this page. Please write no personal details. Emails
                and phone numbers are removed.</span
              >
              <span class="error" id="question-error">{{ errors()['question'] }}</span>
            </div>
            <div><button class="btn" type="submit">Ask</button></div>
          </form>
          @if (v.ai; as ai) {
            <div class="ai" id="ai" tabindex="-1">
              @switch (ai.state) {
                @case ('Requested') {
                  <p role="status">AI is working on it.</p>
                  <progress aria-label="Answer"></progress>
                }
                @case ('Ready') {
                  <p><strong>AI suggestion:</strong> {{ ai.answer }}</p>
                  @if (ai.path) {
                    <p>
                      <a [routerLink]="ai.path">{{ ai.topic }}</a>
                    </p>
                  }
                  <div class="row">
                    <button class="btn" type="button" (click)="judge(true)">It helped</button>
                    <button class="btn" type="button" (click)="judge(false)">
                      It did not help
                    </button>
                  </div>
                }
                @case ('Failed') {
                  <p>
                    AI is not available. Please look at the topics{{
                      v.isVendor ? ' or write to us' : ''
                    }}.
                  </p>
                }
              }
            </div>
          }
        </section>
      }
      <section class="panel card" aria-labelledby="topics">
        <h2 id="topics">Topics</h2>
        @for (t of v.topics; track t.code) {
          <details>
            <summary>{{ t.title }}</summary>
            <p>{{ t.text }}</p>
            @if (t.path) {
              <p>
                <a [routerLink]="t.path"
                  >Open the page<span class="visually-hidden">: {{ t.title }}</span></a
                >
              </p>
            }
          </details>
        }
      </section>
      @if (v.isVendor) {
        <form
          class="panel card"
          aria-labelledby="write"
          [formGroup]="form"
          (submit)="send($event)"
          novalidate
        >
          <h2 id="write">Write to us</h2>
          <div class="field narrow">
            <label for="category">About *</label>
            <select
              id="category"
              aria-describedby="category-error"
              [attr.aria-invalid]="errors()['category'] ? true : null"
              formControlName="category"
            >
              <option value="">Choose</option>
              @for (c of v.categories; track c.code) {
                <option [value]="c.code">{{ c.name }}</option>
              }
            </select>
            <span class="error" id="category-error">{{ errors()['category'] }}</span>
          </div>
          <div class="field">
            <label for="text">Your message *</label>
            <textarea
              id="text"
              rows="4"
              maxlength="4000"
              aria-describedby="text-hint text-error"
              [attr.aria-invalid]="errors()['text'] ? true : null"
              formControlName="text"
            ></textarea>
            <span class="small muted" id="text-hint"
              >Please write no health details, bank details or identity numbers.</span
            >
            <span class="error" id="text-error">{{ errors()['text'] }}</span>
          </div>
          <div class="row">
            <button class="btn primary" type="submit">Send</button>
            <a class="btn" routerLink="/my-help">My help requests</a>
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
    details {
      border-top: 1px solid var(--line);
      padding: 4px 0;
    }
    summary {
      min-height: 24px;
      cursor: pointer;
      font-weight: 600;
    }
    p a {
      display: inline-block;
      min-height: 24px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Help {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  protected readonly view = signal<View | null>(null);
  protected readonly problem = signal('');
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly question = new FormControl('', { nonNullable: true });
  protected readonly form = new FormGroup({
    category: new FormControl('', { nonNullable: true }),
    text: new FormControl('', { nonNullable: true }),
  });
  private timer?: ReturnType<typeof setTimeout>;
  private gone = false;

  constructor() {
    void this.load();
    inject(DestroyRef).onDestroy(() => {
      this.gone = true;
      clearTimeout(this.timer);
    });
  }

  protected async ask(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    if (this.question.value.trim().length < 3) {
      this.fail('question', say('question'));
      return;
    }
    await this.run(async () => {
      await this.api.post('help/ai', { question: this.question.value });
      await this.load();
      setTimeout(() => document.getElementById('ai')?.focus());
    });
  }

  protected async judge(useful: boolean): Promise<void> {
    await this.run(async () => {
      await this.api.put('help/ai', { useful });
      await this.load();
      setTimeout(() => document.getElementById('question')?.focus());
    });
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const v = this.form.getRawValue();
    if (!v.category) {
      this.fail('category', say('choose'));
    } else if (v.text.trim().length < 3) {
      this.fail('text', say('help-text'));
    } else {
      await this.run(async () => {
        const { key } = await this.api.post<{ key: string }>('my-help', v);
        await this.router.navigate(['/my-help', key]);
      });
    }
  }

  private fail(field: string, text: string): void {
    this.errors.set({ [field]: text });
    document.getElementById(field)?.focus();
  }

  private async run(work: () => Promise<void>): Promise<void> {
    this.problem.set('');
    try {
      await work();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    clearTimeout(this.timer);
    try {
      const view = await this.api.get<View>('help');
      this.view.set(view);
      if (view.ai?.state === 'Requested' && !this.gone) {
        this.timer = setTimeout(() => void this.load(), 1500);
      }
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
