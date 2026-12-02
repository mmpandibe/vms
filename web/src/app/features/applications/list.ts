import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Session } from '../../core/session';
import { ErrorSummary } from '../../ui/error-summary';
import { ApplicationsApi, ListPage, STATES, dueText } from './applications-api';

@Component({
  selector: 'vms-applications',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <div class="row between">
      <h1>Vendor applications</h1>
      <span class="row">
        @if (session.can('applications.export')) {
          <button class="btn" type="button" (click)="export()">
            Export (emails masked, logged)
          </button>
        }
        @if (session.can('invitations.send')) {
          <a class="btn primary" routerLink="/invitations">Invite vendor</a>
        }
      </span>
    </div>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="filter">
      <h2 id="filter" class="visually-hidden">Filter</h2>
      <form class="filters" role="search" [formGroup]="form" (submit)="find($event)">
        <div class="field">
          <label for="text">Name, service or key</label>
          <input id="text" type="search" autocomplete="off" formControlName="text" />
        </div>
        <div class="field">
          <label for="state">Status</label>
          <select id="state" formControlName="state">
            <option value="">Any status</option>
            @for (state of states; track state[0]) {
              <option [value]="state[0]">{{ state[1] }}</option>
            }
          </select>
        </div>
        <div class="field">
          <label for="priority">Priority</label>
          <select id="priority" formControlName="priority">
            <option value="">Any priority</option>
            <option>High</option>
            <option>Medium</option>
            <option>Low</option>
          </select>
        </div>
        <div class="row">
          <button class="btn" type="submit">Show</button>
          <button class="btn" type="button" (click)="clear()">Clear filters</button>
        </div>
      </form>
    </section>
    <section class="panel card" aria-labelledby="found">
      <h2 id="found" tabindex="-1">
        {{ data()?.total ?? 0 }} {{ data()?.total === 1 ? 'application' : 'applications' }}
      </h2>
      <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
        <table class="table">
          <thead>
            <tr>
              <th scope="col">Key</th>
              <th scope="col">Summary</th>
              <th scope="col">Status</th>
              <th scope="col">Priority</th>
              <th scope="col">Assignee</th>
              <th scope="col">Due</th>
            </tr>
          </thead>
          <tbody>
            @for (row of data()?.applications; track row.key) {
              <tr>
                <th scope="row">
                  <a [routerLink]="['/applications', row.key]">{{ row.key }}</a>
                </th>
                <td>{{ row.name ?? 'Vendor' }}: {{ row.service }}</td>
                <td>
                  <span class="tag">{{ row.label }}</span>
                </td>
                <td>{{ row.priority }}</td>
                <td>{{ row.assignee }}</td>
                <td>
                  @if (late(row.due); as text) {
                    <span class="tag bad">{{ text }}</span>
                  } @else {
                    {{ row.due ? (row.due | date: 'dd-MMM-y') : '' }}
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      @if ((data()?.pages ?? 1) > 1) {
        <nav class="row" aria-label="Pages">
          <button
            class="btn"
            type="button"
            [attr.aria-disabled]="page() === 0"
            (click)="go(page() - 1)"
          >
            Previous
          </button>
          <span>Page {{ page() + 1 }} of {{ data()?.pages }}</span>
          <button
            class="btn"
            type="button"
            [attr.aria-disabled]="page() + 1 >= (data()?.pages ?? 1)"
            (click)="go(page() + 1)"
          >
            Next
          </button>
        </nav>
      }
      <p class="small muted">HR means Human Resources. BU means business unit.</p>
    </section>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    th a {
      display: inline-block;
      min-height: 24px;
      min-width: 24px;
      font-weight: 600;
      white-space: nowrap;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class List {
  private readonly api = inject(ApplicationsApi);
  protected readonly session = inject(Session);
  protected readonly data = signal<ListPage | null>(null);
  protected readonly page = signal(0);
  protected readonly problem = signal('');
  protected readonly states = STATES;
  protected readonly form = new FormGroup({
    text: new FormControl('', { nonNullable: true }),
    state: new FormControl('', { nonNullable: true }),
    priority: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  protected late(due: string | null): string {
    return dueText(due, this.data()!.now);
  }

  protected async find(event: Event): Promise<void> {
    event.preventDefault();
    await this.go(0, true);
  }

  protected async clear(): Promise<void> {
    this.form.reset();
    await this.go(0, true);
  }

  protected async go(page: number, fresh = false): Promise<void> {
    if (!fresh && (page < 0 || page >= (this.data()?.pages ?? 1))) {
      return;
    }
    this.page.set(page);
    await this.load();
    document.getElementById('found')?.focus();
  }

  protected async export(): Promise<void> {
    this.problem.set('');
    try {
      const url = URL.createObjectURL(await this.api.export(this.query()));
      const link = document.createElement('a');
      link.href = url;
      link.download = 'applications.csv';
      link.click();
      setTimeout(() => URL.revokeObjectURL(url), 10_000);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private query(): object {
    const value = this.form.getRawValue();
    return {
      text: value.text || null,
      state: value.state || null,
      priority: value.priority || null,
      page: this.page(),
    };
  }

  private async load(): Promise<void> {
    this.problem.set('');
    try {
      this.data.set(await this.api.search(this.query()));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
