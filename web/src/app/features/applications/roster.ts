import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';

interface Row {
  key: string;
  name: string | null;
  service: string;
  unit: string | null;
  since: string;
  status: 'standby' | 'working' | 'unavailable';
  capacity: { unitName: string; perDay: number } | null;
  absences: { id: string; from: string; to: string; reason: string | null }[] | null;
}

interface View {
  total: number;
  pages: number;
  counts: { all: number; standby: number; working: number; unavailable: number };
  services: { code: string; name: string }[];
  seesDates: boolean;
  seesReason: boolean;
  mayEdit: boolean;
  vendors: Row[];
}

const STATUS = { standby: 'Standby', working: 'Working', unavailable: 'Unavailable' } as const;

/** Vendors that are ready for work. */
@Component({
  selector: 'vms-roster',
  imports: [DatePipe, Dialog, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <h1 id="title" tabindex="-1">Active roster</h1>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="filter">
      <h2 id="filter" class="visually-hidden">Filter</h2>
      <form class="filters" role="search" [formGroup]="form" (submit)="find($event)">
        <div class="field">
          <label for="text">Name or key</label>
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
          <label for="status">Status</label>
          <select id="status" formControlName="status">
            <option value="">Any status</option>
            <option value="standby">Standby</option>
            <option value="working">Working</option>
            <option value="unavailable">Unavailable</option>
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
        <div class="row between">
          <h2 id="found" tabindex="-1">{{ d.total }} {{ d.total === 1 ? 'entry' : 'entries' }}</h2>
          <span class="small"
            >{{ d.counts.standby }} on standby, {{ d.counts.working }} working,
            {{ d.counts.unavailable }} unavailable</span
          >
        </div>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Vendor</th>
                <th scope="col">Service</th>
                <th scope="col">Business unit</th>
                <th scope="col">Capacity in a day</th>
                <th scope="col">Status</th>
                @if (d.seesDates) {
                  <th scope="col">Absences</th>
                }
              </tr>
            </thead>
            <tbody>
              @for (row of d.vendors; track row.key) {
                <tr>
                  <th scope="row">
                    <a [routerLink]="['/applications', row.key]"
                      >{{ row.name ?? 'Vendor' }} ({{ row.key }})</a
                    >
                  </th>
                  <td>{{ row.service }}</td>
                  <td>{{ row.unit }}</td>
                  <td>
                    {{ row.capacity ? row.capacity.perDay + ' ' + row.capacity.unitName : '' }}
                  </td>
                  <td>
                    <span
                      class="tag"
                      [class.good]="row.status === 'standby'"
                      [class.warn]="row.status === 'unavailable'"
                      >{{ words[row.status] }}</span
                    >
                  </td>
                  @if (d.seesDates) {
                    <td>
                      @for (a of row.absences; track a.id) {
                        <div class="row">
                          <span
                            >{{ a.from | date: 'dd-MMM-y' }} to {{ a.to | date: 'dd-MMM-y'
                            }}{{ a.reason ? ', ' + a.reason : '' }}</span
                          >
                          @if (d.mayEdit) {
                            <button class="btn" type="button" (click)="remove(row, a.id)">
                              Remove<span class="visually-hidden">
                                the absence of {{ row.name }} from
                                {{ a.from | date: 'dd-MMM-y' }}</span
                              >
                            </button>
                          }
                        </div>
                      }
                      @if (d.mayEdit) {
                        <button class="btn" type="button" (click)="ask(row)">
                          Add days<span class="visually-hidden"> for {{ row.name }}</span>
                        </button>
                      }
                    </td>
                  }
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
        <p class="small muted">
          Standby: ready for work. Working: has a job that is not done. Unavailable: away today.
        </p>
      </section>
    }
    <vms-dialog
      dialogId="absence"
      [heading]="'Days away: ' + (asking()?.name ?? '')"
      [open]="asking() !== null"
      (closed)="asking.set(null)"
    >
      <form class="stack" (submit)="add($event)" novalidate>
        <div class="field">
          <label for="from">First day *</label>
          <input
            id="from"
            type="date"
            aria-required="true"
            aria-describedby="absence-error"
            [formControl]="from"
          />
        </div>
        <div class="field">
          <label for="to">Last day *</label>
          <input
            id="to"
            type="date"
            aria-required="true"
            aria-describedby="absence-error"
            [formControl]="to"
          />
        </div>
        <span class="error" id="absence-error">{{ error() }}</span>
        <div class="row">
          <button class="btn primary" type="submit">Add</button>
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
    th a {
      display: inline-block;
      min-height: 24px;
      font-weight: 600;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Roster {
  private readonly http = inject(HttpClient);
  protected readonly data = signal<View | null>(null);
  protected readonly page = signal(0);
  protected readonly asking = signal<Row | null>(null);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly error = signal('');
  protected readonly words = STATUS;
  protected readonly from = new FormControl('', { nonNullable: true });
  protected readonly to = new FormControl('', { nonNullable: true });
  protected readonly form = new FormGroup({
    text: new FormControl('', { nonNullable: true }),
    service: new FormControl('', { nonNullable: true }),
    status: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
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
    setTimeout(() => document.getElementById('found')?.focus());
  }

  protected ask(row: Row): void {
    this.error.set('');
    this.from.setValue('');
    this.to.setValue('');
    this.asking.set(row);
  }

  protected async add(event: Event): Promise<void> {
    event.preventDefault();
    const row = this.asking()!;
    this.error.set('');
    if (!this.from.value || !this.to.value || this.to.value < this.from.value) {
      this.error.set(say('absence'));
      document.getElementById(this.from.value ? 'to' : 'from')?.focus();
      return;
    }
    try {
      await firstValueFrom(
        this.http.post(`/api/roster/${row.key}/absences`, {
          from: this.from.value,
          to: this.to.value,
        }),
      );
      this.asking.set(null);
      await this.done(`The days for ${row.name ?? 'the vendor'} were added.`);
    } catch (error) {
      this.error.set(say(codeOf(error)));
      document.getElementById('from')?.focus();
    }
  }

  protected async remove(row: Row, id: string): Promise<void> {
    this.problem.set('');
    try {
      await firstValueFrom(this.http.delete(`/api/roster/${row.key}/absences/${id}`));
      await this.done(`The days for ${row.name ?? 'the vendor'} were removed.`);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async done(text: string): Promise<void> {
    await this.load();
    this.said.set(text);
    document.getElementById('title')?.focus();
  }

  private async load(): Promise<void> {
    this.problem.set('');
    this.said.set('');
    const value = this.form.getRawValue();
    try {
      this.data.set(
        await firstValueFrom(
          this.http.post<View>('/api/roster/search', {
            text: value.text || null,
            service: value.service || null,
            status: value.status || null,
            page: this.page(),
          }),
        ),
      );
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
