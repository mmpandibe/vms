import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { ApplicationsApi, ReopenRow } from './applications-api';

@Component({
  selector: 'vms-reopen',
  imports: [DatePipe, ErrorSummary],
  template: `
    <h1 id="title" tabindex="-1">Reopen applications</h1>
    <p>HR or a BU Head has allowed these to be opened again. They go back to HR review.</p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="waiting">
      <h2 id="waiting">{{ rows().length }} waiting</h2>
      <ul>
        @for (row of rows(); track row.id) {
          <li class="row between">
            <span
              >{{ row.key }}: {{ row.service }}, {{ row.label }}, allowed on
              {{ row.allowedAt | date: 'dd-MMM-y' }}</span
            >
            @if (row.mayReopen) {
              <button class="btn" type="button" (click)="open(row)">
                Reopen<span class="visually-hidden"> {{ row.key }}</span>
              </button>
            } @else {
              <span>Another person must do this</span>
            }
          </li>
        }
      </ul>
    </section>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    ul {
      margin: 0;
      padding: 0;
      list-style: none;
    }
    li {
      padding: 4px 0;
      border-top: 1px solid var(--line);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Reopen {
  private readonly api = inject(ApplicationsApi);
  protected readonly rows = signal<ReopenRow[]>([]);
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load();
  }

  protected async open(row: ReopenRow): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await this.api.post('reopen/' + row.id);
      await this.load();
      this.said.set(`${row.key} is in HR review again.`);
      document.getElementById('title')?.focus();
    } catch (error) {
      if (codeOf(error) !== 'prove-again') {
        this.problem.set(say(codeOf(error)));
      }
    }
  }

  private async load(): Promise<void> {
    try {
      this.rows.set(await this.api.reopenable());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
