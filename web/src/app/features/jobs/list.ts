import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { saveFile } from '../../core/save-file';
import { Session } from '../../core/session';
import { ErrorSummary } from '../../ui/error-summary';
import { dueText } from '../applications/applications-api';
import { JobOptions, JobPage, JobsApi, NEEDS, STATES } from './jobs-api';

@Component({
  selector: 'vms-jobs',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <div class="row between">
      <h1 id="title" tabindex="-1">Jobs and allocation</h1>
      @if (session.can('jobs.manage')) {
        <a class="btn primary" routerLink="/jobs/new">Add files</a>
      }
    </div>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="filter">
      <h2 id="filter" class="visually-hidden">Filter</h2>
      <form class="filters" role="search" [formGroup]="form" (submit)="find($event)">
        <div class="field">
          <label for="text">Key, article, title or customer</label>
          <input id="text" type="search" autocomplete="off" formControlName="text" />
        </div>
        <div class="field">
          <label for="state">Status</label>
          <select id="state" formControlName="state">
            <option value="">Any status</option>
            @for (s of states; track s[0]) {
              <option [value]="s[0]">{{ s[1] }}</option>
            }
          </select>
        </div>
        <div class="field">
          <label for="job-title">Title</label>
          <select id="job-title" formControlName="title">
            <option value="">Any title</option>
            @for (t of options()?.titles; track t.id) {
              <option [value]="t.id">{{ t.name }} ({{ t.customer }})</option>
            }
          </select>
        </div>
        <div class="row">
          <button class="btn" type="submit">Show</button>
          <button class="btn" type="button" (click)="clear()">Clear filters</button>
        </div>
      </form>
    </section>
    @if (data(); as d) {
      <section class="panel card" aria-labelledby="found">
        <h2 id="found" tabindex="-1">{{ d.total }} {{ d.total === 1 ? 'job' : 'jobs' }}</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                @if (maySelect()) {
                  <th scope="col"><span class="visually-hidden">Choose</span></th>
                }
                <th scope="col">Key</th>
                <th scope="col">Article</th>
                <th scope="col">Title</th>
                <th scope="col">Service</th>
                <th scope="col">Status</th>
                <th scope="col">Vendor</th>
                <th scope="col">Priority</th>
                <th scope="col">Due</th>
              </tr>
            </thead>
            <tbody>
              @for (job of d.jobs; track job.key) {
                <tr>
                  @if (maySelect()) {
                    <td class="tick">
                      <label class="pick"
                        ><input
                          type="checkbox"
                          [checked]="chosen().includes(job.key)"
                          (change)="toggle(job.key)"
                        /><span class="visually-hidden">{{ job.key }}</span></label
                      >
                    </td>
                  }
                  <th scope="row">
                    <a [routerLink]="['/jobs', job.key]">{{ job.key }}</a>
                  </th>
                  <td>{{ job.article }}</td>
                  <td>{{ job.title }}, {{ job.customer }}</td>
                  <td>{{ job.service }}</td>
                  <td>
                    <span class="tag" [class.warn]="job.state === 'NeedsPerson'">{{
                      job.label
                    }}</span>
                    @if (job.need) {
                      <br /><span class="small">{{ needs[job.need] }}</span>
                    }
                  </td>
                  <td>{{ job.vendor }}</td>
                  <td>{{ job.priority }}</td>
                  <td>
                    {{ job.due | date: 'dd-MMM-y' }}
                    @if (late(job.due); as text) {
                      <br /><span class="tag bad">{{ text }}</span>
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
      @if (maySelect() && d.jobs.length) {
        <section class="panel card" aria-labelledby="many">
          <h2 id="many" tabindex="-1">{{ chosen().length }} chosen</h2>
          <div class="row">
            <button class="btn" type="button" (click)="all()">Choose all on this page</button>
            <button class="btn" type="button" (click)="chosen.set([])">Choose none</button>
            <button
              class="btn"
              type="button"
              [attr.aria-disabled]="!chosen().length"
              (click)="zip()"
            >
              Download the files as zip
            </button>
            @if (session.can('jobs.manage')) {
              <button
                class="btn"
                type="button"
                [attr.aria-disabled]="!chosen().length"
                (click)="candidates()"
              >
                Assign to one vendor
              </button>
            }
          </div>
          @if (vendors(); as list) {
            <form class="row ask" (submit)="assign($event)" novalidate>
              <div class="field">
                <label for="vendor">Vendor</label>
                <select id="vendor" [formControl]="vendor">
                  <option value="">Choose</option>
                  @for (v of list; track v.vendorId) {
                    <option [value]="v.vendorId">
                      {{ v.name }}, room for {{ v.fits }} of {{ chosen().length }}
                    </option>
                  }
                </select>
              </div>
              <button class="btn primary" type="submit">Assign</button>
            </form>
            @if (!list.length) {
              <p>
                No vendor can take these jobs. Only jobs that need a person can be assigned here.
              </p>
            }
          }
          @if (results().length) {
            <ul>
              @for (r of results(); track r.key) {
                <li>{{ r.key }}: {{ r.text }}</li>
              }
            </ul>
          }
        </section>
      }
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(180px, 100%), 1fr));
      gap: 8px 12px;
    }
    .ask {
      align-items: flex-end;
    }
    .error:empty {
      display: none;
    }
    th a {
      display: inline-block;
      min-height: 24px;
      font-weight: 600;
      white-space: nowrap;
    }
    td {
      overflow-wrap: anywhere;
      min-width: 70px;
    }
    .file:has(+ input:focus-visible) {
      outline: 2px solid var(--brand);
      outline-offset: 2px;
    }
    .tick {
      min-width: 0;
    }
    ul {
      margin: 0;
      padding-left: 18px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobList {
  private readonly api = inject(JobsApi);
  protected readonly session = inject(Session);
  protected readonly data = signal<JobPage | null>(null);
  protected readonly options = signal<JobOptions | null>(null);
  protected readonly page = signal(0);
  protected readonly chosen = signal<string[]>([]);
  protected readonly vendors = signal<{ vendorId: string; name: string; fits: number }[] | null>(
    null,
  );
  protected readonly results = signal<{ key: string; text: string }[]>([]);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly states = STATES;
  protected readonly needs = NEEDS;
  protected readonly vendor = new FormControl('', { nonNullable: true });
  protected readonly form = new FormGroup({
    text: new FormControl('', { nonNullable: true }),
    state: new FormControl('', { nonNullable: true }),
    title: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
    this.api.get<JobOptions>('jobs/options').then(
      (o) => this.options.set(o),
      (error: unknown) => this.problem.set(say(codeOf(error))),
    );
  }

  protected maySelect(): boolean {
    return this.session.can('jobs.files');
  }

  protected late(due: string): string {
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
    this.reset();
    await this.load();
    setTimeout(() => document.getElementById('found')?.focus());
  }

  protected toggle(key: string): void {
    this.chosen.update((c) => (c.includes(key) ? c.filter((k) => k !== key) : [...c, key]));
    this.vendors.set(null);
  }

  protected all(): void {
    this.chosen.set(this.data()!.jobs.map((j) => j.key));
    this.vendors.set(null);
  }

  protected async zip(): Promise<void> {
    if (!this.chosen().length) {
      return;
    }
    this.problem.set('');
    try {
      saveFile(await this.api.zip('jobs/zip', this.chosen()), 'jobs.zip');
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  protected async candidates(): Promise<void> {
    if (!this.chosen().length) {
      return;
    }
    this.problem.set('');
    this.results.set([]);
    this.vendor.setValue('');
    try {
      this.vendors.set(await this.api.post('jobs/candidates', { keys: this.chosen() }));
      setTimeout(() => document.getElementById('vendor')?.focus());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  protected async assign(event: Event): Promise<void> {
    event.preventDefault();
    if (!this.vendor.value) {
      document.getElementById('vendor')?.focus();
      return;
    }
    this.problem.set('');
    try {
      const results = await this.api.post<{ key: string; problem: string | null }[]>(
        'jobs/bulk-assign',
        {
          keys: this.chosen(),
          vendorId: this.vendor.value,
        },
      );
      this.reset();
      await this.load();
      this.results.set(
        results.map((r) => ({ key: r.key, text: r.problem ? say(r.problem) : 'Assigned.' })),
      );
      this.said.set(
        `${results.filter((r) => !r.problem).length} of ${results.length} jobs were assigned.`,
      );
      document.getElementById('title')?.focus();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private reset(): void {
    this.chosen.set([]);
    this.vendors.set(null);
    this.results.set([]);
    this.said.set('');
  }

  private async load(): Promise<void> {
    this.problem.set('');
    const v = this.form.getRawValue();
    try {
      this.data.set(
        await this.api.post<JobPage>('jobs/search', {
          text: v.text || null,
          state: v.state || null,
          title: v.title || null,
          page: this.page(),
        }),
      );
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
