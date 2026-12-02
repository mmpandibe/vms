import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary, FieldError } from '../../ui/error-summary';
import { LABELS, SECTIONS, fieldErrors } from './labels';
import { FieldView, RegistrationApi, RegistrationView } from './registration-api';
import { Steps } from './steps';

/** One page with everything, before it is sent. */
@Component({
  selector: 'vms-submit',
  imports: [ErrorSummary, RouterLink, Steps],
  template: `
    <vms-steps [current]="3" />
    @if (held() !== null) {
      <h1 id="title" tabindex="-1">{{ held() ? 'Registration received' : 'Thank you' }}</h1>
      <section class="panel card">
        @if (held()) {
          <p>
            Unfortunately, you do not satisfy our basic security requirements. Hence, we cannot
            proceed forward. Thank you.
          </p>
          <p>
            A person in HR checks this decision. You will see the result under Onboarding status.
          </p>
        } @else {
          <p>
            Thank you for registering as a vendor with the company. We will review your application
            and get back.
          </p>
          @if (!view()!.shortForm) {
            <p>One thing is left: please sign the NDA (non-disclosure agreement).</p>
          }
        }
        <div class="row">
          @if (!held() && !view()!.shortForm) {
            <a class="btn primary" routerLink="/onboarding/nda">Read and sign the NDA</a>
          }
          <a class="btn" routerLink="/onboarding">Onboarding status</a>
        </div>
      </section>
    } @else {
      <h1 id="title" tabindex="-1">Check and send</h1>
      <vms-error-summary [message]="problem()" [errors]="summary()" />
      @if (view(); as v) {
        @for (section of sections(); track section.id) {
          <section class="panel card" [attr.aria-labelledby]="'section-' + section.id">
            <div class="row between">
              <h2 [id]="'section-' + section.id">{{ section.label }}</h2>
              <a class="btn" routerLink="/registration/review"
                >Change<span class="visually-hidden"> {{ section.label }}</span></a
              >
            </div>
            <dl class="facts">
              @for (field of section.fields; track field.name) {
                <dt>{{ label(field.name) }}</dt>
                <dd>{{ text(field) || 'Not given' }}</dd>
              }
            </dl>
          </section>
        }
        <section class="panel card" aria-labelledby="section-own">
          <div class="row between">
            <h2 id="section-own">Files and tax details</h2>
            <a class="btn" routerLink="/registration/review"
              >Change<span class="visually-hidden"> files and tax details</span></a
            >
          </div>
          <dl class="facts">
            <dt>Resume</dt>
            <dd>{{ v.resume?.fileName ?? 'Not given' }}</dd>
            @if (v.kind !== 'company') {
              <dt>Photo</dt>
              <dd>{{ v.photo ?? 'Not given' }}</dd>
            }
            @if (v.tax; as tax) {
              <dt>PAN</dt>
              <dd>{{ tax.pan || 'Not given' }}</dd>
              <dt>Picture of the PAN card</dt>
              <dd>{{ v.panPhoto ?? 'Not given' }}</dd>
              <dt>Aadhaar</dt>
              <dd>{{ tax.aadhaar || 'Not given' }}</dd>
              <dt>GSTIN</dt>
              <dd>{{ tax.gstin || 'Not given' }}</dd>
            }
          </dl>
        </section>
        @if (v.questions.length) {
          <section class="panel card" aria-labelledby="section-answers">
            <div class="row between">
              <h2 id="section-answers">Answers</h2>
              <a class="btn" routerLink="/registration/questions"
                >Change<span class="visually-hidden"> answers</span></a
              >
            </div>
            <ul>
              @for (q of v.questions; track q.code) {
                <li>
                  {{ q.text }} <strong>{{ answer(q.answers, q.answer) }}</strong>
                </li>
              }
            </ul>
          </section>
        }
        <form class="panel card" (submit)="send($event)" novalidate>
          <label class="pick" for="ai"
            ><input
              id="ai"
              type="checkbox"
              aria-describedby="ai-hint"
              [checked]="ai()"
              (change)="ai.set(!ai())"
            />Optional: an AI service may suggest a summary, matching skills and test ratings to the
            people who review my application.</label
          >
          <span class="small muted" id="ai-hint"
            >Your name and contact details are removed first, and a person decides. Leaving this out
            has no effect. You can change it under My privacy.</span
          >
          <label class="pick" for="declared">
            <input
              id="declared"
              type="checkbox"
              aria-required="true"
              aria-describedby="declared-error"
              [attr.aria-invalid]="errors()['declared'] ? true : null"
              [checked]="declared()"
              (change)="declared.set(!declared())"
            />These details are true, and I will protect the data I receive as the security policy
            says.</label
          >
          <span class="error" id="declared-error">{{ errors()['declared'] }}</span>
          <p class="small muted">After sending, you cannot change these details yourself.</p>
          <div class="row">
            <button class="btn primary" type="submit" [attr.aria-disabled]="busy()">
              Send my registration
            </button>
            <a class="btn" routerLink="/registration/review">Back to your details</a>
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
    ul {
      margin: 0;
      padding-left: 18px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Submit {
  private readonly api = inject(RegistrationApi);
  private readonly router = inject(Router);
  protected readonly view = signal<RegistrationView | null>(null);
  protected readonly declared = signal(false);
  protected readonly ai = signal(false);
  protected readonly busy = signal(false);
  protected readonly held = signal<boolean | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly sections = computed(() => {
    const fields = this.view()?.fields ?? [];
    const values = new Map(fields.map((f) => [f.name, f.value.split(',').map((p) => p.trim())]));
    const asked = fields.filter(
      (f) => !f.when || f.when.values.some((v) => values.get(f.when!.field)?.includes(v)),
    );
    return [...new Set(asked.map((f) => f.section))].map((section) => ({
      id: section,
      label: SECTIONS[section] ?? section,
      fields: asked.filter((f) => f.section === section),
    }));
  });
  /** Fields of other pages are named here and changed there. */
  protected readonly summary = computed<FieldError[]>(() =>
    Object.keys(this.errors()).map((id) => ({
      id: id === 'declared' ? id : 'title',
      label: `${LABELS[id] ?? 'Question ' + id}: ${this.errors()[id]}`,
    })),
  );

  constructor() {
    void this.load();
  }

  protected label(name: string): string {
    return LABELS[name] ?? name;
  }

  protected text(field: FieldView): string {
    if (field.kind === 'check') {
      return field.value ? 'Yes' : '';
    }
    return field.options
      ? field.value
          .split(',')
          .flatMap((p) => p.trim() || [])
          .map((code) => field.options!.find((o) => o.code === code)?.name ?? code)
          .join(', ')
      : field.value;
  }

  protected answer(answers: { code: string; name: string }[], code: string): string {
    return answers.find((a) => a.code === code)?.name ?? 'Not answered';
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.problem.set('');
    this.errors.set({});
    try {
      if (this.ai() && this.declared()) {
        await this.api.allowReview();
      }
      const result = await this.api.submit(this.view()!.version, this.declared());
      this.held.set(result.held);
      setTimeout(() => document.getElementById('title')?.focus());
    } catch (error) {
      const errors = fieldErrors(error);
      if (errors) {
        this.errors.set(
          errors['declared'] ? { ...errors, declared: 'Tick this box to send.' } : errors,
        );
      } else {
        await this.load();
        this.problem.set(say(codeOf(error)));
      }
    } finally {
      this.busy.set(false);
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
