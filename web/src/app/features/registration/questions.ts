import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary, FieldError } from '../../ui/error-summary';
import { QuestionView, RegistrationApi, RegistrationView } from './registration-api';
import { Steps } from './steps';

@Component({
  selector: 'vms-questions',
  imports: [ErrorSummary, RouterLink, Steps],
  template: `
    <vms-steps [current]="3" />
    <h1>Questions</h1>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" [errors]="summary()" />
    @if (view()) {
      <form (submit)="next($event)" novalidate>
        @for (group of groups(); track group.id) {
          <section class="panel card" [attr.aria-labelledby]="group.id">
            <h2 [id]="group.id">{{ group.label }}</h2>
            @for (q of group.questions; track q.code) {
              <fieldset tabindex="-1" [id]="q.code" [attr.aria-describedby]="q.code + '-error'">
                <legend>{{ q.number }}. {{ q.text }} *</legend>
                <div class="row">
                  @for (a of q.answers; track a.code) {
                    <label class="pick">
                      <input
                        type="radio"
                        [name]="q.code"
                        [value]="a.code"
                        [checked]="answerOf(q) === a.code"
                        (change)="pick(q, a.code)"
                      />{{ a.name }}</label
                    >
                  }
                </div>
                <span class="error" [id]="q.code + '-error'">{{ errors()[q.code] }}</span>
              </fieldset>
            }
          </section>
        }
        <div class="row">
          <button class="btn primary" type="submit">Continue to the summary</button>
          <button class="btn" type="button" (click)="later()">Save and finish later</button>
          <a class="btn" routerLink="/registration/review">Back to your details</a>
        </div>
      </form>
    }
  `,
  styles: `
    :host,
    form {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    fieldset {
      padding: 6px 0;
      border-top: 1px solid var(--line);
    }
    legend {
      float: left;
      width: 100%;
      font-size: var(--text);
    }
    legend + * {
      clear: both;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Questions {
  private readonly api = inject(RegistrationApi);
  private readonly router = inject(Router);
  protected readonly view = signal<RegistrationView | null>(null);
  private readonly edits = signal<Readonly<Record<string, string>>>({});
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly groups = computed(() =>
    [
      { id: 'security', label: 'Security' },
      { id: 'esg', label: 'Environment, social and governance (ESG)' },
    ]
      .map((g) => ({
        ...g,
        questions: this.view()?.questions.filter((q) => q.questionnaire === g.id) ?? [],
      }))
      .filter((g) => g.questions.length),
  );
  protected readonly summary = computed<FieldError[]>(() =>
    (this.view()?.questions ?? [])
      .filter((q) => this.errors()[q.code])
      .map((q) => ({
        id: q.code,
        label: `${q.questionnaire === 'esg' ? 'ESG' : 'Security'} question ${q.number}: choose an answer`,
      })),
  );

  constructor() {
    void this.load();
  }

  protected answerOf(q: QuestionView): string {
    return this.edits()[q.code] ?? q.answer;
  }

  protected pick(q: QuestionView, code: string): void {
    this.edits.update((e) => ({ ...e, [q.code]: code }));
    this.said.set('');
  }

  protected async later(): Promise<void> {
    if (await this.save()) {
      this.said.set('Saved. You can come back at any time within 90 days.');
    }
  }

  protected async next(event: Event): Promise<void> {
    event.preventDefault();
    const missing = this.view()!.questions.filter((q) => !this.answerOf(q));
    this.errors.set(Object.fromEntries(missing.map((q) => [q.code, 'Choose an answer.'])));
    if (!missing.length && (await this.save())) {
      await this.router.navigateByUrl('/registration/submit');
    }
  }

  private async save(): Promise<boolean> {
    this.problem.set('');
    this.said.set('');
    if (!Object.keys(this.edits()).length) {
      return true;
    }
    try {
      await this.api.answer(this.view()!.version, this.edits());
      this.edits.set({});
      await this.load();
      return true;
    } catch (error) {
      const code = codeOf(error);
      if (code === 'changed-elsewhere') {
        await this.load();
      }
      this.problem.set(say(code));
      return false;
    }
  }

  private async load(): Promise<void> {
    try {
      const view = await this.api.view();
      if (view.submitted) {
        await this.router.navigateByUrl('/onboarding');
        return;
      }
      this.view.set(view);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
