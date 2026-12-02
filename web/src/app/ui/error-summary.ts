import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  effect,
  inject,
  input,
} from '@angular/core';

export interface FieldError {
  readonly id: string;
  readonly label: string;
}

/** Lists the fields to correct and takes the focus when it appears. */
@Component({
  selector: 'vms-error-summary',
  template: `
    @if (errors().length || message()) {
      <div class="note bad" role="alert" tabindex="-1">
        @if (message()) {
          <p>{{ message() }}</p>
        }
        @if (errors().length) {
          <p><strong>Please correct:</strong></p>
          <ul>
            @for (error of errors(); track error.id) {
              <li>
                <a [href]="'#' + error.id" (click)="go($event, error.id)">{{ error.label }}</a>
              </li>
            }
          </ul>
        }
      </div>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ErrorSummary {
  readonly errors = input<readonly FieldError[]>([]);
  readonly message = input('');
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  constructor() {
    effect(() => {
      if (this.errors().length || this.message()) {
        setTimeout(() => this.host.nativeElement.querySelector<HTMLElement>('.note')?.focus());
      }
    });
  }

  protected go(event: Event, id: string): void {
    event.preventDefault();
    document.getElementById(id)?.focus();
  }
}
