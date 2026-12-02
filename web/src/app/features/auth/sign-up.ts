import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { COUNTRIES } from '../../core/countries';
import { say } from '../../core/messages';
import { AuthFrame } from '../../shell/auth-frame';
import { ErrorSummary, FieldError } from '../../ui/error-summary';
import { TextField } from '../../ui/text-field';

const LABELS: Readonly<Record<string, string>> = {
  kind: 'Company or individual',
  companyName: 'Company name',
  email: 'Email',
  password: 'Password',
  country: 'Country',
  accepted: 'Security policy and privacy notice',
};

@Component({
  selector: 'vms-sign-up',
  imports: [AuthFrame, ErrorSummary, ReactiveFormsModule, RouterLink, TextField],
  templateUrl: './sign-up.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignUp {
  private readonly http = inject(HttpClient);
  protected readonly countries = COUNTRIES;
  protected readonly step = signal<'form' | 'code' | 'done'>('form');
  protected readonly kind = signal<'individual' | 'company'>('individual');
  protected readonly companyName = new FormControl('', { nonNullable: true });
  protected readonly email = new FormControl('', { nonNullable: true });
  protected readonly password = new FormControl('', { nonNullable: true });
  protected readonly country = new FormControl('', { nonNullable: true });
  protected readonly accepted = new FormControl(false, { nonNullable: true });
  protected readonly code = new FormControl('', { nonNullable: true });
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly busy = signal(false);
  protected readonly summary = computed<FieldError[]>(() =>
    Object.keys(this.errors()).map((id) => ({ id, label: LABELS[id] ?? id })),
  );
  private id = '';

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.problem.set('');
    this.errors.set({});
    try {
      const answer = await firstValueFrom(
        this.http.post<{ id: string }>('/api/identity/sign-up', {
          kind: this.kind(),
          companyName: this.companyName.value || null,
          email: this.email.value,
          password: this.password.value,
          country: this.country.value,
          accepted: this.accepted.value,
        }),
      );
      this.id = answer.id;
      this.password.setValue('');
      this.step.set('code');
      setTimeout(() => document.getElementById('code-title')?.focus());
    } catch (error) {
      const fields =
        error instanceof HttpErrorResponse
          ? (error.error as { errors?: Record<string, string[]> } | null)?.errors
          : undefined;
      if (fields) {
        this.errors.set(Object.fromEntries(Object.entries(fields).map(([k, v]) => [k, say(v[0])])));
      } else {
        this.problem.set(say(codeOf(error)));
      }
    } finally {
      this.busy.set(false);
    }
  }

  protected async verify(event: Event): Promise<void> {
    event.preventDefault();
    this.problem.set('');
    try {
      await firstValueFrom(
        this.http.post('/api/identity/sign-up/verify', { id: this.id, code: this.code.value }),
      );
      this.step.set('done');
      setTimeout(() => document.getElementById('done-title')?.focus());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  protected back(): void {
    this.problem.set('');
    this.code.setValue('');
    this.step.set('form');
  }
}
