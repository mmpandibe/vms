import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';
import { SetupApi } from '../setup/setup-api';

interface Item {
  code: string;
  name: string;
  isActive: boolean;
  fixed: boolean;
  capacity: string[] | null;
  billing: string[] | null;
}

interface List {
  code: string;
  name: string;
  namedByText: boolean;
  items: Item[];
}

interface View {
  lists: List[];
  units: { code: string; name: string }[];
  holidays: { id: string; date: string; name: string }[];
}

/** Lists people choose from, and holidays. */
@Component({
  selector: 'vms-lists',
  imports: [DatePipe, Dialog, ErrorSummary, ReactiveFormsModule],
  template: `
    <h1 id="title" tabindex="-1">Lists and holidays</h1>
    <p>Items are retired, not deleted, because records keep them.</p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      <div class="field narrow">
        <label for="which">List</label>
        <select id="which" (change)="choose($event)">
          @for (l of v.lists; track l.code) {
            <option [value]="l.code">{{ l.name }}</option>
          }
        </select>
      </div>
      @if (list(); as l) {
        <section class="panel card" aria-labelledby="items">
          <h2 id="items">{{ l.name }}</h2>
          <div class="scroll" tabindex="0" role="region" aria-labelledby="items">
            <table class="table">
              <thead>
                <tr>
                  <th scope="col">Name</th>
                  @if (!l.namedByText) {
                    <th scope="col">Code</th>
                  }
                  @if (l.code === 'services') {
                    <th scope="col">Capacity and jobs in</th>
                    <th scope="col">Rates in</th>
                  }
                  <th scope="col">Status</th>
                  <th scope="col">Actions</th>
                </tr>
              </thead>
              <tbody>
                @for (i of l.items; track i.code) {
                  <tr>
                    <th scope="row">{{ i.name }}</th>
                    @if (!l.namedByText) {
                      <td>{{ i.code }}</td>
                    }
                    @if (l.code === 'services') {
                      <td>{{ unitNames(i.capacity) }}</td>
                      <td>{{ unitNames(i.billing) }}</td>
                    }
                    <td>
                      <span class="tag" [class.good]="i.isActive">{{
                        i.isActive ? 'Offered' : 'Retired'
                      }}</span>
                    </td>
                    <td>
                      <div class="row">
                        @if (!i.fixed) {
                          <button class="btn" type="button" (click)="ask(i)">
                            Rename<span class="visually-hidden"> {{ i.name }}</span>
                          </button>
                          <button class="btn" type="button" (click)="retire(l, i)">
                            {{ i.isActive ? 'Retire' : 'Offer again'
                            }}<span class="visually-hidden"> {{ i.name }}</span>
                          </button>
                        }
                        @if (l.code === 'services') {
                          <button class="btn" type="button" (click)="askUnits(i)">
                            Units<span class="visually-hidden"> of {{ i.name }}</span>
                          </button>
                        }
                      </div>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          <form class="row ask" (submit)="add($event, l)" novalidate>
            @if (!l.namedByText) {
              <div class="field">
                <label for="new-code">Code</label
                ><input id="new-code" autocomplete="off" [formControl]="code" />
              </div>
            }
            <div class="field">
              <label for="new-name">Name</label
              ><input id="new-name" autocomplete="off" [formControl]="name" />
            </div>
            <button class="btn primary" type="submit">Add to the list</button>
          </form>
        </section>
      }
      <section class="panel card" aria-labelledby="days">
        <h2 id="days">Holidays</h2>
        <p>Nobody works on these days. Reminders and free capacity leave them out.</p>
        <ul>
          @for (h of v.holidays; track h.id) {
            <li class="row">
              <span>{{ h.date | date: 'dd-MMM-y' }}, {{ h.name }}</span>
              <button class="btn" type="button" (click)="removeDay(h.id)">
                Remove<span class="visually-hidden"> {{ h.name }}</span>
              </button>
            </li>
          } @empty {
            <li>No holidays yet.</li>
          }
        </ul>
        <form class="row ask" (submit)="addDay($event)" novalidate>
          <div class="field">
            <label for="day">Day</label><input id="day" type="date" [formControl]="day" />
          </div>
          <div class="field">
            <label for="day-name">Name of the holiday</label
            ><input id="day-name" autocomplete="off" [formControl]="dayName" />
          </div>
          <button class="btn" type="submit">Add the holiday</button>
        </form>
      </section>
    }
    <vms-dialog
      dialogId="rename"
      [heading]="'Rename ' + (renaming()?.name ?? '')"
      [open]="renaming() !== null"
      (closed)="renaming.set(null)"
    >
      <form class="stack" (submit)="rename($event)" novalidate>
        <div class="field">
          <label for="to-name">New name</label
          ><input id="to-name" autocomplete="off" [formControl]="toName" />
        </div>
        <span class="error" role="alert">{{ dialogProblem() }}</span>
        <div class="row">
          <button class="btn primary" type="submit">Save</button>
          <button class="btn" type="button" (click)="renaming.set(null)">Cancel</button>
        </div>
      </form>
    </vms-dialog>
    <vms-dialog
      dialogId="units"
      [heading]="'Units of ' + (measuring()?.name ?? '')"
      [open]="measuring() !== null"
      (closed)="measuring.set(null)"
    >
      <form class="stack" (submit)="saveUnits($event)" novalidate>
        <fieldset>
          <legend>Capacity and jobs are counted in</legend>
          <div class="row">
            @for (u of view()?.units; track u.code) {
              <label class="pick"
                ><input
                  type="checkbox"
                  [checked]="capacity().includes(u.code)"
                  (change)="toggle(capacity, u.code)"
                />{{ u.name }}</label
              >
            }
          </div>
        </fieldset>
        <fieldset>
          <legend>Rates are counted in</legend>
          <div class="row">
            @for (u of view()?.units; track u.code) {
              <label class="pick"
                ><input
                  type="checkbox"
                  [checked]="billing().includes(u.code)"
                  (change)="toggle(billing, u.code)"
                />{{ u.name }}</label
              >
            }
          </div>
        </fieldset>
        <span class="error" role="alert">{{ dialogProblem() }}</span>
        <div class="row">
          <button class="btn primary" type="submit">Save</button>
          <button class="btn" type="button" (click)="measuring.set(null)">Cancel</button>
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
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(200px, 100%), 1fr));
      gap: 8px 12px;
    }
    .ask {
      align-items: flex-end;
    }
    .error:empty {
      display: none;
    }
    td .btn {
      white-space: nowrap;
    }
    ul {
      margin: 0;
      padding: 0;
      list-style: none;
    }
    li {
      padding: 2px 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Lists {
  private readonly api = inject(SetupApi);
  protected readonly view = signal<View | null>(null);
  protected readonly which = signal('services');
  protected readonly list = computed(
    () => this.view()?.lists.find((l) => l.code === this.which()) ?? null,
  );
  protected readonly renaming = signal<Item | null>(null);
  protected readonly measuring = signal<Item | null>(null);
  protected readonly capacity = signal<string[]>([]);
  protected readonly billing = signal<string[]>([]);
  protected readonly problem = signal('');
  protected readonly dialogProblem = signal('');
  protected readonly said = signal('');
  protected readonly code = new FormControl('', { nonNullable: true });
  protected readonly name = new FormControl('', { nonNullable: true });
  protected readonly toName = new FormControl('', { nonNullable: true });
  protected readonly day = new FormControl('', { nonNullable: true });
  protected readonly dayName = new FormControl('', { nonNullable: true });

  constructor() {
    void this.load();
  }

  protected choose(event: Event): void {
    this.which.set((event.target as HTMLSelectElement).value);
    this.said.set('');
    this.problem.set('');
  }

  protected unitNames(codes: string[] | null): string {
    return (codes ?? [])
      .map((c) => this.view()?.units.find((u) => u.code === c)?.name ?? c)
      .join(', ');
  }

  protected toggle(list: typeof this.capacity, value: string): void {
    list.update((l) => (l.includes(value) ? l.filter((x) => x !== value) : [...l, value]));
  }

  protected ask(item: Item): void {
    this.dialogProblem.set('');
    this.toName.setValue(item.name);
    this.renaming.set(item);
  }

  protected askUnits(item: Item): void {
    this.dialogProblem.set('');
    this.capacity.set(item.capacity ?? []);
    this.billing.set(item.billing ?? []);
    this.measuring.set(item);
  }

  protected async add(event: Event, list: List): Promise<void> {
    event.preventDefault();
    const name = this.name.value;
    await this.run(`${name} was added.`, async () => {
      await this.api.post('lists/' + list.code, { code: this.code.value, name });
      this.code.setValue('');
      this.name.setValue('');
    });
  }

  protected retire(list: List, item: Item): Promise<void> {
    return this.run(`${item.name} is ${item.isActive ? 'retired' : 'offered again'}.`, () =>
      this.api.put('lists/' + list.code, {
        code: item.code,
        name: item.name,
        isActive: !item.isActive,
      }),
    );
  }

  protected async rename(event: Event): Promise<void> {
    event.preventDefault();
    const item = this.renaming()!;
    await this.inDialog(this.renaming, 'The name was saved.', () =>
      this.api.put('lists/' + this.which(), {
        code: item.code,
        name: this.toName.value,
        isActive: item.isActive,
      }),
    );
  }

  protected async saveUnits(event: Event): Promise<void> {
    event.preventDefault();
    const item = this.measuring()!;
    await this.inDialog(this.measuring, 'The units were saved.', () =>
      this.api.put(`lists/${item.code}/units`, {
        capacity: this.capacity(),
        billing: this.billing(),
      }),
    );
  }

  protected async addDay(event: Event): Promise<void> {
    event.preventDefault();
    await this.run('The holiday was added.', async () => {
      await this.api.post('holidays', { date: this.day.value || null, name: this.dayName.value });
      this.day.setValue('');
      this.dayName.setValue('');
    });
  }

  protected removeDay(id: string): Promise<void> {
    return this.run('The holiday was removed.', () => this.api.delete('holidays/' + id));
  }

  private async inDialog(
    dialog: typeof this.renaming,
    text: string,
    work: () => Promise<unknown>,
  ): Promise<void> {
    this.dialogProblem.set('');
    try {
      await work();
      dialog.set(null);
      await this.done(text);
    } catch (error) {
      this.dialogProblem.set(say(codeOf(error)));
    }
  }

  private async run(text: string, work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work();
      await this.done(text);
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
    try {
      this.view.set(await this.api.get<View>('lists'));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
