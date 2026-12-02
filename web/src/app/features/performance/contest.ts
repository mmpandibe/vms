import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { CONTEST_STATES, PerformanceApi, RatingSet } from './performance-api';

interface View {
  key: string;
  vendor: string;
  service: string;
  kind: string;
  state: string;
  createdAt: string;
  decidedAt: string | null;
  reason: string;
  answer: string | null;
  score: {
    complexityLevel: number;
    periodFrom: string;
    periodTo: string;
    files: number;
    filesSampled: number;
    tatPct: number;
    positivePct: number;
    negativePct: number;
    customerNegativePct: number;
    totalScore: number | null;
  } | null;
  rating: RatingSet | null;
  isOwnRating: boolean;
  files: { key: string; article: string; isLate: boolean; types: string[] }[] | null;
  version: string;
}

@Component({
  selector: 'vms-contest',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <p><a routerLink="/performance/contests">Contested results</a></p>
    @if (missing()) {
      <h1>Result not found</h1>
      <p>It does not exist, or it is not yours to see.</p>
    }
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      <div class="row">
        <h1 id="title" tabindex="-1">{{ v.key }}: {{ v.vendor }}, {{ v.service }}</h1>
        <span class="tag" [class.warn]="v.state === 'Open'">{{ states[v.state] }}</span>
      </div>
      <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
      <section class="panel card" aria-labelledby="facts">
        <h2 id="facts">What the vendor contests</h2>
        <dl class="facts">
          <dt>Reason</dt>
          <dd>{{ v.reason }}</dd>
          @if (v.score; as s) {
            <dt>Score, level {{ s.complexityLevel }}</dt>
            <dd>
              {{ s.totalScore ?? 'None yet' }}, {{ s.periodFrom | date: 'dd-MMM-y' }} to
              {{ s.periodTo | date: 'dd-MMM-y' }}
            </dd>
            <dt>Parts</dt>
            <dd>
              {{ s.files }} files, {{ s.filesSampled }} sampled, on time {{ s.tatPct }}%, positive
              {{ s.positivePct }}%, negative {{ s.negativePct }}%, customer negative
              {{ s.customerNegativePct }}%
            </dd>
          }
          @if (v.rating; as r) {
            <dt>Ratings for {{ r.process }}</dt>
            <dd>
              @for (i of r.items; track i.name) {
                {{ i.name }} {{ i.rating }}{{ $last ? '' : ', ' }}
              }
            </dd>
            @if (r.remark) {
              <dt>Remark</dt>
              <dd>{{ r.remark }}</dd>
            }
          }
          @if (v.answer) {
            <dt>Answer</dt>
            <dd>{{ v.answer }}</dd>
          }
        </dl>
      </section>
      @if (v.state === 'Open') {
        <form
          class="panel card"
          aria-labelledby="decide-title"
          (submit)="decide($event)"
          novalidate
        >
          <h2 id="decide-title">Your decision</h2>
          @if (v.isOwnRating) {
            <p class="note">You confirmed these ratings yourself. Please look at them again.</p>
          }
          <fieldset aria-describedby="accept-error">
            <legend>Decision *</legend>
            <div class="row">
              <label class="pick"
                ><input
                  id="accept"
                  type="radio"
                  name="accept"
                  [checked]="accept() === true"
                  (change)="accept.set(true)"
                />{{
                  v.kind === 'score'
                    ? 'The vendor is right, leave files out'
                    : 'The vendor is right, remove the ratings'
                }}</label
              >
              <label class="pick"
                ><input
                  type="radio"
                  name="accept"
                  [checked]="accept() === false"
                  (change)="accept.set(false)"
                />Keep the result</label
              >
            </div>
            <span class="error" id="accept-error">{{ errors()['accept'] }}</span>
          </fieldset>
          @if (v.files && accept()) {
            <fieldset aria-describedby="files-error">
              <legend>Files that no longer count *</legend>
              @for (f of v.files; track f.key) {
                <label class="pick"
                  ><input
                    type="checkbox"
                    [id]="'file-' + $index"
                    [checked]="chosen().includes(f.key)"
                    (change)="toggle(f.key)"
                  />{{ f.key }} {{ f.article }}{{ f.isLate ? ', late' : ''
                  }}{{ f.types.length ? ', ' + f.types.join(', ') : '' }}</label
                >
              }
              <span class="error" id="files-error">{{ errors()['files'] }}</span>
            </fieldset>
          }
          <div class="field">
            <label for="answer">Reason, which the vendor sees *</label>
            <textarea
              id="answer"
              rows="3"
              maxlength="1000"
              aria-required="true"
              aria-describedby="answer-error"
              [attr.aria-invalid]="errors()['answer'] ? true : null"
              [formControl]="answer"
            ></textarea>
            <span class="error" id="answer-error">{{ errors()['answer'] }}</span>
          </div>
          <div><button class="btn primary" type="submit">Save the decision</button></div>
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
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ContestView {
  private readonly api = inject(PerformanceApi);
  private readonly url =
    'performance/contests/' +
    encodeURIComponent(inject(ActivatedRoute).snapshot.paramMap.get('key')!);
  protected readonly view = signal<View | null>(null);
  protected readonly missing = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly accept = signal<boolean | null>(null);
  protected readonly chosen = signal<string[]>([]);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly states = CONTEST_STATES;
  protected readonly answer = new FormControl('', { nonNullable: true });

  constructor() {
    void this.load();
  }

  protected toggle(key: string): void {
    this.chosen.update((c) => (c.includes(key) ? c.filter((k) => k !== key) : [...c, key]));
  }

  protected async decide(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    this.problem.set('');
    const accept = this.accept();
    const v = this.view()!;
    if (accept === null) {
      this.fail('accept', say('choose'), 'accept');
    } else if (accept && v.files && !this.chosen().length) {
      this.fail('files', say('contest-files'), 'file-0');
    } else if (this.answer.value.trim().length < 3) {
      this.fail('answer', say('reason'), 'answer');
    } else {
      try {
        await this.api.post(this.url + '/decide', {
          accept,
          answer: this.answer.value,
          jobs: this.chosen(),
          version: v.version,
        });
        await this.load();
        this.said.set('The decision was saved and the vendor was told.');
        setTimeout(() => document.getElementById('title')?.focus());
      } catch (error) {
        this.problem.set(say(codeOf(error)));
        if (codeOf(error) === 'changed-elsewhere') {
          await this.load();
        }
      }
    }
  }

  private fail(field: string, text: string, focus: string): void {
    this.errors.set({ [field]: text });
    document.getElementById(focus)?.focus();
  }

  private async load(): Promise<void> {
    try {
      this.view.set(await this.api.get<View>(this.url));
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        this.missing.set(true);
      } else {
        this.problem.set(say(codeOf(error)));
      }
    }
  }
}
