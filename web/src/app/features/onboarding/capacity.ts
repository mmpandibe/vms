import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';

interface Item {
  code: string;
  name: string;
}

interface Service extends Item {
  units: Item[];
  now: { unit: string; perDay: number } | null;
}

interface View {
  services: Service[];
  absences: { id: string; from: string; to: string; reason: string | null }[];
  reasons: Item[];
}

@Component({
  selector: 'vms-capacity',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule],
  template: `
    <h1 id="title" tabindex="-1">Capacity and absences</h1>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      @for (service of v.services; track service.code) {
        <form
          class="panel card"
          [attr.aria-labelledby]="'s-' + service.code"
          (submit)="save($event, service)"
          novalidate
        >
          <h2 [id]="'s-' + service.code">{{ service.name }}</h2>
          <div class="row ask">
            <div class="field">
              <label [for]="'amount-' + service.code">How much can you do in a day? *</label>
              <input
                [id]="'amount-' + service.code"
                type="text"
                inputmode="decimal"
                autocomplete="off"
                aria-required="true"
                [attr.aria-describedby]="'error-' + service.code"
                [attr.aria-invalid]="errors()[service.code] ? true : null"
                [formControl]="amounts[service.code]"
              />
            </div>
            <div class="field">
              <label [for]="'unit-' + service.code">Counted in</label>
              <select [id]="'unit-' + service.code" [formControl]="units[service.code]">
                @for (unit of service.units; track unit.code) {
                  <option [value]="unit.code">{{ unit.name }}</option>
                }
              </select>
            </div>
            <button class="btn primary" type="submit">
              Save<span class="visually-hidden"> the capacity for {{ service.name }}</span>
            </button>
          </div>
          <span class="error" [id]="'error-' + service.code">{{ errors()[service.code] }}</span>
        </form>
      } @empty {
        <p>You can enter your capacity as soon as a service of yours is accepted.</p>
      }
      @if (v.services.length) {
        <section class="panel card" aria-labelledby="away">
          <h2 id="away" tabindex="-1">Absences</h2>
          <p>While you are away you get no work. The reason is shown to HR only.</p>
          @if (v.absences.length) {
            <ul>
              @for (a of v.absences; track a.id) {
                <li class="row between">
                  <span
                    >{{ a.from | date: 'dd-MMM-y' }} to {{ a.to | date: 'dd-MMM-y'
                    }}{{ a.reason ? ', ' + a.reason : '' }}</span
                  >
                  <button class="btn" type="button" (click)="remove(a.id)">
                    Remove<span class="visually-hidden">
                      the absence from {{ a.from | date: 'dd-MMM-y' }}</span
                    >
                  </button>
                </li>
              }
            </ul>
          } @else {
            <p>No absences.</p>
          }
          <form class="stack" (submit)="add($event)" novalidate>
            <div class="row ask">
              <div class="field">
                <label for="from">First day *</label>
                <input
                  id="from"
                  type="date"
                  aria-required="true"
                  aria-describedby="absence-error"
                  [attr.aria-invalid]="errors()['absence'] ? true : null"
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
                  [attr.aria-invalid]="errors()['absence'] ? true : null"
                  [formControl]="to"
                />
              </div>
              <div class="field">
                <label for="why">Reason *</label>
                <select
                  id="why"
                  aria-required="true"
                  aria-describedby="why-error"
                  [attr.aria-invalid]="errors()['why'] ? true : null"
                  [formControl]="why"
                >
                  <option value="">Choose</option>
                  @for (r of v.reasons; track r.code) {
                    <option [value]="r.code">{{ r.name }}</option>
                  }
                </select>
              </div>
              <button class="btn" type="submit">Add the absence</button>
            </div>
            <span class="error" id="absence-error">{{ errors()['absence'] }}</span>
            <span class="error" id="why-error">{{ errors()['why'] }}</span>
          </form>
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
    .ask {
      align-items: flex-end;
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
export class Capacity {
  private readonly http = inject(HttpClient);
  protected readonly view = signal<View | null>(null);
  protected amounts: Record<string, FormControl<string>> = {};
  protected units: Record<string, FormControl<string>> = {};
  protected readonly from = new FormControl('', { nonNullable: true });
  protected readonly to = new FormControl('', { nonNullable: true });
  protected readonly why = new FormControl('', { nonNullable: true });
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load();
  }

  protected async save(event: Event, service: Service): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    const perDay = Number(this.amounts[service.code].value.replace(',', '.'));
    if (!(perDay > 0)) {
      this.fail(service.code, say('capacity'), 'amount-' + service.code);
      return;
    }
    await this.run(`${service.name}: the capacity was saved.`, () =>
      firstValueFrom(
        this.http.put('/api/capacity/' + service.code, {
          unit: this.units[service.code].value,
          perDay,
        }),
      ),
    );
  }

  protected async add(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    if (!this.from.value || !this.to.value || this.to.value < this.from.value) {
      this.fail('absence', say('absence'), this.from.value ? 'to' : 'from');
    } else if (!this.why.value) {
      this.fail('why', say('choose'), 'why');
    } else {
      await this.run('The absence was added.', async () => {
        await firstValueFrom(
          this.http.post('/api/absences', {
            from: this.from.value,
            to: this.to.value,
            reason: this.why.value,
          }),
        );
        this.from.setValue('');
        this.to.setValue('');
        this.why.setValue('');
      });
    }
  }

  protected remove(id: string): Promise<void> {
    return this.run('The absence was removed.', () =>
      firstValueFrom(this.http.delete('/api/absences/' + id)),
    );
  }

  private fail(field: string, text: string, focus: string): void {
    this.errors.set({ [field]: text });
    document.getElementById(focus)?.focus();
  }

  private async run(done: string, work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work();
      await this.load();
      this.said.set(done);
      document.getElementById('title')?.focus();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    try {
      const view = await firstValueFrom(this.http.get<View>('/api/capacity'));
      for (const s of view.services) {
        this.amounts[s.code] ??= new FormControl('', { nonNullable: true });
        this.units[s.code] ??= new FormControl('', { nonNullable: true });
        this.amounts[s.code].setValue(s.now ? String(s.now.perDay) : '');
        this.units[s.code].setValue(s.now?.unit ?? s.units[0]?.code ?? '');
      }
      this.view.set(view);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
