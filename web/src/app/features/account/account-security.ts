import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { TextField } from '../../ui/text-field';
import { AddMethod } from './add-method';

interface Overview {
  methods: { id: string; kind: 'app' | 'passkey'; createdAt: string; lastUsedAt: string | null }[];
  recoveryCodesLeft: number;
  required: boolean;
}

interface SessionRow {
  id: string;
  createdAt: string;
  lastSeenAt: string;
  ip: string | null;
  isCurrent: boolean;
}

@Component({
  selector: 'vms-account-security',
  imports: [AddMethod, DatePipe, ErrorSummary, TextField],
  templateUrl: './account-security.html',
  styles: `
    table {
      width: 100%;
      border-collapse: collapse;
      text-align: left;
    }
    th,
    td {
      padding: 4px 10px;
      border-top: 1px solid var(--line);
      font-weight: 400;
    }
    thead th {
      border-top: 0;
      color: var(--muted);
      font-size: var(--text-small);
    }
    .table {
      overflow-x: auto;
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
    form {
      display: flex;
      flex-direction: column;
      gap: 8px;
      max-width: 360px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountSecurity {
  private readonly http = inject(HttpClient);
  protected readonly overview = signal<Overview | null>(null);
  protected readonly sessions = signal<SessionRow[]>([]);
  protected readonly adding = signal(0);
  protected readonly newCodes = signal<string[]>([]);
  protected readonly old = new FormControl('', { nonNullable: true });
  protected readonly fresh = new FormControl('', { nonNullable: true });
  protected readonly oldError = signal('');
  protected readonly freshError = signal('');
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly kinds = { app: 'Authenticator app', passkey: 'Passkey' } as const;

  constructor() {
    void this.load();
  }

  protected async added(): Promise<void> {
    this.adding.update((n) => n + 1);
    this.said.set('Your second step is ready.');
    await this.load();
  }

  protected remove(id: string): Promise<void> {
    return this.run('The second step was removed.', () =>
      firstValueFrom(this.http.delete('/api/identity/mfa/' + id)),
    );
  }

  protected renew(): Promise<void> {
    return this.run('New codes are shown. The old ones no longer work.', async () => {
      const answer = await firstValueFrom(
        this.http.post<{ codes: string[] }>('/api/identity/mfa/recovery-codes', {}),
      );
      this.newCodes.set(answer.codes);
    });
  }

  protected end(id: string): Promise<void> {
    return this.run('The session was ended.', () =>
      firstValueFrom(this.http.delete('/api/identity/sessions/' + id)),
    );
  }

  protected endOthers(): Promise<void> {
    return this.run('Your other sessions were ended.', () =>
      firstValueFrom(this.http.post('/api/identity/sessions/end-others', {})),
    );
  }

  protected async changePassword(event: Event): Promise<void> {
    event.preventDefault();
    this.oldError.set('');
    this.freshError.set('');
    this.problem.set('');
    this.said.set('');
    try {
      await firstValueFrom(
        this.http.post('/api/identity/password', { old: this.old.value, new: this.fresh.value }),
      );
      this.old.setValue('');
      this.fresh.setValue('');
      this.said.set('Your password was changed and other sessions were ended.');
      await this.load();
    } catch (error) {
      const code = codeOf(error);
      if (code === 'wrong-password') {
        this.oldError.set(say(code));
        document.getElementById('old-password')?.focus();
      } else if (['too-short', 'too-long', 'too-common', 'contains-email'].includes(code)) {
        this.freshError.set(say(code));
        document.getElementById('new-password')?.focus();
      } else if (code !== 'prove-again') {
        this.problem.set(say(code));
      }
    }
  }

  private async run(done: string, work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await work();
      await this.load();
      this.said.set(done);
    } catch (error) {
      if (codeOf(error) !== 'prove-again') {
        this.problem.set(say(codeOf(error)));
      }
    }
  }

  private async load(): Promise<void> {
    this.overview.set(await firstValueFrom(this.http.get<Overview>('/api/identity/mfa')));
    this.sessions.set(await firstValueFrom(this.http.get<SessionRow[]>('/api/identity/sessions')));
  }
}
