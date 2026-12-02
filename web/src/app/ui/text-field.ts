import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  input,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';

/** A labelled text field with its hint and error beside it. */
@Component({
  selector: 'vms-text-field',
  imports: [ReactiveFormsModule],
  template: `
    <div class="field">
      <label [for]="fieldId()">{{ label() }}</label>
      <input
        [id]="fieldId()"
        [type]="type()"
        [formControl]="control()"
        [attr.autocomplete]="autocomplete()"
        [attr.inputmode]="inputmode()"
        [attr.aria-describedby]="describedBy()"
        [attr.aria-invalid]="error() ? true : null"
        [attr.aria-required]="optional() ? null : true"
      />
      @if (hint()) {
        <span class="small muted" [id]="fieldId() + '-hint'">{{ hint() }}</span>
      }
      <span class="error" [id]="fieldId() + '-error'">{{ error() }}</span>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TextField {
  readonly fieldId = input.required<string>();
  readonly label = input.required<string>();
  readonly control = input.required<FormControl<string>>();
  readonly type = input('text');
  readonly hint = input('');
  readonly error = input('');
  readonly autocomplete = input('off');
  readonly inputmode = input<string | null>(null);
  readonly optional = input(false, { transform: booleanAttribute });
  protected readonly describedBy = computed(
    () => `${this.hint() ? this.fieldId() + '-hint ' : ''}${this.fieldId()}-error`,
  );
}
