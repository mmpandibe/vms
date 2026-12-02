import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { CustomerView, SetupApi } from './setup-api';
import { TitleForm } from './title-form';
import { UploadRuleList } from './upload-rule-list';

@Component({
  selector: 'vms-customer',
  imports: [ErrorSummary, ReactiveFormsModule, RouterLink, TitleForm, UploadRuleList],
  template: `
    <p><a routerLink="/customers">Customers</a></p>
    @if (missing()) {
      <h1>Customer not found</h1>
      <p>It does not exist, or it is not in your business unit.</p>
    }
    @if (view(); as v) {
      <div class="row">
        <h1 id="title" tabindex="-1">{{ v.name }}</h1>
        <span class="tag" [class.good]="v.isActive">{{ v.isActive ? 'Active' : 'Closed' }}</span>
        <span class="small muted">{{ v.code }}, {{ v.unit }}</span>
      </div>
      <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
      <vms-error-summary [message]="problem()" />
      <section class="panel card" aria-labelledby="titles">
        <h2 id="titles">Titles</h2>
        @if (v.titles.length) {
          <div class="scroll" tabindex="0" role="region" aria-labelledby="titles">
            <table class="table">
              <thead>
                <tr>
                  <th scope="col">Title</th>
                  <th scope="col">Code</th>
                  <th scope="col">Activity</th>
                  <th scope="col">Complexity</th>
                  <th scope="col">Project Manager</th>
                  <th scope="col">Status</th>
                </tr>
              </thead>
              <tbody>
                @for (t of v.titles; track t.id) {
                  <tr>
                    <th scope="row">
                      <a [routerLink]="['/titles', t.id]">{{ t.name }}</a>
                    </th>
                    <td>{{ t.code }}</td>
                    <td>{{ t.activity }}</td>
                    <td>{{ t.complexityLevel }}</td>
                    <td>{{ t.pm ?? 'Unnamed' }}</td>
                    <td>{{ t.isActive ? 'Active' : 'Closed' }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else {
          <p>No titles yet.</p>
        }
      </section>
      <section class="panel card" aria-labelledby="vendors">
        <h2 id="vendors">Vendors for this customer</h2>
        <p>Only these vendors get files of this customer, also in an open pool.</p>
        @if (v.vendors.length) {
          <div class="scroll" tabindex="0" role="region" aria-labelledby="vendors">
            <table class="table">
              <thead>
                <tr>
                  <th scope="col">Vendor</th>
                  <th scope="col">Service</th>
                  @if (v.mayManage) {
                    <th scope="col">Actions</th>
                  }
                </tr>
              </thead>
              <tbody>
                @for (s of v.vendors; track s.id) {
                  <tr>
                    <th scope="row">{{ s.name ?? 'Vendor' }}</th>
                    <td>{{ s.service }}</td>
                    @if (v.mayManage) {
                      <td>
                        <button class="btn" type="button" (click)="remove(s.id)">
                          Remove<span class="visually-hidden">
                            {{ s.name }} for {{ s.service }}</span
                          >
                        </button>
                      </td>
                    }
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else {
          <p>No vendors yet.</p>
        }
        @if (v.mayManage) {
          @if (v.candidates.length) {
            <form class="row ask" (submit)="addVendor($event)" novalidate>
              <div class="field">
                <label for="service">Service</label>
                <select id="service" [formControl]="service" (change)="vendor.setValue('')">
                  <option value="">Choose</option>
                  @for (s of services(); track s.code) {
                    <option [value]="s.code">{{ s.name }}</option>
                  }
                </select>
              </div>
              <div class="field">
                <label for="vendor">Vendor from the active roster</label>
                <select
                  id="vendor"
                  [formControl]="vendor"
                  aria-describedby="vendor-error"
                  [attr.aria-invalid]="vendorError() ? true : null"
                >
                  <option value="">Choose</option>
                  @for (c of v.candidates; track c.key) {
                    @if (c.service === service.value) {
                      <option [value]="c.vendorId">{{ c.name ?? 'Vendor' }} ({{ c.key }})</option>
                    }
                  }
                </select>
              </div>
              <button class="btn" type="submit">Add the vendor</button>
            </form>
            <span class="error" id="vendor-error">{{ vendorError() }}</span>
          } @else {
            <p class="small muted">
              Every vendor of the active roster of this unit is already here, or there is none.
            </p>
          }
        }
      </section>
      @if (v.options; as options) {
        <vms-title-form [options]="options" [customerId]="v.id" (saved)="open($event)" />
      }
      <vms-upload-rule-list
        [rules]="v.uploadRules"
        [fileTypes]="v.fileTypes"
        [mayEdit]="v.mayManage"
        [url]="'customers/' + v.id + '/upload-rules'"
        (changed)="done($event)"
      />
      @if (v.mayManage) {
        <form class="panel card" aria-labelledby="customer-form" (submit)="save($event)" novalidate>
          <h2 id="customer-form">Customer</h2>
          <div class="field narrow">
            <label for="customer-name">Name *</label>
            <input
              id="customer-name"
              autocomplete="off"
              aria-required="true"
              aria-describedby="customer-name-error"
              [attr.aria-invalid]="nameError() ? true : null"
              [formControl]="name"
            />
            <span class="error" id="customer-name-error">{{ nameError() }}</span>
          </div>
          <label class="pick" for="customer-active"
            ><input id="customer-active" type="checkbox" [formControl]="active" />New files can come
            in</label
          >
          <div><button class="btn" type="submit">Save the customer</button></div>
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
export class Customer {
  private readonly api = inject(SetupApi);
  private readonly router = inject(Router);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;
  protected readonly view = signal<CustomerView | null>(null);
  protected readonly missing = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly vendorError = signal('');
  protected readonly nameError = signal('');
  protected readonly service = new FormControl('', { nonNullable: true });
  protected readonly vendor = new FormControl('', { nonNullable: true });
  protected readonly name = new FormControl('', { nonNullable: true });
  protected readonly active = new FormControl(true, { nonNullable: true });
  protected readonly services = computed(() => [
    ...new Map(
      (this.view()?.candidates ?? []).map((c) => [
        c.service,
        { code: c.service, name: c.serviceName },
      ]),
    ).values(),
  ]);

  constructor() {
    void this.load();
  }

  protected open(title: string): Promise<boolean> {
    return this.router.navigate(['/titles', title]);
  }

  protected async addVendor(event: Event): Promise<void> {
    event.preventDefault();
    this.vendorError.set('');
    if (!this.service.value || !this.vendor.value) {
      this.vendorError.set(say('service-vendor'));
      document.getElementById(this.service.value ? 'vendor' : 'service')?.focus();
      return;
    }
    await this.run('The vendor was added.', () =>
      this.api.post(`customers/${this.id}/vendors`, {
        vendorId: this.vendor.value,
        service: this.service.value,
      }),
    );
  }

  protected remove(scope: string): Promise<void> {
    return this.run('The vendor was removed.', () =>
      this.api.delete(`customers/${this.id}/vendors/${scope}`),
    );
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    this.nameError.set('');
    if (this.name.value.trim().length < 2) {
      this.nameError.set(say('setup-name'));
      document.getElementById('customer-name')?.focus();
      return;
    }
    await this.run('The customer was saved.', () =>
      this.api.put('customers/' + this.id, {
        name: this.name.value,
        isActive: this.active.value,
        version: this.view()!.version,
      }),
    );
  }

  protected async done(text: string): Promise<void> {
    await this.load();
    this.said.set(text);
    document.getElementById('title')?.focus();
  }

  private async run(text: string, work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work();
      this.vendor.setValue('');
      await this.done(text);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    try {
      const view = await this.api.get<CustomerView>('customers/' + this.id);
      this.view.set(view);
      this.name.setValue(view.name);
      this.active.setValue(view.isActive);
    } catch {
      this.missing.set(true);
    }
  }
}
