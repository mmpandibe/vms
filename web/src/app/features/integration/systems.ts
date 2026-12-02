import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';
import { SetupApi, fieldsOf } from '../setup/setup-api';

interface Client {
  id: string;
  name: string;
  keyId: string;
  operations: string[];
  customers: string[];
  unknownService: string;
  ratePerMinute: number;
  eventUrl: string | null;
  isActive: boolean;
  oldSecretUntil: string | null;
  version: string;
  vendors: { id: string; name: string; code: string }[];
  candidates: { vendorId: string; name: string }[];
}

interface View {
  operations: string[];
  customers: { id: string; name: string }[];
  clients: Client[];
  failed: {
    id: string;
    eventType: string;
    createdAt: string;
    attempts: number;
    externalId: string | null;
    clientId: string | null;
  }[];
}

const OPERATIONS: Readonly<Record<string, string>> = {
  'job.create': 'Create a job',
  'job.files': 'Add files',
  'job.allocation': 'Record an allocation',
  'job.completion': 'Record a completion',
  'job.withdrawal': 'Withdraw',
  'job.read': 'Read the status',
};
const FIELDS = ['name', 'operations', 'customers', 'unknownService', 'rate', 'eventUrl'];

/** Connected systems such as SMART, nCollab or WMS. */
@Component({
  selector: 'vms-systems',
  imports: [DatePipe, Dialog, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <div class="row between">
      <h1 id="title" tabindex="-1">Connected systems</h1>
      <span class="row">
        <a class="btn" routerLink="/admin/calls">Call log</a>
        @if (view()) {
          <button class="btn primary" type="button" (click)="edit(null)">Add a system</button>
        }
      </span>
    </div>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (editing(); as e) {
      <form
        class="panel card"
        aria-labelledby="form-title"
        [formGroup]="form"
        (submit)="save($event)"
        novalidate
      >
        <h2 id="form-title" tabindex="-1">
          {{ e.client ? 'Change ' + e.client.name : 'Add a system' }}
        </h2>
        <div class="grid">
          <div class="field">
            <label for="name">Name *</label
            ><input
              id="name"
              autocomplete="off"
              aria-required="true"
              aria-describedby="name-error"
              [attr.aria-invalid]="errors()['name'] ? true : null"
              formControlName="name"
            /><span class="error" id="name-error">{{ errors()['name'] }}</span>
          </div>
          <div class="field">
            <label for="rate">Calls in a minute, at most *</label
            ><input
              id="rate"
              autocomplete="off"
              inputmode="numeric"
              aria-required="true"
              aria-describedby="rate-error"
              [attr.aria-invalid]="errors()['rate'] ? true : null"
              formControlName="rate"
            /><span class="error" id="rate-error">{{ errors()['rate'] }}</span>
          </div>
          <div class="field">
            <label for="eventUrl">Address for events (https)</label
            ><input
              id="eventUrl"
              autocomplete="off"
              inputmode="url"
              aria-describedby="eventUrl-error"
              [attr.aria-invalid]="errors()['eventUrl'] ? true : null"
              formControlName="eventUrl"
            /><span class="error" id="eventUrl-error">{{ errors()['eventUrl'] }}</span>
          </div>

          <div class="field">
            <label for="unknownService">A service that VMS does not know *</label>
            <select id="unknownService" formControlName="unknownService">
              <option value="refuse">Refuse the call</option>
              <option value="manual">Give it to a person</option>
            </select>
          </div>
        </div>
        <fieldset id="operations" tabindex="-1" aria-describedby="operations-error">
          <legend>Allowed calls *</legend>
          <div class="row">
            @for (o of view()!.operations; track o) {
              <label class="pick"
                ><input
                  type="checkbox"
                  [checked]="operations().includes(o)"
                  (change)="toggle(operations, o)"
                />{{ names[o] ?? o }}</label
              >
            }
          </div>
          <span class="error" id="operations-error">{{ errors()['operations'] }}</span>
        </fieldset>
        <fieldset id="customers" tabindex="-1" aria-describedby="customers-error">
          <legend>Customers *</legend>
          <div class="row">
            @for (c of view()!.customers; track c.id) {
              <label class="pick"
                ><input
                  type="checkbox"
                  [checked]="customers().includes(c.id)"
                  (change)="toggle(customers, c.id)"
                />{{ c.name }}</label
              >
            } @empty {
              <span>No customers yet. A BU Head adds them.</span>
            }
          </div>
          <span class="error" id="customers-error">{{ errors()['customers'] }}</span>
        </fieldset>
        @if (e.client) {
          <label class="pick" for="isActive"
            ><input id="isActive" type="checkbox" formControlName="isActive" />Calls are
            accepted</label
          >
        }
        <div class="row">
          <button class="btn primary" type="submit">Save</button>
          <button class="btn" type="button" (click)="close()">Cancel</button>
        </div>
      </form>
    }
    @if (view(); as v) {
      @for (c of v.clients; track c.id) {
        <section class="panel card" [attr.aria-labelledby]="'c-' + c.id">
          <div class="row between">
            <h2 [id]="'c-' + c.id">{{ c.name }}</h2>
            <span class="tag" [class.good]="c.isActive">{{
              c.isActive ? 'Active' : 'Stopped'
            }}</span>
          </div>
          <dl class="facts">
            <dt>Key</dt>
            <dd>
              <code>{{ c.keyId }}</code>
            </dd>
            <dt>Allowed calls</dt>
            <dd>{{ list(c) }}</dd>
            <dt>Events go to</dt>
            <dd>{{ c.eventUrl ?? 'Nowhere' }}</dd>
            @if (c.oldSecretUntil) {
              <dt>Old secret works until</dt>
              <dd>{{ c.oldSecretUntil | date: 'dd-MMM-y, HH:mm' }}</dd>
            }
          </dl>
          <div class="row">
            <button class="btn" type="button" (click)="edit(c)">
              Change<span class="visually-hidden"> {{ c.name }}</span>
            </button>
            <button class="btn" type="button" (click)="renewing.set(c)">
              Renew the secret<span class="visually-hidden"> of {{ c.name }}</span>
            </button>
          </div>
          <details>
            <summary>
              Vendor codes ({{ c.vendors.length }})<span class="visually-hidden">
                of {{ c.name }}</span
              >
            </summary>
            <ul>
              @for (p of c.vendors; track p.id) {
                <li class="row">
                  <span
                    ><code>{{ p.code }}</code> {{ p.name }}</span
                  >
                  <button class="btn" type="button" (click)="removeVendor(c, p.id)">
                    Remove<span class="visually-hidden"> {{ p.name }}</span>
                  </button>
                </li>
              }
            </ul>
            @if (c.candidates.length) {
              <form class="row ask" (submit)="addVendor($event, c)" novalidate>
                <div class="field">
                  <label [for]="'v-' + c.id">Vendor of these customers</label>
                  <select [id]="'v-' + c.id" #vendor>
                    <option value="">Choose</option>
                    @for (x of c.candidates; track x.vendorId) {
                      <option [value]="x.vendorId">{{ x.name }}</option>
                    }
                  </select>
                </div>
                <div class="field">
                  <label [for]="'k-' + c.id">Code in the other system</label>
                  <input [id]="'k-' + c.id" autocomplete="off" />
                </div>
                <button class="btn" type="submit">Add the code</button>
              </form>
            }
          </details>
        </section>
      } @empty {
        <p>No system is connected yet.</p>
      }
      @if (v.failed.length) {
        <section class="panel card" aria-labelledby="failed">
          <h2 id="failed">Events that could not be sent</h2>
          <div class="scroll" tabindex="0" role="region" aria-labelledby="failed">
            <table class="table">
              <thead>
                <tr>
                  <th scope="col">Event</th>
                  <th scope="col">Job</th>
                  <th scope="col">From</th>
                  <th scope="col">Tries</th>
                  <th scope="col">Actions</th>
                </tr>
              </thead>
              <tbody>
                @for (f of v.failed; track f.id) {
                  <tr>
                    <th scope="row">{{ f.eventType }}</th>
                    <td>{{ f.externalId }}</td>
                    <td>{{ f.createdAt | date: 'dd-MMM-y, HH:mm' }}</td>
                    <td>{{ f.attempts }}</td>
                    <td>
                      <button class="btn" type="button" (click)="resend(f.id)">
                        Send again<span class="visually-hidden">
                          {{ f.eventType }} {{ f.externalId }}</span
                        >
                      </button>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
    }
    <vms-dialog
      dialogId="secret"
      heading="The secret, shown only now"
      [open]="secret() !== null"
      (closed)="closeSecret()"
    >
      <p>Give it to the other system in a safe way. VMS does not show it again.</p>
      @if (secret(); as s) {
        <p>
          Key: <code class="long">{{ s.key }}</code>
        </p>
        <p>
          Secret: <code class="long">{{ s.secret }}</code>
        </p>
      }
      <div>
        <button class="btn primary" type="button" (click)="closeSecret()">I have saved it</button>
      </div>
    </vms-dialog>
    <vms-dialog
      dialogId="renew"
      [heading]="'Renew the secret of ' + (renewing()?.name ?? '') + '?'"
      [open]="renewing() !== null"
      (closed)="renewing.set(null)"
    >
      <p>The present secret works for 7 more days.</p>
      <div class="row">
        <button class="btn primary" type="button" (click)="renew()">Renew</button>
        <button class="btn" type="button" (click)="renewing.set(null)">Cancel</button>
      </div>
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
    summary {
      min-height: 24px;
      cursor: pointer;
    }
    ul {
      margin: 0;
      padding: 0;
      list-style: none;
    }
    .long,
    dd code {
      overflow-wrap: anywhere;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Systems {
  private readonly api = inject(SetupApi);
  protected readonly view = signal<View | null>(null);
  protected readonly editing = signal<{ client: Client | null } | null>(null);
  protected readonly renewing = signal<Client | null>(null);
  protected readonly secret = signal<{ key: string; secret: string } | null>(null);
  protected readonly operations = signal<string[]>([]);
  protected readonly customers = signal<string[]>([]);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly names = OPERATIONS;
  protected readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true }),
    rate: new FormControl('60', { nonNullable: true }),
    eventUrl: new FormControl('', { nonNullable: true }),
    unknownService: new FormControl('refuse', { nonNullable: true }),
    isActive: new FormControl(true, { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  protected list(c: Client): string {
    return c.operations.map((o) => OPERATIONS[o] ?? o).join(', ');
  }

  protected toggle(list: typeof this.operations, value: string): void {
    list.update((l) => (l.includes(value) ? l.filter((x) => x !== value) : [...l, value]));
  }

  protected edit(client: Client | null): void {
    this.errors.set({});
    this.said.set('');
    this.form.setValue({
      name: client?.name ?? '',
      rate: String(client?.ratePerMinute ?? 60),
      eventUrl: client?.eventUrl ?? '',
      unknownService: client?.unknownService ?? 'refuse',
      isActive: client?.isActive ?? true,
    });
    this.operations.set(client?.operations ?? [...(this.view()?.operations ?? [])]);
    this.customers.set(client?.customers ?? []);
    this.editing.set({ client });
    setTimeout(() => document.getElementById('form-title')?.focus());
  }

  protected close(): void {
    this.editing.set(null);
    document.getElementById('title')?.focus();
  }

  protected closeSecret(): void {
    this.secret.set(null);
    setTimeout(() => document.getElementById('title')?.focus());
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const client = this.editing()!.client;
    const v = this.form.getRawValue();
    const rate = Number(v.rate);
    const body = {
      name: v.name,
      operations: this.operations(),
      customers: this.customers(),
      unknownService: v.unknownService,
      ratePerMinute: Number.isInteger(rate) ? rate : null,
      eventUrl: v.eventUrl || null,
      isActive: v.isActive,
      version: client?.version ?? null,
    };
    this.errors.set({});
    this.problem.set('');
    try {
      if (client) {
        await this.api.put('integration/clients/' + client.id, body);
        await this.done('The system was saved.');
      } else {
        const made = await this.api.post<{ keyId: string; secret: string }>(
          'integration/clients',
          body,
        );
        await this.done('The system was added.');
        this.secret.set({ key: made.keyId, secret: made.secret });
      }
    } catch (error) {
      const fields = fieldsOf(error);
      if (fields) {
        this.errors.set(fields);
        setTimeout(() => document.getElementById(FIELDS.find((f) => fields[f]) ?? '')?.focus());
      } else if (codeOf(error) !== 'prove-again') {
        this.problem.set(say(codeOf(error)));
      }
    }
  }

  protected async renew(): Promise<void> {
    const client = this.renewing()!;
    this.renewing.set(null);
    this.problem.set('');
    try {
      const { secret } = await this.api.post<{ secret: string }>(
        `integration/clients/${client.id}/secret`,
        {},
      );
      await this.done('The secret was renewed.');
      this.secret.set({ key: client.keyId, secret });
    } catch (error) {
      if (codeOf(error) !== 'prove-again') {
        this.problem.set(say(codeOf(error)));
      }
    }
  }

  protected addVendor(event: Event, client: Client): Promise<void> {
    event.preventDefault();
    const value = (id: string): string =>
      (document.getElementById(id + client.id) as HTMLInputElement).value;
    return this.run('The code was added.', () =>
      this.api.post(`integration/clients/${client.id}/vendors`, {
        vendorId: value('v-') || null,
        code: value('k-').trim(),
      }),
    );
  }

  protected removeVendor(client: Client, partner: string): Promise<void> {
    return this.run('The code was removed.', () =>
      this.api.delete(`integration/clients/${client.id}/vendors/${partner}`),
    );
  }

  protected resend(id: string): Promise<void> {
    return this.run('The event is sent again.', () =>
      this.api.post(`integration/events/${id}/resend`, {}),
    );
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
    this.editing.set(null);
    await this.load();
    this.said.set(text);
    document.getElementById('title')?.focus();
  }

  private async load(): Promise<void> {
    try {
      this.view.set(await this.api.get<View>('integration/clients'));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
