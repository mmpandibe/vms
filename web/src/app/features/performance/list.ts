import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { PerformanceApi, ScorePage } from './performance-api';

@Component({
  selector: 'vms-performance',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <h1 id="title" tabindex="-1">Vendor performance</h1>
    @if (data(); as d) {
      <div class="row">
        @if (d.mayDecide) {
          <a class="btn" routerLink="/performance/contests">Contested results</a>
        }
        @if (d.mayRule) {
          <a class="btn" routerLink="/performance/rules">Score rules of customers</a>
        }
      </div>
    }
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="filter">
      <h2 id="filter" class="visually-hidden">Filter</h2>
      <form class="filters" role="search" [formGroup]="form" (submit)="find($event)">
        <div class="field">
          <label for="text">Vendor or key</label>
          <input id="text" type="search" autocomplete="off" formControlName="text" />
        </div>
        <div class="field">
          <label for="service">Service</label>
          <select id="service" formControlName="service">
            <option value="">Any service</option>
            @for (s of data()?.services; track s.code) {
              <option [value]="s.code">{{ s.name }}</option>
            }
          </select>
        </div>
        <div class="field">
          <label for="level">Complexity level</label>
          <select id="level" formControlName="level">
            <option value="">Any level</option>
            <option value="1">1, easy</option>
            <option value="2">2, medium</option>
            <option value="3">3, difficult</option>
          </select>
        </div>
        <div class="field">
          <label for="customer">By the rule of</label>
          <select id="customer" formControlName="customer">
            <option value="">Standard</option>
            @for (c of data()?.customers; track c.id) {
              <option [value]="c.id">{{ c.name }}</option>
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
        <h2 id="found" tabindex="-1">{{ d.total }} {{ d.total === 1 ? 'score' : 'scores' }}</h2>
        <p>{{ d.from | date: 'dd-MMM-y' }} to {{ d.to | date: 'dd-MMM-y' }}. Highest first.</p>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Vendor</th>
                <th scope="col">Service</th>
                <th scope="col">Level</th>
                <th scope="col">Score</th>
                <th scope="col">Files</th>
                <th scope="col">Sampled</th>
                <th scope="col">On time</th>
                <th scope="col">Positive</th>
                <th scope="col">Negative</th>
                <th scope="col">Customer negative</th>
              </tr>
            </thead>
            <tbody>
              @for (v of d.vendors; track v.key + v.level) {
                <tr>
                  <th scope="row">
                    <a [routerLink]="['/performance/vendors', v.key]">{{ v.name }}</a><br /><span
                      class="small muted"
                      >{{ v.key }}</span
                    >
                  </th>
                  <td>{{ v.service }}</td>
                  <td>{{ v.level }}</td>
                  <td>
                    @if (v.line.total !== null) {
                      <strong>{{ v.line.total }}</strong>
                    } @else {
                      <span class="small muted">None yet</span>
                    }
                  </td>
                  <td>{{ v.line.files }}</td>
                  <td>{{ v.line.sampled }} ({{ v.line.sampledPct }}%)</td>
                  <td>{{ v.line.tat }}%</td>
                  <td>{{ v.line.positive }}%</td>
                  <td>{{ v.line.negative }}%</td>
                  <td>{{ v.line.customerNegative }}%</td>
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
export class PerformanceList {
  private readonly api = inject(PerformanceApi);
  protected readonly data = signal<ScorePage | null>(null);
  protected readonly page = signal(0);
  protected readonly problem = signal('');
  protected readonly form = new FormGroup({
    text: new FormControl('', { nonNullable: true }),
    service: new FormControl('', { nonNullable: true }),
    level: new FormControl('', { nonNullable: true }),
    customer: new FormControl('', { nonNullable: true }),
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
        await this.api.post<ScorePage>('performance/search', {
          text: v.text || null,
          service: v.service || null,
          level: v.level ? Number(v.level) : null,
          customer: v.customer || null,
          page: this.page(),
        }),
      );
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
