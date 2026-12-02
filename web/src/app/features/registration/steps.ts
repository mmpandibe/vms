import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'vms-steps',
  template: `
    <ol class="flow" aria-label="Registration steps">
      @for (step of steps; track step) {
        <li [attr.aria-current]="$index === current() ? 'step' : null">
          {{ $index + 1 }}. {{ step }}
        </li>
      }
    </ol>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Steps {
  readonly current = input.required<number>();
  protected readonly steps = ['Account', 'Resume', 'Review', 'Submit'];
}
