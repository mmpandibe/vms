import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { Signature, SignatureForm } from './signature-form';

interface Contract {
  id: string;
  kind: 'msa' | 'sow';
  service: string | null;
  state: 'Sent' | 'Signed';
  sentAt: string;
  signedAt: string | null;
  termId: string | null;
  terms: { label: string; value: string }[];
  text: string | null;
}

/** The vendor's MSA and SOWs. One text is signed at a time, the MSA first. */
@Component({
  selector: 'vms-contracts',
  imports: [DatePipe, ErrorSummary, ReactiveFormsModule, RouterLink, SignatureForm],
  template: `
    <h1 id="title" tabindex="-1">Contracts</h1>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (next(); as c) {
      <section class="panel card" aria-labelledby="text-title">
        <h2 id="text-title" tabindex="-1">To sign: {{ name(c) }}</h2>
        @if (waiting().length > 1) {
          <p>{{ waiting().length }} texts wait for your signature. This is the first.</p>
        }
        <p class="text">{{ c.text }}</p>
      </section>
      <vms-signature-form
        [what]="c.kind === 'msa' ? 'agreement' : 'statement of work'"
        [busy]="busy()"
        (signed)="sign(c, $event)"
      >
        <a class="btn" routerLink="/onboarding">Not now</a>
      </vms-signature-form>
      @if (c.kind === 'sow') {
        <form
          class="panel card"
          aria-labelledby="back-title"
          (submit)="sendBack($event, c)"
          novalidate
        >
          <h2 id="back-title">Not right?</h2>
          <p>Send it back if the rate or the service is not what you agreed. We enter it again.</p>
          <div class="field">
            <label for="reason">Reason *</label>
            <textarea
              id="reason"
              rows="2"
              maxlength="1000"
              aria-required="true"
              aria-describedby="reason-error"
              [attr.aria-invalid]="reasonError() ? true : null"
              [formControl]="reason"
            ></textarea>
            <span class="error" id="reason-error">{{ reasonError() }}</span>
          </div>
          <div><button class="btn" type="submit">Send back</button></div>
        </form>
      }
    } @else if (loaded()) {
      <p>Nothing waits for your signature. <a routerLink="/onboarding">Onboarding status</a></p>
    }
    @if (signed().length) {
      <section class="panel card" aria-labelledby="signed">
        <h2 id="signed">Signed</h2>
        <div class="scroll" tabindex="0" role="region" aria-labelledby="signed">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Contract</th>
                <th scope="col">Rate and payment</th>
                <th scope="col">Signed on</th>
                <th scope="col">File</th>
              </tr>
            </thead>
            <tbody>
              @for (c of signed(); track c.id) {
                <tr>
                  <th scope="row">{{ name(c) }}</th>
                  <td>
                    @for (term of c.terms; track term.label) {
                      {{ term.label }}: {{ term.value }}<br />
                    } @empty {
                      In the statements of work
                    }
                  </td>
                  <td>{{ c.signedAt | date: 'dd-MMM-y' }}</td>
                  <td>
                    <a class="btn" download [href]="'/api/contracts/' + c.id + '/file'"
                      >Download<span class="visually-hidden"> {{ name(c) }}</span></a
                    >
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>
    }
    <p class="small muted">
      MSA means master service agreement. SOW means statement of work, one for each service.
    </p>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .text {
      white-space: pre-line;
    }
    td {
      min-width: 110px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Contracts {
  private readonly http = inject(HttpClient);
  private readonly form = viewChild(SignatureForm);
  private readonly rows = signal<Contract[]>([]);
  protected readonly loaded = signal(false);
  protected readonly waiting = computed(() => this.rows().filter((c) => c.state === 'Sent'));
  protected readonly signed = computed(() => this.rows().filter((c) => c.state === 'Signed'));
  protected readonly next = computed(
    () => this.waiting().find((c) => c.kind === 'msa') ?? this.waiting()[0],
  );
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly reasonError = signal('');
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load();
  }

  protected name(c: Contract): string {
    return c.kind === 'msa' ? 'MSA' : `SOW for ${c.service}`;
  }

  protected sign(c: Contract, signature: Signature): Promise<void> {
    return this.run(`${this.name(c)}: signed.`, () =>
      firstValueFrom(
        this.http.post(`/api/contracts/${c.id}/sign`, { ...signature, termId: c.termId }),
      ),
    );
  }

  protected async sendBack(event: Event, c: Contract): Promise<void> {
    event.preventDefault();
    this.reasonError.set('');
    if (this.reason.value.trim().length < 3) {
      this.reasonError.set(say('reason'));
      document.getElementById('reason')?.focus();
      return;
    }
    await this.run(`${this.name(c)}: sent back.`, async () => {
      await firstValueFrom(
        this.http.post(`/api/contracts/${c.id}/return`, {
          reason: this.reason.value,
          termId: c.termId,
        }),
      );
      this.reason.setValue('');
    });
  }

  private async run(done: string, work: () => Promise<unknown>): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.problem.set('');
    this.said.set('');
    try {
      await work();
      this.form()?.reset();
      await this.load();
      this.said.set(done);
      document.getElementById('title')?.focus();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
      if (codeOf(error) !== 'agree' && codeOf(error) !== 'signature') {
        await this.load();
      }
    } finally {
      this.busy.set(false);
    }
  }

  private async load(): Promise<void> {
    try {
      this.rows.set(await firstValueFrom(this.http.get<Contract[]>('/api/contracts')));
      this.loaded.set(true);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
