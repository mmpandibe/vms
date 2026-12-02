import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { FeedbackApi, OfJob, SENSITIVE, Suggestion } from './feedback-api';

/** The feedback of a job, and the form for new feedback. */
@Component({
  selector: 'vms-feedback-panel',
  imports: [DatePipe, ReactiveFormsModule, RouterLink],
  template: `
    @if (data(); as d) {
      @if (d.threads.length || d.mayOpen) {
        <section class="panel card" aria-labelledby="feedback">
          <h2 id="feedback" tabindex="-1">Feedback</h2>
          <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
          @if (d.threads.length) {
            <ul>
              @for (t of d.threads; track t.key) {
                <li>
                  <a [routerLink]="['/feedback', t.key]">{{ t.key }}</a>: {{ t.type }},
                  {{ t.openedAt | date: 'dd-MMM-y' }}
                  <span class="tag">{{ t.label }}</span>
                </li>
              }
            </ul>
          }
          @if (d.mayOpen) {
            <form class="stack" aria-label="New feedback" (submit)="send($event)" novalidate>
              <div class="field narrow">
                <label for="feedback-type">Type of feedback *</label>
                <select
                  id="feedback-type"
                  aria-required="true"
                  aria-describedby="feedback-type-error"
                  [attr.aria-invalid]="errors()['type'] ? true : null"
                  [formControl]="type"
                >
                  <option value="">Choose</option>
                  @for (t of d.types; track t.code) {
                    <option [value]="t.code">{{ t.name }}</option>
                  }
                </select>
                <span class="error" id="feedback-type-error">{{ errors()['type'] }}</span>
              </div>
              <div class="field">
                <label for="feedback-text">Feedback, which the vendor sees *</label>
                <textarea
                  id="feedback-text"
                  rows="4"
                  maxlength="4000"
                  aria-required="true"
                  aria-describedby="feedback-text-error"
                  [attr.aria-invalid]="errors()['text'] ? true : null"
                  [formControl]="text"
                ></textarea>
                <span class="error" id="feedback-text-error">{{ errors()['text'] }}</span>
              </div>
              @if (ai(); as a) {
                <div class="ai" id="feedback-ai" tabindex="-1">
                  @switch (a.state) {
                    @case ('Requested') {
                      <p role="status">AI is working on it.</p>
                      <progress aria-label="Suggestion"></progress>
                    }
                    @case ('Ready') {
                      <p>
                        <strong>AI suggestion:</strong> {{ a.typeName }}, theme {{ a.theme }}.
                        <span class="small muted">You decide. Names were not sent.</span>
                      </p>
                      <p class="text">{{ a.draft }}</p>
                      <div class="row">
                        <button class="btn" type="button" (click)="judge(a, true)">
                          Put it in my form
                        </button>
                        <button class="btn" type="button" (click)="judge(a, false)">
                          Not useful
                        </button>
                      </div>
                    }
                    @default {
                      <p>AI is not available, please continue manually.</p>
                    }
                  }
                </div>
              }
              @if (unsure()) {
                <p class="note" id="feedback-warning" tabindex="-1">{{ sensitive }}</p>
              }
              <p class="error" role="alert">{{ problem() }}</p>
              <div class="row">
                <button class="btn primary" type="submit">Send the feedback</button>
                @if (unsure()) {
                  <button class="btn" type="button" (click)="post(true)">Send it as it is</button>
                }
                @if (d.ai && ai()?.state !== 'Requested') {
                  <button class="btn" type="button" (click)="ask()">
                    Ask AI for a type and wording
                  </button>
                }
              </div>
            </form>
          }
        </section>
      }
    }
  `,
  styles: `
    .error:empty {
      display: none;
    }
    textarea {
      width: 100%;
    }
    p,
    li {
      overflow-wrap: anywhere;
    }
    .text {
      white-space: pre-wrap;
    }
    ul {
      margin: 0;
      padding-left: 18px;
    }
    li a {
      display: inline-block;
      min-height: 24px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FeedbackPanel {
  private readonly api = inject(FeedbackApi);
  /** The job as it was loaded. New data means: look again. */
  readonly job = input.required<{ key: string }>();
  protected readonly data = signal<OfJob | null>(null);
  protected readonly ai = signal<Suggestion | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly unsure = signal(false);
  protected readonly sensitive = SENSITIVE;
  protected readonly type = new FormControl('', { nonNullable: true });
  protected readonly text = new FormControl('', { nonNullable: true });
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    effect(() => {
      const key = this.job().key;
      // A request reads signals of the session, which must not start it again.
      untracked(() => void this.load(key));
    });
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    await this.post(false);
  }

  protected async post(sure: boolean): Promise<void> {
    this.reset();
    if (!this.type.value) {
      this.fail('type', say('choose'));
    } else if (this.text.value.trim().length < 3) {
      this.fail('text', say('feedback-text'));
    } else {
      try {
        await this.api.post('feedback/of-job/' + this.job().key, {
          type: this.type.value,
          text: this.text.value,
          sure,
        });
        this.type.setValue('');
        this.text.setValue('');
        this.ai.set(null);
        await this.load(this.job().key);
        this.said.set('The feedback was sent to the vendor.');
        setTimeout(() => document.getElementById('feedback')?.focus());
      } catch (error) {
        const code = codeOf(error);
        if (code === 'sensitive') {
          this.unsure.set(true);
          setTimeout(() => document.getElementById('feedback-warning')?.focus());
          return;
        }
        if (code === 'feedback-open') {
          await this.load(this.job().key);
        }
        this.problem.set(say(code));
      }
    }
  }

  protected async ask(): Promise<void> {
    this.reset();
    if (this.text.value.trim().length < 3) {
      this.fail('text', say('feedback-text'));
      return;
    }
    try {
      await this.api.post(this.aiUrl(), { text: this.text.value });
      await this.look();
      setTimeout(() => document.getElementById('feedback-ai')?.focus());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  protected async judge(a: Suggestion, useful: boolean): Promise<void> {
    this.problem.set('');
    // At once, so that a quick click on Send never sends the old text.
    if (useful) {
      this.type.setValue(a.type ?? '');
      this.text.setValue(a.draft ?? '');
    }
    this.ai.set(null);
    setTimeout(() => document.getElementById('feedback-text')?.focus());
    try {
      await this.api.put(this.aiUrl(), { useful });
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private aiUrl(): string {
    return `feedback/of-job/${this.job().key}/ai`;
  }

  private reset(): void {
    this.errors.set({});
    this.problem.set('');
    this.said.set('');
    this.unsure.set(false);
  }

  private fail(field: string, text: string): void {
    this.errors.set({ [field]: text });
    document.getElementById('feedback-' + field)?.focus();
  }

  private async look(): Promise<void> {
    clearTimeout(this.timer);
    const ai = await this.api.get<Suggestion>(this.aiUrl());
    this.ai.set(
      ai.state === 'Requested' || ai.state === 'Ready' || ai.state === 'Failed' ? ai : null,
    );
    if (ai.state === 'Requested') {
      this.timer = setTimeout(() => void this.look().catch(() => this.ai.set(null)), 1500);
    }
  }

  private async load(key: string): Promise<void> {
    try {
      this.data.set(await this.api.get<OfJob>('feedback/of-job/' + key));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
