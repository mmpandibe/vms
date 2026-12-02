import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { SENSITIVE } from '../feedback/feedback-api';
import { PerformanceApi, Process, VendorView } from './performance-api';
import { ScoreCard } from './score-card';

@Component({
  selector: 'vms-vendor-performance',
  imports: [ErrorSummary, ReactiveFormsModule, RouterLink, ScoreCard],
  template: `
    <p><a routerLink="/performance">Vendor performance</a></p>
    @if (missing()) {
      <h1>Vendor not found</h1>
      <p>It does not exist, or it is not yours to see.</p>
    }
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      <h1 id="title" tabindex="-1">{{ v.name }}: {{ v.serviceName }}</h1>
      <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
      <vms-score-card [card]="v.card" />
      @if (v.mayRate) {
        <form class="panel card" aria-labelledby="rate-title" (submit)="save($event)" novalidate>
          <h2 id="rate-title">Rate this vendor</h2>
          @if (v.processes.length > 1) {
            <div class="field">
              <label for="process">Process</label>
              <select id="process" [formControl]="process">
                @for (p of v.processes; track p.code) {
                  <option [value]="p.code">{{ p.name }}</option>
                }
              </select>
            </div>
          }
          @if (v.ai; as ai) {
            <div class="ai" id="ai" tabindex="-1">
              @switch (ai.state) {
                @case ('Requested') {
                  <p role="status">AI is working on it.</p>
                  <progress aria-label="Suggestion"></progress>
                }
                @case ('Ready') {
                  <p>
                    <strong>AI suggestion:</strong> {{ ai.summary }}
                    <span class="small muted">You decide. Only figures were sent, no names.</span>
                  </p>
                  <p>Suggested ratings: {{ suggested(v) }}</p>
                  <div class="row">
                    <button class="btn" type="button" (click)="use(v)">Put it in my form</button>
                    <button class="btn" type="button" (click)="reject()">Not useful</button>
                  </div>
                }
                @default {
                  <div class="row">
                    <button class="btn" type="button" (click)="ask()">
                      {{ ai.state ? 'Ask AI again' : 'Ask AI for a summary and ratings' }}
                    </button>
                    @if (ai.state === 'Failed') {
                      <span>AI is not available, please continue manually.</span>
                    }
                  </div>
                }
              }
            </div>
          }
          <p class="error" id="ratings-error">{{ errors()['ratings'] }}</p>
          @for (p of current(v).parameters; track p.code) {
            <fieldset aria-describedby="ratings-error">
              <legend>{{ p.name }} *</legend>
              <div class="row">
                @for (n of numbers; track n) {
                  <label class="pick"
                    ><input
                      type="radio"
                      [name]="p.code"
                      [id]="p.code + '-' + n"
                      [checked]="ratings()[p.code] === n"
                      (change)="rate(p.code, n)"
                    />{{ n }}</label
                  >
                }
              </div>
            </fieldset>
          }
          <div class="field">
            <label for="remark">Remark, which the vendor sees</label>
            <textarea
              id="remark"
              rows="3"
              maxlength="2000"
              aria-describedby="remark-hint"
              [formControl]="remark"
            ></textarea>
            <span class="small muted" id="remark-hint">1 is weak, 5 is strong.</span>
          </div>
          @if (unsure()) {
            <p class="note" id="warning" tabindex="-1">{{ sensitive }}</p>
          }
          <div class="row">
            <button class="btn primary" type="submit">Confirm the ratings</button>
            @if (unsure()) {
              <button class="btn" type="button" (click)="post(true)">Confirm it as it is</button>
            }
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
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VendorPerformance {
  private readonly api = inject(PerformanceApi);
  private readonly url =
    'performance/vendors/' +
    encodeURIComponent(inject(ActivatedRoute).snapshot.paramMap.get('key')!);
  protected readonly view = signal<VendorView | null>(null);
  protected readonly missing = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly unsure = signal(false);
  protected readonly ratings = signal<Readonly<Record<string, number>>>({});
  protected readonly sensitive = SENSITIVE;
  protected readonly numbers = [1, 2, 3, 4, 5];
  protected readonly process = new FormControl('', { nonNullable: true });
  protected readonly remark = new FormControl('', { nonNullable: true });
  private timer?: ReturnType<typeof setTimeout>;
  private gone = false;

  constructor() {
    void this.load();
    inject(DestroyRef).onDestroy(() => {
      this.gone = true;
      clearTimeout(this.timer);
    });
    this.process.valueChanges.subscribe(() => this.ratings.set({}));
  }

  protected current(v: VendorView): Process {
    return v.processes.find((p) => p.code === this.process.value) ?? v.processes[0];
  }

  protected suggested(v: VendorView): string {
    const names = new Map(v.processes.flatMap((p) => p.parameters).map((p) => [p.code, p.name]));
    return Object.entries(v.ai?.ratings ?? {})
      .filter(([code]) => names.has(code))
      .map(([code, n]) => `${names.get(code)} ${n}`)
      .join(', ');
  }

  protected rate(code: string, n: number): void {
    this.ratings.update((r) => ({ ...r, [code]: n }));
  }

  protected async ask(): Promise<void> {
    this.problem.set('');
    try {
      await this.api.post(this.url + '/ai', { process: this.current(this.view()!).code });
      await this.load();
      setTimeout(() => document.getElementById('ai')?.focus());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  protected use(v: VendorView): void {
    const codes = this.current(v).parameters.map((p) => p.code);
    this.ratings.set(
      Object.fromEntries(
        Object.entries(v.ai?.ratings ?? {}).filter(([code]) => codes.includes(code)),
      ),
    );
    this.remark.setValue(v.ai?.summary ?? '');
    document.getElementById('remark')?.focus();
  }

  protected async reject(): Promise<void> {
    this.problem.set('');
    try {
      await this.api.delete(this.url + '/ai');
      await this.load();
      setTimeout(() => document.getElementById('remark')?.focus());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    await this.post(false);
  }

  protected async post(sure: boolean): Promise<void> {
    this.errors.set({});
    this.unsure.set(false);
    this.problem.set('');
    const process = this.current(this.view()!);
    const open = process.parameters.find((p) => !this.ratings()[p.code]);
    if (open) {
      this.errors.set({ ratings: say('ratings') });
      document.getElementById(open.code + '-1')?.focus();
      return;
    }
    try {
      await this.api.put(this.url + '/ratings', {
        process: process.code,
        ratings: this.ratings(),
        remark: this.remark.value || null,
        sure,
      });
      this.ratings.set({});
      this.remark.setValue('');
      await this.load();
      this.said.set('The ratings were saved and the vendor was told.');
      setTimeout(() => document.getElementById('title')?.focus());
    } catch (error) {
      if (codeOf(error) === 'sensitive') {
        this.unsure.set(true);
        setTimeout(() => document.getElementById('warning')?.focus());
      } else {
        this.problem.set(say(codeOf(error)));
      }
    }
  }

  private async load(): Promise<void> {
    clearTimeout(this.timer);
    try {
      const view = await this.api.get<VendorView>(this.url);
      this.view.set(view);
      if (view.ai?.state === 'Requested' && !this.gone) {
        this.timer = setTimeout(() => void this.load(), 1500);
      }
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        this.missing.set(true);
      } else {
        this.problem.set(say(codeOf(error)));
      }
    }
  }
}
