import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary, FieldError } from '../../ui/error-summary';
import { TextField } from '../../ui/text-field';
import { fieldErrors } from '../registration/labels';

interface Row {
  id: string;
  name: string | null;
  email: string | null;
  route: string;
  isShortForm: boolean;
  service: string;
  unit: string | null;
  state: string;
  sentAt: string;
  by: string | null;
}

interface View {
  invitations: Row[];
  units: { id: string; name: string }[];
  services: { code: string; name: string }[];
}

const LABELS: Readonly<Record<string, string>> = {
  route: 'Route',
  kind: 'Kind',
  name: 'Name',
  email: 'Email',
  service: 'Service',
  unit: 'Business unit',
  customerChecked: 'Customer',
};

@Component({
  selector: 'vms-invitations',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, TextField],
  template: `
    <h1 id="title" tabindex="-1">Invitations</h1>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" [errors]="summary()" />
    <form
      class="panel card"
      aria-labelledby="new"
      [formGroup]="form"
      (submit)="send($event)"
      novalidate
    >
      <h2 id="new">Invite a vendor</h2>
      <fieldset id="route" tabindex="-1" aria-describedby="route-error">
        <legend>Route *</legend>
        <label class="pick"
          ><input type="radio" value="invited" formControlName="route" />Invited: the BU Head knows
          the vendor and wants to onboard them</label
        >
        <label class="pick"
          ><input type="radio" value="direct" formControlName="route" />Direct: a customer
          recommended the vendor for work related to the customer</label
        >
        <span class="error" id="route-error">{{ errors()['route'] }}</span>
      </fieldset>
      <fieldset id="kind" tabindex="-1" aria-describedby="kind-error">
        <legend>Kind *</legend>
        <div class="row">
          <label class="pick"
            ><input type="radio" value="individual" formControlName="kind" />Individual</label
          >
          <label class="pick"
            ><input type="radio" value="company" formControlName="kind" />Company</label
          >
        </div>
        <span class="error" id="kind-error">{{ errors()['kind'] }}</span>
      </fieldset>
      <div class="grid">
        <vms-text-field
          fieldId="name"
          label="Name *"
          [control]="form.controls.name"
          [error]="errors()['name'] ?? ''"
        />
        <vms-text-field
          fieldId="email"
          label="Email *"
          type="email"
          [control]="form.controls.email"
          [error]="errors()['email'] ?? ''"
        />
        <div class="field">
          <label for="service">Service *</label>
          <select
            id="service"
            formControlName="service"
            aria-required="true"
            aria-describedby="service-error"
            [attr.aria-invalid]="errors()['service'] ? true : null"
          >
            <option value="">Choose</option>
            @for (item of view()?.services; track item.code) {
              <option [value]="item.code">{{ item.name }}</option>
            }
          </select>
          <span class="error" id="service-error">{{ errors()['service'] }}</span>
        </div>
        <div class="field">
          <label for="unit">Business unit *</label>
          <select
            id="unit"
            formControlName="unitId"
            aria-required="true"
            aria-describedby="unit-error"
            [attr.aria-invalid]="errors()['unit'] ? true : null"
          >
            <option value="">Choose</option>
            @for (item of view()?.units; track item.id) {
              <option [value]="item.id">{{ item.name }}</option>
            }
          </select>
          <span class="error" id="unit-error">{{ errors()['unit'] }}</span>
        </div>
      </div>
      @if (direct()) {
        <div class="stack">
          <label class="pick" for="customerChecked"
            ><input
              id="customerChecked"
              type="checkbox"
              formControlName="customerChecked"
              aria-describedby="customerChecked-error"
              [attr.aria-invalid]="errors()['customerChecked'] ? true : null"
            />I checked with the customer whether the vendor has to fill in the questionnaire
            *</label
          >
          <span class="error" id="customerChecked-error">{{ errors()['customerChecked'] }}</span>
          <label class="pick"
            ><input type="checkbox" formControlName="shortForm" />The customer wants no
            questionnaire: onboard directly</label
          >
          <label class="pick"
            ><input type="checkbox" formControlName="needsContract" />The vendor signs the NDA and
            the contract</label
          >
          <label class="pick"
            ><input type="checkbox" formControlName="needsBank" />The vendor gives bank
            details</label
          >
        </div>
      }
      <div>
        <button class="btn primary" type="submit" [attr.aria-disabled]="busy()">
          Send the invitation
        </button>
      </div>
    </form>
    <section class="panel card" aria-labelledby="sent">
      <h2 id="sent">Sent invitations</h2>
      <div class="scroll" tabindex="0" role="region" aria-labelledby="sent">
        <table class="table">
          <thead>
            <tr>
              <th scope="col">Person</th>
              <th scope="col">Service</th>
              <th scope="col">Route</th>
              <th scope="col">Unit</th>
              <th scope="col">Status</th>
              <th scope="col">Sent</th>
              <th scope="col">Actions</th>
            </tr>
          </thead>
          <tbody>
            @for (row of view()?.invitations; track row.id) {
              <tr>
                <th scope="row">
                  {{ row.name ?? 'Hidden' }}<br /><span class="small muted">{{ row.email }}</span>
                </th>
                <td>{{ row.service }}</td>
                <td>
                  {{ row.route === 'direct' ? 'Direct' : 'Invited'
                  }}{{ row.isShortForm ? ', no questionnaire' : '' }}
                </td>
                <td>{{ row.unit }}</td>
                <td>
                  <span
                    class="tag"
                    [class.good]="row.state === 'Accepted' || row.state === 'Used'"
                    [class.warn]="row.state === 'Sent'"
                    >{{ row.state === 'Used' ? 'Registered' : row.state }}</span
                  >
                </td>
                <td>{{ row.sentAt | date: 'dd-MMM-y' }}{{ row.by ? ', ' + row.by : '' }}</td>
                <td>
                  @if (row.state === 'Sent' || row.state === 'Expired') {
                    <div class="row">
                      <button class="btn" type="button" (click)="act(row, 'resend')">
                        Send again<span class="visually-hidden"> to {{ row.name }}</span>
                      </button>
                      <button class="btn" type="button" (click)="act(row, 'cancel')">
                        Cancel<span class="visually-hidden"> for {{ row.name }}</span>
                      </button>
                    </div>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(220px, 100%), 1fr));
      gap: 6px 10px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InvitationList {
  private readonly http = inject(HttpClient);
  protected readonly view = signal<View | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly busy = signal(false);
  protected readonly direct = signal(false);
  protected readonly form = new FormGroup({
    route: new FormControl('', { nonNullable: true }),
    kind: new FormControl('', { nonNullable: true }),
    name: new FormControl('', { nonNullable: true }),
    email: new FormControl('', { nonNullable: true }),
    service: new FormControl('', { nonNullable: true }),
    unitId: new FormControl('', { nonNullable: true }),
    customerChecked: new FormControl(false, { nonNullable: true }),
    shortForm: new FormControl(false, { nonNullable: true }),
    needsContract: new FormControl(true, { nonNullable: true }),
    needsBank: new FormControl(true, { nonNullable: true }),
  });
  protected readonly summary = computed<FieldError[]>(() =>
    Object.keys(this.errors()).map((id) => ({
      id,
      label: `${LABELS[id] ?? id}: ${this.errors()[id]}`,
    })),
  );

  constructor() {
    this.form.controls.route.valueChanges.subscribe((route) => this.direct.set(route === 'direct'));
    void this.load();
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.errors.set({});
    this.problem.set('');
    this.said.set('');
    const value = this.form.getRawValue();
    const direct = value.route === 'direct';
    try {
      await firstValueFrom(
        this.http.post('/api/invitations', {
          ...value,
          unitId: value.unitId || null,
          shortForm: direct && value.shortForm,
          needsContract: direct && value.needsContract,
          needsBank: direct && value.needsBank,
        }),
      );
      this.form.reset();
      await this.load();
      this.said.set('The invitation was sent. It is valid for 7 days.');
      document.getElementById('title')?.focus();
    } catch (error) {
      const errors = fieldErrors(error);
      if (errors) {
        this.errors.set(errors);
      } else {
        this.problem.set(say(codeOf(error)));
      }
    } finally {
      this.busy.set(false);
    }
  }

  protected async act(row: Row, what: 'resend' | 'cancel'): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await firstValueFrom(this.http.post(`/api/invitations/${row.id}/${what}`, {}));
      await this.load();
      this.said.set(
        what === 'resend'
          ? 'A new invitation was sent. The earlier link no longer works.'
          : 'The invitation was cancelled.',
      );
      document.getElementById('title')?.focus();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    try {
      this.view.set(await firstValueFrom(this.http.get<View>('/api/invitations')));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
