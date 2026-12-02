import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary, FieldError } from '../../ui/error-summary';
import { TextField } from '../../ui/text-field';
import { AdminApi, Lists } from './admin-api';

@Component({
  selector: 'vms-new-user',
  imports: [ErrorSummary, ReactiveFormsModule, RouterLink, TextField],
  template: `
    <p><a routerLink="/admin/users">Users and roles</a></p>
    <h1>Add a colleague</h1>
    @if (done()) {
      <div class="panel card">
        <h2 id="done-title" tabindex="-1">Waiting for approval</h2>
        <p>
          The HR Team now sees this request. When one of them approves the role, the colleague gets
          an email with a link to choose a password.
        </p>
        <div class="row">
          <button class="btn" type="button" (click)="again()">Add another</button>
          <a class="btn" routerLink="/admin/users">Back to the list</a>
        </div>
      </div>
    } @else {
      <form class="panel card narrow" (submit)="save($event)" novalidate>
        <vms-error-summary [message]="problem()" [errors]="errors()" />
        <vms-text-field
          fieldId="name"
          label="Full name"
          [control]="name"
          [error]="errorOf('name')"
        />
        <vms-text-field
          fieldId="email"
          label="Work email"
          type="email"
          [control]="email"
          [error]="errorOf('email')"
        />
        <div class="field">
          <label for="role">Role</label>
          <select
            id="role"
            [formControl]="role"
            aria-required="true"
            aria-describedby="role-hint role-error"
            [attr.aria-invalid]="errorOf('role') ? true : null"
          >
            <option value="">Choose</option>
            @for (item of lists()?.roles; track item.roleCode) {
              <option [value]="item.roleCode">{{ item.name }}</option>
            }
          </select>
          <span class="small muted" id="role-hint"
            >A person from the HR Team must approve it. Some roles need a second sign-in step.</span
          >
          <span class="error" id="role-error">{{ errorOf('role') }}</span>
        </div>
        @if (lists()?.units?.length) {
          <div class="field">
            <label for="unit">Business unit (needed to see applications)</label>
            <select id="unit" [formControl]="unit">
              <option value="">None</option>
              @for (item of lists()?.units; track item.id) {
                <option [value]="item.id">{{ item.name }}</option>
              }
            </select>
          </div>
        }
        <div class="row">
          <button class="btn primary" type="submit">Ask for approval</button>
          <a class="btn" routerLink="/admin/users">Cancel</a>
        </div>
      </form>
      <form class="panel card narrow" (submit)="addUnit($event)" novalidate>
        <h2>New business unit</h2>
        <vms-text-field
          fieldId="unit-name"
          label="Name of the business unit"
          [control]="unitName"
          [error]="unitError()"
        />
        <div class="row">
          <button class="btn" type="submit">Add business unit</button>
          <span role="status">{{ unitSaid() }}</span>
        </div>
      </form>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NewUser {
  private readonly api = inject(AdminApi);
  protected readonly lists = signal<Lists | null>(null);
  protected readonly name = new FormControl('', { nonNullable: true });
  protected readonly email = new FormControl('', { nonNullable: true });
  protected readonly role = new FormControl('', { nonNullable: true });
  protected readonly unit = new FormControl('', { nonNullable: true });
  protected readonly unitName = new FormControl('', { nonNullable: true });
  protected readonly errors = signal<FieldError[]>([]);
  protected readonly problem = signal('');
  protected readonly unitError = signal('');
  protected readonly unitSaid = signal('');
  protected readonly done = signal(false);
  private readonly texts = signal<Record<string, string>>({});

  constructor() {
    void this.load();
  }

  protected errorOf(field: string): string {
    return this.texts()[field] ?? '';
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    this.problem.set('');
    const found: Record<string, string> = {};
    if (!this.name.value.trim()) {
      found['name'] = 'Enter the full name.';
    }
    if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(this.email.value.trim())) {
      found['email'] = say('format');
    }
    if (!this.role.value) {
      found['role'] = 'Choose a role.';
    }
    this.show(found);
    if (Object.keys(found).length) {
      return;
    }
    try {
      await this.api.post('/api/admin/users', {
        name: this.name.value,
        email: this.email.value,
        role: this.role.value,
        businessUnitId: this.unit.value || null,
      });
      this.done.set(true);
      setTimeout(() => document.getElementById('done-title')?.focus());
    } catch (error) {
      const code = codeOf(error);
      if (code === 'email-used' || code === 'email') {
        this.show({ email: say(code === 'email' ? 'format' : code) });
      } else if (code === 'name') {
        this.show({ name: 'Use 1 to 100 characters.' });
      } else if (code !== 'prove-again') {
        this.problem.set(say(code));
      }
    }
  }

  protected async addUnit(event: Event): Promise<void> {
    event.preventDefault();
    this.unitError.set('');
    this.unitSaid.set('');
    try {
      await this.api.post('/api/admin/units', { name: this.unitName.value });
      this.unitSaid.set('Added: ' + this.unitName.value.trim());
      this.unitName.setValue('');
      await this.load();
    } catch (error) {
      if (codeOf(error) !== 'prove-again') {
        this.unitError.set(say(codeOf(error)));
        document.getElementById('unit-name')?.focus();
      }
    }
  }

  protected again(): void {
    for (const control of [this.name, this.email, this.role, this.unit]) {
      control.setValue('');
    }
    this.done.set(false);
    setTimeout(() => document.getElementById('name')?.focus());
  }

  private show(found: Record<string, string>): void {
    const labels: Record<string, string> = { name: 'Full name', email: 'Work email', role: 'Role' };
    this.texts.set(found);
    this.errors.set(Object.keys(found).map((id) => ({ id, label: labels[id] })));
  }

  private async load(): Promise<void> {
    try {
      this.lists.set(await this.api.lists());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
