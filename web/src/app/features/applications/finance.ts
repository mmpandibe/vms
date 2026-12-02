import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Session } from '../../core/session';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';

interface Account {
  id: string;
  name: string | null;
  country: string | null;
  state: 'Waiting' | 'Active';
  currencyCode: string;
  requestedAt: string;
  holder: string;
  sameName: boolean;
  bankName: string | null;
  number: string;
  before: string | null;
}

interface Signed {
  id: string;
  name: string | null;
  kind: string;
  key: string | null;
  service: string | null;
  signedAt: string;
}

/** For Finance: bank details to check and signed contracts. HR sees the contracts only. */
@Component({
  selector: 'vms-finance',
  imports: [DatePipe, Dialog, ErrorSummary, ReactiveFormsModule],
  template: `
    <h1 id="title" tabindex="-1">Contracts and bank details</h1>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (session.can('finance.bank')) {
      <section class="panel card" aria-labelledby="bank">
        <h2 id="bank">Bank details ({{ waiting() }} to check)</h2>
        <p>
          The whole numbers are only in the payee file. Each file is logged, and you may be asked to
          confirm that it is you. Check them with the vendor before you confirm.
        </p>
        @if (accounts().length) {
          <div class="scroll" tabindex="0" role="region" aria-labelledby="bank">
            <table class="table">
              <thead>
                <tr>
                  <th scope="col">Vendor</th>
                  <th scope="col">Account holder</th>
                  <th scope="col">Bank</th>
                  <th scope="col">Account</th>
                  <th scope="col">Status</th>
                  <th scope="col">Actions</th>
                </tr>
              </thead>
              <tbody>
                @for (a of accounts(); track a.id) {
                  <tr>
                    <th scope="row">{{ a.name ?? 'Vendor' }}, {{ a.country }}</th>
                    <td>
                      {{ a.holder }}
                      @if (!a.sameName) {
                        <span class="tag warn">Not the registered name</span>
                      }
                    </td>
                    <td>{{ a.bankName }}</td>
                    <td>
                      {{ a.number }}, {{ a.currencyCode }}
                      @if (a.before) {
                        <br /><span class="small">In use now: {{ a.before }}</span>
                      }
                    </td>
                    <td>
                      <span
                        class="tag"
                        [class.good]="a.state === 'Active'"
                        [class.warn]="a.state === 'Waiting'"
                        >{{
                          a.state === 'Active'
                            ? 'In use'
                            : a.before
                              ? 'Change to check'
                              : 'To check'
                        }}</span
                      >
                      <br /><span class="small">{{ a.requestedAt | date: 'dd-MMM-y' }}</span>
                    </td>
                    <td>
                      <div class="row">
                        <button class="btn" type="button" (click)="file(a)">
                          Payee file<span class="visually-hidden"> of {{ a.name }}</span>
                        </button>
                        @if (a.state === 'Waiting') {
                          <button class="btn primary" type="button" (click)="decide(a, true)">
                            Confirm<span class="visually-hidden"> the details of {{ a.name }}</span>
                          </button>
                          <button class="btn" type="button" (click)="ask(a)">
                            Send back<span class="visually-hidden">
                              the details of {{ a.name }}</span
                            >
                          </button>
                        }
                      </div>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else {
          <p>No bank details yet.</p>
        }
      </section>
    }
    <section class="panel card" aria-labelledby="contracts">
      <h2 id="contracts">Signed contracts</h2>
      @if (contracts().length) {
        <div class="scroll" tabindex="0" role="region" aria-labelledby="contracts">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Vendor</th>
                <th scope="col">Contract</th>
                <th scope="col">Signed on</th>
                <th scope="col">File (opening is logged)</th>
              </tr>
            </thead>
            <tbody>
              @for (c of contracts(); track c.id) {
                <tr>
                  <th scope="row">{{ c.name ?? 'Vendor' }}</th>
                  <td>{{ what(c) }}</td>
                  <td>{{ c.signedAt | date: 'dd-MMM-y' }}</td>
                  <td>
                    <a class="btn" download [href]="'/api/finance/contracts/' + c.id + '/file'"
                      >Download<span class="visually-hidden">
                        {{ what(c) }} of {{ c.name }}</span
                      ></a
                    >
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <p>No signed contracts yet.</p>
      }
      <p class="small muted">
        MSA means master service agreement, SOW means statement of work for one service.
      </p>
    </section>
    <vms-dialog
      dialogId="send-back"
      [heading]="'Send back: ' + (asking()?.name ?? '')"
      [open]="asking() !== null"
      (closed)="asking.set(null)"
    >
      <form class="stack" (submit)="sendBack($event)" novalidate>
        <div class="field">
          <label for="reason">Reason, which the vendor sees *</label>
          <textarea
            id="reason"
            rows="3"
            maxlength="1000"
            aria-required="true"
            aria-describedby="reason-error"
            [attr.aria-invalid]="error() ? true : null"
            [formControl]="reason"
          ></textarea>
          <span class="error" id="reason-error">{{ error() }}</span>
        </div>
        <div class="row">
          <button class="btn primary" type="submit">Send back</button>
          <button class="btn" type="button" (click)="asking.set(null)">Cancel</button>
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
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Finance {
  private readonly http = inject(HttpClient);
  protected readonly session = inject(Session);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly contracts = signal<Signed[]>([]);
  protected readonly asking = signal<Account | null>(null);
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly error = signal('');
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load();
  }

  protected waiting(): number {
    return this.accounts().filter((a) => a.state === 'Waiting').length;
  }

  protected what(c: Signed): string {
    return c.kind === 'msa' ? 'MSA' : `SOW for ${c.service} (${c.key})`;
  }

  protected ask(account: Account): void {
    this.error.set('');
    this.reason.setValue('');
    this.asking.set(account);
  }

  protected async sendBack(event: Event): Promise<void> {
    event.preventDefault();
    if (this.reason.value.trim().length < 3) {
      this.error.set(say('reason'));
      document.getElementById('reason')?.focus();
      return;
    }
    const account = this.asking()!;
    this.asking.set(null);
    await this.decide(account, false);
  }

  protected async decide(account: Account, approve: boolean): Promise<void> {
    this.problem.set('');
    this.said.set('');
    try {
      await firstValueFrom(
        this.http.post(`/api/finance/bank/${account.id}/decision`, {
          approve,
          reason: approve ? null : this.reason.value,
        }),
      );
      await this.load();
      this.said.set(
        approve
          ? `The bank details of ${account.name} are now in use.`
          : `The bank details of ${account.name} were sent back.`,
      );
      document.getElementById('title')?.focus();
    } catch (error) {
      if (codeOf(error) !== 'prove-again') {
        this.problem.set(say(codeOf(error)));
      }
    }
  }

  protected async file(account: Account): Promise<void> {
    this.problem.set('');
    try {
      const url = URL.createObjectURL(
        await firstValueFrom(
          this.http.post(`/api/finance/bank/${account.id}/file`, {}, { responseType: 'blob' }),
        ),
      );
      const link = document.createElement('a');
      link.href = url;
      link.download = 'payee.csv';
      link.click();
      setTimeout(() => URL.revokeObjectURL(url), 10_000);
    } catch (error) {
      if (codeOf(error) !== 'prove-again') {
        this.problem.set(say(codeOf(error)));
      }
    }
  }

  private async load(): Promise<void> {
    try {
      this.contracts.set(await firstValueFrom(this.http.get<Signed[]>('/api/finance/contracts')));
      if (this.session.can('finance.bank')) {
        this.accounts.set(await firstValueFrom(this.http.get<Account[]>('/api/finance/bank')));
      }
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
