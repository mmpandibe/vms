import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  effect,
  input,
  output,
  viewChild,
} from '@angular/core';

/** The browser's own modal dialog: it keeps the focus inside and gives it back afterwards. */
@Component({
  selector: 'vms-dialog',
  template: `
    <dialog #box [attr.aria-labelledby]="dialogId() + '-title'" (cancel)="cancel($event)">
      <h2 [id]="dialogId() + '-title'">{{ heading() }}</h2>
      <ng-content />
    </dialog>
  `,
  styles: `
    dialog {
      width: min(420px, calc(100vw - 32px));
      padding: 16px 18px;
      border: 1px solid var(--line);
      border-radius: var(--radius);
      background: var(--surface);
      color: var(--ink);
      box-shadow: 0 10px 40px rgb(10 30 60 / 30%);
    }
    dialog[open] {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    dialog::backdrop {
      background: rgb(20 35 58 / 45%);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dialog {
  readonly dialogId = input.required<string>();
  readonly heading = input.required<string>();
  readonly open = input.required<boolean>();
  readonly closed = output();
  private readonly box = viewChild.required<ElementRef<HTMLDialogElement>>('box');

  constructor() {
    effect(() => {
      const box = this.box().nativeElement;
      if (this.open() && !box.open) {
        box.showModal();
      } else if (!this.open() && box.open) {
        box.close();
      }
    });
  }

  protected cancel(event: Event): void {
    event.preventDefault();
    this.closed.emit();
  }
}
