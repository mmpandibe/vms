import { Injectable, signal } from '@angular/core';

const KEY = 'vms-menu';

/** Whether the menu shows text. Only this display choice is kept in the browser. */
@Injectable({ providedIn: 'root' })
export class MenuState {
  private readonly state = signal(this.load());
  readonly expanded = this.state.asReadonly();

  toggle(): void {
    this.state.update((open) => !open);
    try {
      localStorage.setItem(KEY, this.state() ? 'open' : 'closed');
    } catch {
      // Storage is off; the choice lasts for this page only.
    }
  }

  private load(): boolean {
    try {
      const saved = localStorage.getItem(KEY);
      if (saved) {
        return saved === 'open';
      }
    } catch {
      // Storage is off.
    }
    return !globalThis.matchMedia?.('(max-width: 860px)').matches;
  }
}
