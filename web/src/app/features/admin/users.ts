import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Session } from '../../core/session';
import { ErrorSummary } from '../../ui/error-summary';
import { AdminApi, UserPage, stateClass } from './admin-api';

@Component({
  selector: 'vms-users',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, RouterLink],
  template: `
    <div class="row between">
      <h1>Users and roles</h1>
      @if (session.can('users.manage')) {
        <a class="btn primary" routerLink="/admin/users/new">Add a colleague</a>
      }
    </div>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="filter">
      <h2 id="filter" class="visually-hidden">Filter</h2>
      <form class="filters" [formGroup]="form" (submit)="find($event)" role="search">
        <div class="field">
          <label for="text">Name or email</label>
          <input id="text" type="search" autocomplete="off" formControlName="text" />
        </div>
        <div class="field">
          <label for="type">Kind</label>
          <select id="type" formControlName="type">
            <option value="">All</option>
            <option value="Staff">Staff</option>
            <option value="Vendor">Freelancer or vendor</option>
          </select>
        </div>
        <div class="field">
          <label for="state">Status</label>
          <select id="state" formControlName="state">
            <option value="">All</option>
            <option>Active</option>
            <option>Invited</option>
            <option>Suspended</option>
          </select>
        </div>
        <div><button class="btn" type="submit">Show</button></div>
      </form>
    </section>
    <section class="panel card" aria-labelledby="found">
      <h2 id="found" tabindex="-1">
        {{ data()?.total ?? 0 }} {{ data()?.total === 1 ? 'person' : 'people' }}
      </h2>
      <div class="scroll" tabindex="0" role="region" aria-labelledby="found">
        <table class="table">
          <thead>
            <tr>
              <th scope="col">Name</th>
              <th scope="col">Email</th>
              <th scope="col">Roles</th>
              <th scope="col">Status</th>
              <th scope="col">Last sign-in</th>
            </tr>
          </thead>
          <tbody>
            @for (user of data()?.users; track user.id) {
              <tr>
                <th scope="row">
                  <a [routerLink]="['/admin/users', user.id]">{{
                    user.name || (user.userType === 'Vendor' ? 'Freelancer or vendor' : 'Unnamed')
                  }}</a>
                </th>
                <td>{{ user.email ?? 'Hidden' }}</td>
                <td>
                  {{
                    user.userType === 'Vendor'
                      ? 'Freelancer / Vendor'
                      : user.roles.join(', ') || 'None yet'
                  }}
                </td>
                <td>
                  <span class="tag" [class]="stateClass(user.state)">{{ user.state }}</span>
                </td>
                <td>{{ user.lastSignInAt ? (user.lastSignInAt | date: 'd MMM y, HH:mm') : '' }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      @if ((data()?.pages ?? 1) > 1) {
        <nav class="row" aria-label="Pages">
          <button
            class="btn"
            type="button"
            [attr.aria-disabled]="page() === 0"
            (click)="go(page() - 1)"
          >
            Previous
          </button>
          <span>Page {{ page() + 1 }} of {{ data()?.pages }}</span>
          <button
            class="btn"
            type="button"
            [attr.aria-disabled]="page() + 1 >= (data()?.pages ?? 1)"
            (click)="go(page() + 1)"
          >
            Next
          </button>
        </nav>
      }
    </section>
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
      min-width: 24px;
      font-weight: 600;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Users {
  private readonly api = inject(AdminApi);
  protected readonly session = inject(Session);
  protected readonly data = signal<UserPage | null>(null);
  protected readonly page = signal(0);
  protected readonly problem = signal('');
  protected readonly stateClass = stateClass;
  protected readonly form = new FormGroup({
    text: new FormControl('', { nonNullable: true }),
    type: new FormControl('', { nonNullable: true }),
    state: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  protected async find(event: Event): Promise<void> {
    event.preventDefault();
    this.page.set(0);
    await this.load();
    document.getElementById('found')?.focus();
  }

  protected async go(page: number): Promise<void> {
    if (page < 0 || page >= (this.data()?.pages ?? 1)) {
      return;
    }
    this.page.set(page);
    await this.load();
    document.getElementById('found')?.focus();
  }

  private async load(): Promise<void> {
    this.problem.set('');
    const value = this.form.getRawValue();
    try {
      this.data.set(
        await this.api.search({
          text: value.text || null,
          type: value.type || null,
          state: value.state || null,
          page: this.page(),
        }),
      );
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
