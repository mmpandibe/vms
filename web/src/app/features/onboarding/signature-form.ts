import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { FormControl } from '@angular/forms';
import { say } from '../../core/messages';
import { TextField } from '../../ui/text-field';

export interface Signature {
  way: 'typed' | 'drawn';
  name: string;
  picture: string | null;
  agree: true;
}

/** Signs a text with a typed name or a drawing. */
@Component({
  selector: 'vms-signature-form',
  imports: [TextField],
  template: `
    <form class="panel card" aria-labelledby="sign-title" (submit)="send($event)" novalidate>
      <h2 id="sign-title">Signature</h2>
      <vms-text-field
        fieldId="name"
        label="Your full name"
        autocomplete="name"
        [control]="name"
        [error]="nameError()"
      />
      <fieldset>
        <legend>How do you want to sign?</legend>
        <div class="row">
          <label class="pick"
            ><input
              type="radio"
              name="way"
              [checked]="way() === 'typed'"
              (change)="way.set('typed')"
            />With my typed name</label
          >
          <label class="pick"
            ><input
              type="radio"
              name="way"
              [checked]="way() === 'drawn'"
              (change)="way.set('drawn')"
            />Draw it with a mouse, pen or finger</label
          >
        </div>
      </fieldset>
      @if (way() === 'drawn') {
        <div class="field">
          <span class="label" id="pad-label">Signature field</span>
          <canvas
            #pad
            width="600"
            height="160"
            role="img"
            aria-labelledby="pad-label"
            (pointerdown)="start($event)"
            (pointermove)="move($event)"
            (pointerup)="stop()"
            (pointercancel)="stop()"
          ></canvas>
          <div><button class="btn" type="button" (click)="clear()">Clear the field</button></div>
          <span class="error" role="alert">{{ drawError() }}</span>
        </div>
      }
      <label class="pick" for="agree">
        <input
          id="agree"
          type="checkbox"
          aria-required="true"
          aria-describedby="agree-error"
          [attr.aria-invalid]="agreeError() ? true : null"
          [checked]="agree()"
          (change)="agree.set(!agree())"
        />I have read the {{ what() }} and sign it. My account, the time and my IP address are
        recorded.</label
      >
      <span class="error" id="agree-error">{{ agreeError() }}</span>
      <div class="row">
        <button class="btn primary" type="submit" [attr.aria-disabled]="busy()">
          Sign the {{ what() }}
        </button>
        <ng-content />
      </div>
    </form>
  `,
  styles: `
    .label {
      font-size: var(--text-small);
      font-weight: 600;
    }
    canvas {
      width: 100%;
      max-width: 600px;
      aspect-ratio: 600 / 160;
      border: 1px solid var(--control);
      border-radius: 7px;
      background: #fff;
      touch-action: none;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignatureForm {
  readonly what = input.required<string>();
  readonly busy = input(false);
  readonly signed = output<Signature>();
  private readonly pad = viewChild<ElementRef<HTMLCanvasElement>>('pad');
  private drawing = false;
  private drawn = false;
  protected readonly name = new FormControl('', { nonNullable: true });
  protected readonly way = signal<'typed' | 'drawn'>('typed');
  protected readonly agree = signal(false);
  protected readonly nameError = signal('');
  protected readonly drawError = signal('');
  protected readonly agreeError = signal('');

  /** For the next text: the agreement is asked again. */
  reset(): void {
    this.agree.set(false);
  }

  protected start(event: PointerEvent): void {
    this.drawing = true;
    this.pad()!.nativeElement.setPointerCapture(event.pointerId);
    const pen = this.pen();
    pen.beginPath();
    pen.moveTo(...this.place(event));
  }

  protected move(event: PointerEvent): void {
    if (this.drawing) {
      const pen = this.pen();
      pen.lineTo(...this.place(event));
      pen.stroke();
      this.drawn = true;
    }
  }

  protected stop(): void {
    this.drawing = false;
  }

  protected clear(): void {
    const pad = this.pad()!.nativeElement;
    this.pen().clearRect(0, 0, pad.width, pad.height);
    this.drawn = false;
  }

  protected send(event: Event): void {
    event.preventDefault();
    const drawing = this.way() === 'drawn';
    const short = this.name.value.trim().length < 2;
    this.nameError.set(short ? 'Type your full name.' : '');
    this.drawError.set(
      drawing && !this.drawn ? 'Draw your signature, or choose the typed name.' : '',
    );
    this.agreeError.set(this.agree() ? '' : say('agree'));
    if (short || this.drawError() || !this.agree()) {
      const first = short ? 'name' : !this.agree() && !this.drawError() ? 'agree' : null;
      if (first) {
        document.getElementById(first)?.focus();
      }
      return;
    }
    if (!this.busy()) {
      this.signed.emit({
        way: this.way(),
        name: this.name.value,
        picture: drawing ? this.pad()!.nativeElement.toDataURL('image/png').split(',')[1] : null,
        agree: true,
      });
    }
  }

  private pen(): CanvasRenderingContext2D {
    const pen = this.pad()!.nativeElement.getContext('2d')!;
    pen.lineWidth = 2.5;
    pen.lineCap = 'round';
    pen.strokeStyle = '#14233a';
    return pen;
  }

  private place(event: PointerEvent): [number, number] {
    const pad = this.pad()!.nativeElement;
    const box = pad.getBoundingClientRect();
    return [
      ((event.clientX - box.left) * pad.width) / box.width,
      ((event.clientY - box.top) * pad.height) / box.height,
    ];
  }
}
