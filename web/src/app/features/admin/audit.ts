import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Session } from '../../core/session';
import { ErrorSummary } from '../../ui/error-summary';
import { AdminApi, AuditCheck, AuditPage } from './admin-api';

@Component({
  selector: 'vms-audit',
  imports: [DatePipe, DecimalPipe, ErrorSummary, ReactiveFormsModule],
  template: `
    <div class="row between">
      <h1>Audit log</h1>
      @if (session.can('audit.check')) {
        <button class="btn" type="button" [attr.aria-disabled]="checking()" (click)="check()">
          Check that nothing was changed
        </button>
      }
    </div>
    <p>Reading this log is also written to it.</p>
    <div role="status">
      @if (result(); as r) {
        <p class="note" [class.good]="r.isIntact" [class.bad]="!r.isIntact">
          @if (r.isIntact) {
            All {{ r.entries | number }} entries are complete and unchanged.
          } @else {
            Something was changed or removed at entry {{ r.firstProblemAt }}. Tell the security
            officer.
          }
        </p>
      }
    </div>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="filter">
      <h2 id="filter" class="visually-hidden">Filter</h2>
      <form class="filters" [formGroup]="form" (submit)="find($event)">
        <div class="field">
          <label for="from">From</label>
          <input id="from" type="date" formControlName="from" />
        </div>
        <div class="field">
          <label for="to">To</label>
          <input id="to" type="date" formControlName="to" />
        </div>
        <div class="field">
          <label for="action">Action starts with</label>
          <input id="action" type="text" autocomplete="off" formControlName="action" />
        </div>
        <div><button class="btn" type="submit">Show</button></div>
      </form>
    </section>
    <section class="panel card" aria-labelledby="entries">
      <h2 id="entries" tabindex="-1">Entries, newest first</h2>
      <div class="scroll" tabindex="0" role="region" aria-labelledby="entries">
        <table class="table">
          <thead>
            <tr>
              <th scope="col">No.</th>
              <th scope="col">When</th>
              <th scope="col">Who</th>
              <th scope="col">Action</th>
              <th scope="col">Record</th>
              <th scope="col">Details</th>
              <th scope="col">Result</th>
            </tr>
          </thead>
          <tbody>
            @for (entry of data()?.entries; track entry.entryNo) {
              <tr>
                <td>{{ entry.entryNo }}</td>
                <td class="nowrap">{{ entry.at | date: 'd MMM y, HH:mm:ss' }}</td>
                <td>
                  {{
                    entry.actor ??
                      (entry.actorUserId ? 'User ' + entry.actorUserId.slice(-8) : 'Not signed in')
                  }}
                </td>
                <td>{{ entry.action }}</td>
                <td>
                  {{ entry.recordType }}{{ entry.recordId ? ' ' + entry.recordId.slice(-8) : '' }}
                </td>
                <td>{{ details(entry.fieldGroups, entry.purpose) }}</td>
                <td>{{ entry.result }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <nav class="row" aria-label="Pages">
        <button
          class="btn"
          type="button"
          [attr.aria-disabled]="starts().length === 0"
          (click)="newer()"
        >
          Newer
        </button>
        <button class="btn" type="button" [attr.aria-disabled]="!data()?.more" (click)="older()">
          Older
        </button>
      </nav>
    </section>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .nowrap {
      white-space: nowrap;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Audit {
  private readonly api = inject(AdminApi);
  protected readonly session = inject(Session);
  protected readonly data = signal<AuditPage | null>(null);
  protected readonly result = signal<AuditCheck | null>(null);
  protected readonly checking = signal(false);
  protected readonly problem = signal('');
  /** Where each older page starts, so that going back works. */
  protected readonly starts = signal<number[]>([]);
  protected readonly form = new FormGroup({
    from: new FormControl('', { nonNullable: true }),
    to: new FormControl('', { nonNullable: true }),
    action: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  protected details(groups: string | null, purpose: string | null): string {
    return [groups, purpose].filter(Boolean).join(', ');
  }

  protected find(event: Event): Promise<void> {
    event.preventDefault();
    this.starts.set([]);
    return this.show();
  }

  protected async older(): Promise<void> {
    const page = this.data();
    if (page?.more) {
      this.starts.update((s) => [...s, page.entries[page.entries.length - 1].entryNo]);
      await this.show();
    }
  }

  protected async newer(): Promise<void> {
    if (this.starts().length) {
      this.starts.update((s) => s.slice(0, -1));
      await this.show();
    }
  }

  protected async check(): Promise<void> {
    if (this.checking()) {
      return;
    }
    this.checking.set(true);
    this.problem.set('');
    this.result.set(null);
    try {
      this.result.set(await this.api.check());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    } finally {
      this.checking.set(false);
    }
  }

  private async show(): Promise<void> {
    await this.load();
    document.getElementById('entries')?.focus();
  }

  private async load(): Promise<void> {
    this.problem.set('');
    const value = this.form.getRawValue();
    // The dates are days of this person's own time zone.
    const day = (text: string, plus: number): string | null => {
      if (!text) {
        return null;
      }
      const date = new Date(text + 'T00:00:00');
      date.setDate(date.getDate() + plus);
      return date.toISOString();
    };
    try {
      this.data.set(
        await this.api.audit({
          from: day(value.from, 0),
          to: day(value.to, 1),
          action: value.action || null,
          before: this.starts().at(-1) ?? null,
          size: 50,
        }),
      );
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
