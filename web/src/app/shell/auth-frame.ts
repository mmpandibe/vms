import { ChangeDetectionStrategy, Component } from '@angular/core';

/** The approved two-part layout of the sign-in pages: a green panel and the form. */
@Component({
  selector: 'vms-auth-frame',
  template: `
    <a class="skip" href="#main" (click)="skip($event)">Skip to main content</a>
    <div class="split">
      <aside class="hero" aria-label="About VMS">
        <svg
          class="deco"
          aria-hidden="true"
          viewBox="0 0 600 800"
          preserveAspectRatio="xMidYMid slice"
        >
          <circle cx="520" cy="90" r="170" />
          <circle cx="520" cy="90" r="110" />
          <circle cx="60" cy="720" r="210" />
          <circle cx="60" cy="720" r="140" />
        </svg>
        <div class="brand"><span class="logo" aria-hidden="true">V</span>VMS</div>
        <div class="text"><ng-content select="[hero]" /></div>
        <ul class="trust">
          <li>People make the decisions, AI only suggests</li>
          <li>Your data is encrypted</li>
          <li>Designed for WCAG 2.2 AA</li>
        </ul>
      </aside>
      <main id="main" tabindex="-1"><ng-content /></main>
    </div>
  `,
  styleUrl: './auth-frame.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AuthFrame {
  protected skip(event: Event): void {
    event.preventDefault();
    document.getElementById('main')?.focus();
  }
}
