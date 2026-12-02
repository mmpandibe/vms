import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { dueText } from '../applications/applications-api';
import { FeedbackApi, Page } from './feedback-api';

@Component({
  selector: 'vms-feedback-list',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <h1 id="title" tabindex="-1">Feedback</h1>
    <p>New feedback starts on the page of a job, after the vendor sent a result.</p>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="filter">
      <h2 id="filter" class="visually-hidden">Filter</h2>
      <form class="filters" role="search" [formGroup]="form" (submit)="find($event)">
        <div class="field">
          <label for="state">Status</label>
          <select id="state" formControlName="state">
            <option value="">Any status</option>
            <option value="WaitingForVendor">Waits for the vendor</option>
            <option value="WaitingForPm">Waits for the Project Manager</option>
            <option value="Closed">Closed</option>
          </select>
        </div>
        <div class="field">
          <label for="type">Type</label>
          <select id="type" formControlName="type">
            <option value="">Any type</option>
            @for (t of data()?.types; track t.code) {
              <option [value]="t.code">{{ t.name }}</option>
            }
          </select>
        </div>
        <div class="row">
          <button class="btn" type="submit">Show</button>
        </div>
      </form>
    </section>
    @if (data(); as d) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found" tabindex="-1">{{ d.total }} {{ d.total === 1 ? 'entry' : 'entries' }}</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Key</th>
                <th scope="col">Article</th>
                <th scope="col">Title</th>
                <th scope="col">Vendor</th>
                <th scope="col">Type</th>
                <th scope="col">Status</th>
                <th scope="col">Given</th>
                <th scope="col">Answer due</th>
              </tr>
            </thead>
            <tbody>
              @for (t of d.threads; track t.key) {
                <tr>
                  <th scope="row">
                    <a [routerLink]="['/feedback', t.key]">{{ t.key }}</a>
                  </th>
                  <td>{{ t.article }}</td>
                  <td>{{ t.title }}</td>
                  <td>{{ t.vendor }}</td>
                  <td>{{ t.type }}</td>
                  <td>
                    <span class="tag" [class.warn]="t.state === 'WaitingForPm'">{{ t.label }}</span>
                  </td>
                  <td>{{ t.openedAt | date: 'dd-MMM-y' }}</td>
                  <td>
                    {{ t.due | date: 'dd-MMM-y' }}
                    @if (late(t.due, d.now); as text) {
                      <span class="tag bad">{{ text }}</span>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        @if (d.pages > 1) {
          <nav class="row" aria-label="Pages">
            <button
              class="btn"
              type="button"
              [attr.aria-disabled]="page() === 0"
              (click)="go(page() - 1)"
            >
              Previous
            </button>
            <span>Page {{ page() + 1 }} of {{ d.pages }}</span>
            <button
              class="btn"
              type="button"
              [attr.aria-disabled]="page() + 1 >= d.pages"
              (click)="go(page() + 1)"
            >
              Next
            </button>
          </nav>
        }
      </section>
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
    li {
      overflow-wrap: anywhere;
    }
    th a {
      display: inline-block;
      min-height: 24px;
      font-weight: 600;
      white-space: nowrap;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FeedbackList {
  private readonly api = inject(FeedbackApi);
  protected readonly data = signal<Page | null>(null);
  protected readonly page = signal(0);
  protected readonly problem = signal('');
  protected readonly late = dueText;
  protected readonly form = new FormGroup({
    state: new FormControl('', { nonNullable: true }),
    type: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  protected async find(event: Event): Promise<void> {
    event.preventDefault();
    this.page.set(0);
    await this.load();
    setTimeout(() => document.getElementById('found')?.focus());
  }

  protected async go(page: number): Promise<void> {
    if (page < 0 || page >= (this.data()?.pages ?? 1)) {
      return;
    }
    this.page.set(page);
    await this.load();
    setTimeout(() => document.getElementById('found')?.focus());
  }

  private async load(): Promise<void> {
    this.problem.set('');
    const v = this.form.getRawValue();
    try {
      this.data.set(
        await this.api.post<Page>('feedback/search', {
          state: v.state || null,
          type: v.type || null,
          page: this.page(),
        }),
      );
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
