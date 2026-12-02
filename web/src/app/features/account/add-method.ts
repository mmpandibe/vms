import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, output, signal } from '@angular/core';
import { FormControl } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { createPasskey, passkeysWork } from '../../core/passkeys';
import { ErrorSummary } from '../../ui/error-summary';
import { TextField } from '../../ui/text-field';

/** Adds an authenticator app or a passkey, and shows new recovery codes once. */
@Component({
  selector: 'vms-add-method',
  imports: [ErrorSummary, TextField],
  template: `
    <vms-error-summary [message]="problem()" />
    @if (codes().length) {
      <h2 id="codes-title" tabindex="-1">Save your recovery codes</h2>
      <p>
        Each code works once if you cannot use your second step. They are shown only now. Keep them
        in a safe place.
      </p>
      <ul class="codes" aria-label="Recovery codes">
        @for (code of codes(); track code) {
          <li>
            <code>{{ code }}</code>
          </li>
        }
      </ul>
      <div class="row">
        <button class="btn" type="button" (click)="copy()">Copy all codes</button>
        <button class="btn primary" type="button" (click)="finished.emit()">
          I have saved the codes
        </button>
        <span role="status">{{ copied() }}</span>
      </div>
    } @else if (app()) {
      <h2 id="app-title" tabindex="-1">Set up the authenticator app</h2>
      <ol>
        <li>Open your authenticator app and add an account.</li>
        <li>Scan this picture, or type the key.</li>
        <li>Enter the 6-digit code the app shows.</li>
      </ol>
      <img
        [src]="app()!.image"
        alt="QR code for your authenticator app. The key below does the same."
        width="185"
      />
      <p>
        Key: <code class="key">{{ app()!.key }}</code>
      </p>
      <form class="row" (submit)="confirm($event)" novalidate>
        <vms-text-field
          fieldId="app-code"
          label="Code from the app"
          inputmode="numeric"
          autocomplete="one-time-code"
          [control]="code"
        />
        <button class="btn primary" type="submit">Confirm</button>
        <button class="btn" type="button" (click)="app.set(null)">Cancel</button>
      </form>
    } @else {
      <div class="row">
        @if (passkeys) {
          <button class="btn primary" type="button" (click)="addPasskey()">Add a passkey</button>
        }
        <button class="btn" type="button" (click)="startApp()">Add an authenticator app</button>
      </div>
      <p class="small muted">
        A passkey uses your fingerprint, face or device PIN. An authenticator app shows a new code
        every 30 seconds.
      </p>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 8px;
    }
    .codes {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(130px, 1fr));
      gap: 4px 12px;
      margin: 0;
      padding: 8px 10px;
      list-style: none;
      border-radius: 6px;
      background: var(--info-bg);
    }
    code {
      font-size: 0.875rem;
      overflow-wrap: anywhere;
    }
    img {
      align-self: flex-start;
      max-width: 100%;
      background: #fff;
    }
    ol {
      margin: 0;
      padding-left: 20px;
    }
    form {
      align-items: flex-end;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AddMethod {
  private readonly http = inject(HttpClient);
  /** The method is added and, if there were codes, the person has saved them. */
  readonly finished = output();
  protected readonly passkeys = passkeysWork();
  protected readonly app = signal<{ key: string; image: string } | null>(null);
  protected readonly codes = signal<readonly string[]>([]);
  protected readonly code = new FormControl('', { nonNullable: true });
  protected readonly problem = signal('');
  protected readonly copied = signal('');

  protected startApp(): Promise<void> {
    return this.run(async () => {
      this.app.set(await this.post<{ key: string; image: string }>('app/start', {}));
      this.focus('app-title');
    });
  }

  protected confirm(event: Event): Promise<void> {
    event.preventDefault();
    return this.run(async () => {
      const answer = await this.post<{ codes: string[] }>('app/confirm', { code: this.code.value });
      this.app.set(null);
      this.code.setValue('');
      this.show(answer.codes);
    });
  }

  protected addPasskey(): Promise<void> {
    return this.run(async () => {
      const options = await this.post<unknown>('passkey/options', {});
      const credential = await createPasskey(options);
      this.show((await this.post<{ codes: string[] }>('passkey', { credential })).codes);
    });
  }

  protected async copy(): Promise<void> {
    await navigator.clipboard.writeText(this.codes().join('\n'));
    this.copied.set('Copied');
  }

  private show(codes: string[]): void {
    this.codes.set(codes);
    if (codes.length) {
      this.focus('codes-title');
    } else {
      this.finished.emit();
    }
  }

  private focus(id: string): void {
    setTimeout(() => document.getElementById(id)?.focus());
  }

  private async run(work: () => Promise<void>): Promise<void> {
    this.problem.set('');
    try {
      await work();
    } catch (error) {
      const code = codeOf(error);
      this.problem.set(say(code === 'failed' ? 'passkey-failed' : code));
    }
  }

  private post<T>(path: string, body: unknown): Promise<T> {
    return firstValueFrom(this.http.post<T>('/api/identity/mfa/' + path, body));
  }
}
