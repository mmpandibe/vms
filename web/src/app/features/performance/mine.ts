import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';
import { Card, Line, PerformanceApi, RatingSet } from './performance-api';
import { ScoreCard } from './score-card';

interface Mine {
  service: string;
  serviceName: string;
  card: Card;
}

/** The vendor's own results (KPI-06). */
@Component({
  selector: 'vms-my-performance',
  imports: [Dialog, ErrorSummary, ReactiveFormsModule, ScoreCard],
  template: `
    <h1 id="title" tabindex="-1">My performance</h1>
    <p>You can contest any result that you think is wrong. A BU Head decides about it.</p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @for (m of data(); track m.service) {
      <vms-score-card
        [card]="m.card"
        [heading]="m.serviceName"
        [prefix]="m.service + '-'"
        [own]="true"
        (contestLine)="ask(m, $event, null)"
        (contestSet)="ask(m, null, $event)"
      />
    } @empty {
      @if (data()) {
        <p>You have no results yet. They start when you are on the active roster.</p>
      }
    }
    <vms-dialog
      dialogId="contest"
      heading="Contest this result"
      [open]="!!asking()"
      (closed)="asking.set(null)"
    >
      <form class="stack" (submit)="send($event)" novalidate>
        <div class="field">
          <label for="contest-reason">Reason *</label>
          <textarea
            id="contest-reason"
            rows="3"
            maxlength="1000"
            aria-required="true"
            aria-describedby="contest-error"
            [attr.aria-invalid]="error() ? true : null"
            [formControl]="reason"
          ></textarea>
          <span class="error" id="contest-error">{{ error() }}</span>
        </div>
        <div class="row">
          <button class="btn primary" type="submit">Send</button>
          <button class="btn" type="button" (click)="asking.set(null)">Cancel</button>
        </div>
      </form>
    </vms-dialog>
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
export class MyPerformance {
  private readonly api = inject(PerformanceApi);
  protected readonly data = signal<Mine[] | null>(null);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly error = signal('');
  protected readonly asking = signal<object | null>(null);
  protected readonly reason = new FormControl('', { nonNullable: true });

  constructor() {
    void this.load();
  }

  protected ask(m: Mine, line: Line | null, set: RatingSet | null): void {
    this.error.set('');
    this.said.set('');
    this.reason.setValue('');
    this.asking.set(
      line
        ? { kind: 'score', service: m.service, level: line.level, customer: line.customerId }
        : { kind: 'rating', service: m.service, set: set!.id },
    );
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    if (this.reason.value.trim().length < 3) {
      this.error.set(say('reason'));
      document.getElementById('contest-reason')?.focus();
      return;
    }
    const body = { ...this.asking(), reason: this.reason.value };
    this.asking.set(null);
    this.problem.set('');
    try {
      await this.api.post('my-performance/contests', body);
      await this.load();
      this.said.set('It was sent to the BU Head.');
      setTimeout(() => document.getElementById('title')?.focus());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    try {
      this.data.set(await this.api.get<Mine[]>('my-performance'));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
