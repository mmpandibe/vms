import { HttpEventType } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { RegistrationApi, RegistrationView } from './registration-api';
import { Steps } from './steps';

const MAX = 10 * 1024 * 1024;

@Component({
  selector: 'vms-resume',
  imports: [ErrorSummary, RouterLink, Steps],
  template: `
    <vms-steps [current]="1" />
    <h1>Start with your resume (optional)</h1>
    <p>
      We can read it and suggest answers for your registration form. You check every answer before
      anything is sent.
    </p>
    <vms-error-summary [message]="problem()" />
    <div class="cols">
      <section class="panel card" aria-labelledby="file-title">
        <h2 id="file-title" tabindex="-1">Choose a file</h2>
        <p class="small muted" id="file-hint">
          PDF or Word (.docx), up to 10 MB. We scan it for viruses first.
        </p>
        @if (progress() !== null) {
          <div class="stack" role="status">
            <p>
              <strong>{{
                progress() === 100 ? 'Scanning and encrypting your file.' : 'Sending your file.'
              }}</strong>
            </p>
            @if (progress() === 100) {
              <progress aria-label="Scanning your file"></progress>
            } @else {
              <progress aria-label="Sending your file" max="100" [value]="progress()"></progress>
            }
            <div><button class="btn" type="button" (click)="stopUpload()">Stop</button></div>
          </div>
        } @else {
          @if (view()?.resume; as resume) {
            <p class="note good" role="status">
              <strong>{{ resume.fileName }}</strong> is ready. The virus scan passed.
            </p>
            @if (view()?.reading === 'Requested') {
              <div class="stack" role="status">
                <p><strong>Reading your resume.</strong></p>
                <progress aria-label="Reading your resume"></progress>
                <div><button class="btn" type="button" (click)="stop()">Stop reading</button></div>
              </div>
            } @else if (view()?.reading === 'Ready') {
              <div class="stack" role="status">
                @if (view()!.suggestionCount) {
                  <p>
                    <strong>Finished.</strong> {{ view()!.suggestionCount }}
                    {{ view()!.suggestionCount === 1 ? 'suggestion is' : 'suggestions are' }} ready
                    to check.
                  </p>
                  <div>
                    <a class="btn primary" routerLink="/registration/review"
                      >Check the suggestions</a
                    >
                  </div>
                } @else {
                  <p>
                    <strong>Finished.</strong> We found nothing to suggest. Please fill in the form
                    yourself.
                  </p>
                }
              </div>
            } @else {
              @if (view()?.reading === 'Failed') {
                <p class="note bad" role="status">
                  Reading did not finish. Try again, or fill in the form yourself.
                </p>
              }
              @if (view()?.aiOn) {
                <label class="pick" for="agree">
                  <input
                    id="agree"
                    type="checkbox"
                    aria-describedby="agree-error"
                    [attr.aria-invalid]="agreeError() ? true : null"
                    [checked]="agreed()"
                    (change)="agreed.set(!agreed())"
                  />I understand an AI service will read this resume, and I allow it.</label
                >
                <span class="error" id="agree-error">{{ agreeError() }}</span>
                <div>
                  <button class="btn primary" type="button" (click)="read()">
                    Read my resume and fill the form
                  </button>
                </div>
              } @else {
                <p>AI is not available, please continue manually.</p>
              }
            }
            <div class="row">
              <a class="btn" href="/api/registration/resume" download>Download</a>
              <button class="btn" type="button" (click)="remove()">Remove file</button>
            </div>
          }
          <div class="row">
            <label class="btn file" [class.primary]="!view()?.resume" for="file">{{
              view()?.resume ? 'Choose another file' : 'Choose resume file'
            }}</label>
            <input
              id="file"
              class="visually-hidden"
              type="file"
              accept=".pdf,.docx"
              aria-describedby="file-hint"
              (change)="choose($event)"
            />
          </div>
        }
      </section>
      <aside class="panel card" aria-labelledby="ai-title">
        <h2 id="ai-title">How artificial intelligence (AI) is used</h2>
        <ul>
          <li>It only suggests answers. It does not decide whether you are accepted.</li>
          <li>
            ID, tax and bank numbers we detect are removed before it reads the text. Please leave
            them out where you can.
          </li>
          <li>You type your PAN (tax number) and bank details yourself.</li>
          <li>You can take back your permission at any time under My privacy.</li>
          <li>Skipping this step does not affect your application.</li>
        </ul>
        <div><a class="btn" routerLink="/registration/review">Fill the form myself</a></div>
      </aside>
    </div>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .cols {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(300px, 100%), 1fr));
      align-items: start;
      gap: 10px;
    }
    ul {
      margin: 0;
      padding-left: 18px;
    }
    progress {
      width: 100%;
      accent-color: var(--brand);
    }
    .file:has(+ input:focus-visible) {
      outline: 2px solid var(--brand);
      outline-offset: 2px;
    }
    .note strong {
      overflow-wrap: anywhere;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Resume {
  private readonly api = inject(RegistrationApi);
  private readonly router = inject(Router);
  private sending: Subscription | null = null;
  private timer: ReturnType<typeof setTimeout> | undefined;
  private gone = false;
  protected readonly view = signal<RegistrationView | null>(null);
  protected readonly progress = signal<number | null>(null);
  protected readonly agreed = signal(false);
  protected readonly agreeError = signal('');
  protected readonly problem = signal('');

  constructor() {
    void this.load();
    inject(DestroyRef).onDestroy(() => {
      this.gone = true;
      clearTimeout(this.timer);
    });
  }

  protected choose(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) {
      return;
    }
    this.problem.set('');
    if (!/\.(pdf|docx)$/i.test(file.name) || file.size > MAX || file.size === 0) {
      this.problem.set(
        say(file.size > MAX ? 'file-too-large' : file.size === 0 ? 'file-empty' : 'file-type'),
      );
      return;
    }
    this.progress.set(0);
    this.sending = this.api.upload(file).subscribe({
      next: (e) => {
        if (e.type === HttpEventType.UploadProgress && e.total) {
          this.progress.set(Math.round((e.loaded / e.total) * 100));
        } else if (e.type === HttpEventType.Response) {
          void this.sent();
        }
      },
      error: (error: unknown) => void this.sent(say(codeOf(error))),
    });
  }

  protected async stopUpload(): Promise<void> {
    this.sending?.unsubscribe();
    await this.sent();
  }

  protected async read(): Promise<void> {
    this.agreeError.set('');
    if (!this.agreed()) {
      this.agreeError.set(say('no-consent'));
      document.getElementById('agree')?.focus();
      return;
    }
    await this.run(() => this.api.read());
  }

  protected stop(): Promise<void> {
    return this.run(() => this.api.stop());
  }

  protected remove(): Promise<void> {
    return this.run(() => this.api.remove());
  }

  private async sent(problem = ''): Promise<void> {
    this.progress.set(null);
    await this.load();
    this.problem.set(problem);
    if (!problem) {
      this.focusTitle();
    }
  }

  private async run(work: () => Promise<unknown>): Promise<void> {
    this.problem.set('');
    let problem = '';
    try {
      await work();
    } catch (error) {
      problem = say(codeOf(error));
    }
    await this.load();
    if (problem) {
      this.problem.set(problem);
    } else {
      // The button that was used is gone, so the focus must not get lost.
      this.focusTitle();
    }
  }

  private focusTitle(): void {
    setTimeout(() => document.getElementById('file-title')?.focus());
  }

  private async load(): Promise<void> {
    clearTimeout(this.timer);
    try {
      const view = await this.api.view();
      if (view.submitted) {
        await this.router.navigateByUrl('/onboarding');
        return;
      }
      this.view.set(view);
      this.agreed.set(this.agreed() || view.aiAllowed);
      if (view.reading === 'Requested' && !this.gone) {
        this.timer = setTimeout(() => void this.load(), 1500);
      }
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
