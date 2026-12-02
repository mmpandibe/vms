import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { RegistrationApi } from './registration-api';

/** An optional picture: choose, replace or remove. */
@Component({
  selector: 'vms-picture-field',
  template: `
    <div class="field">
      <span class="label">{{ label() }}</span>
      <div class="row">
        <span class="name">{{ name() ?? 'No picture' }}</span>
        <label class="btn" [for]="kind()" [attr.aria-disabled]="busy()"
          >{{ name() ? 'Replace' : 'Choose'
          }}<span class="visually-hidden"> {{ label() }}</span></label
        >
        <input
          class="visually-hidden"
          type="file"
          accept=".jpg,.jpeg,.png"
          [id]="kind()"
          [attr.aria-describedby]="kind() + '-note ' + kind() + '-error'"
          (change)="choose($event)"
        />
        @if (name()) {
          <button class="btn" type="button" (click)="remove()">
            Remove<span class="visually-hidden"> {{ label() }}</span>
          </button>
        }
      </div>
      <span class="small muted" [id]="kind() + '-note'">JPEG or PNG, up to 2 MB. {{ note() }}</span>
      <span class="error" role="alert" [id]="kind() + '-error'">{{ problem() }}</span>
    </div>
  `,
  styles: `
    .label {
      font-size: var(--text-small);
      font-weight: 600;
    }
    .name {
      overflow-wrap: anywhere;
    }
    .btn:has(+ input:focus-visible) {
      outline: 2px solid var(--brand);
      outline-offset: 2px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PictureField {
  private readonly api = inject(RegistrationApi);
  readonly kind = input.required<string>();
  readonly label = input.required<string>();
  readonly note = input('');
  readonly name = input<string | null>(null);
  readonly changed = output();
  protected readonly busy = signal(false);
  protected readonly problem = signal('');

  protected choose(event: Event): void {
    const field = event.target as HTMLInputElement;
    const file = field.files?.[0];
    field.value = '';
    if (file) {
      void this.run(() => this.api.picture(this.kind(), file));
    }
  }

  protected remove(): void {
    void this.run(() => this.api.removePicture(this.kind()));
  }

  private async run(work: () => Promise<unknown>): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.problem.set('');
    try {
      await work();
      this.changed.emit();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    } finally {
      this.busy.set(false);
      setTimeout(() => document.getElementById(this.kind())?.focus());
    }
  }
}
