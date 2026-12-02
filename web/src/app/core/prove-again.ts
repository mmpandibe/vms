import { Injectable, signal } from '@angular/core';

/** Asks the person to prove again who they are. The dialog is in the page frame. */
@Injectable({ providedIn: 'root' })
export class ProveAgain {
  private finish: ((ok: boolean) => void) | null = null;
  readonly open = signal(false);

  ask(): Promise<boolean> {
    this.finish?.(false);
    this.open.set(true);
    return new Promise((resolve) => (this.finish = resolve));
  }

  done(ok: boolean): void {
    this.open.set(false);
    this.finish?.(ok);
    this.finish = null;
  }
}
