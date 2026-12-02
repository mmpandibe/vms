import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { CustomersView, SetupApi, fieldsOf } from './setup-api';

@Component({
  selector: 'vms-customers',
  imports: [ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <div class="row between">
      <h1>Customers</h1>
      <a class="btn" routerLink="/upload-rules">Upload rules</a>
    </div>
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      <section class="panel card" aria-labelledby="list">
        <h2 id="list">
          {{ v.customers.length }} {{ v.customers.length === 1 ? 'customer' : 'customers' }}
        </h2>
        @if (v.customers.length) {
          <div class="scroll" tabindex="0" role="region" aria-labelledby="list">
            <table class="table">
              <thead>
                <tr>
                  <th scope="col">Customer</th>
                  <th scope="col">Code</th>
                  <th scope="col">Business unit</th>
                  <th scope="col">Titles</th>
                  <th scope="col">Status</th>
                </tr>
              </thead>
              <tbody>
                @for (c of v.customers; track c.id) {
                  <tr>
                    <th scope="row">
                      <a [routerLink]="['/customers', c.id]">{{ c.name }}</a>
                    </th>
                    <td>{{ c.code }}</td>
                    <td>{{ c.unit }}</td>
                    <td>{{ c.titles }}</td>
                    <td>
                      <span class="tag" [class.good]="c.isActive">{{
                        c.isActive ? 'Active' : 'Closed'
                      }}</span>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else {
          <p>No customers yet.</p>
        }
      </section>
      @if (v.units) {
        <form
          class="panel card"
          aria-labelledby="new"
          [formGroup]="form"
          (submit)="add($event)"
          novalidate
        >
          <h2 id="new">Add a customer</h2>
          <div class="grid">
            <div class="field">
              <label for="code">Code *</label>
              <input
                id="code"
                type="text"
                autocomplete="off"
                aria-required="true"
                aria-describedby="code-error"
                [attr.aria-invalid]="errors()['code'] ? true : null"
                formControlName="code"
              />
              <span class="error" id="code-error">{{ errors()['code'] }}</span>
            </div>
            <div class="field">
              <label for="name">Name *</label>
              <input
                id="name"
                type="text"
                autocomplete="off"
                aria-required="true"
                aria-describedby="name-error"
                [attr.aria-invalid]="errors()['name'] ? true : null"
                formControlName="name"
              />
              <span class="error" id="name-error">{{ errors()['name'] }}</span>
            </div>
            <div class="field">
              <label for="unit">Business unit *</label>
              <select
                id="unit"
                aria-required="true"
                aria-describedby="unit-error"
                [attr.aria-invalid]="errors()['unit'] ? true : null"
                formControlName="unitId"
              >
                <option value="">Choose</option>
                @for (item of v.units; track item.id) {
                  <option [value]="item.id">{{ item.name }}</option>
                }
              </select>
              <span class="error" id="unit-error">{{ errors()['unit'] }}</span>
            </div>
          </div>
          <div><button class="btn primary" type="submit">Add the customer</button></div>
        </form>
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
      grid-template-columns: repeat(auto-fit, minmax(min(200px, 100%), 1fr));
      gap: 8px 12px;
    }
    .ask {
      align-items: flex-end;
    }
    th a {
      display: inline-block;
      min-height: 24px;
      font-weight: 600;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Customers {
  private readonly api = inject(SetupApi);
  private readonly router = inject(Router);
  protected readonly view = signal<CustomersView | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly form = new FormGroup({
    code: new FormControl('', { nonNullable: true }),
    name: new FormControl('', { nonNullable: true }),
    unitId: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    this.api.get<CustomersView>('customers').then(
      (v) => {
        this.view.set(v);
        this.form.controls.unitId.setValue(v.units?.length === 1 ? v.units[0].id : '');
      },
      (error: unknown) => this.problem.set(say(codeOf(error))),
    );
  }

  protected async add(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    this.problem.set('');
    try {
      const value = this.form.getRawValue();
      const { id } = await this.api.post<{ id: string }>('customers', {
        ...value,
        unitId: value.unitId || null,
      });
      await this.router.navigate(['/customers', id]);
    } catch (error) {
      const fields = fieldsOf(error);
      if (fields) {
        this.errors.set(fields);
        const first = ['code', 'name', 'unit'].find((f) => fields[f]);
        setTimeout(() => document.getElementById(first ?? '')?.focus());
      } else {
        this.problem.set(say(codeOf(error)));
      }
    }
  }
}
