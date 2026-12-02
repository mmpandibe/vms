import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api';
import { AuthFrame } from '../../shell/auth-frame';

interface Status {
  key: string;
  typeName: string;
  label: string;
  receivedAt: string;
  dueAt: string;
  closedAt: string | null;
  steps: { step: string; doneAt: string }[];
}

/** The tracking link of a privacy request. It works without signing in and shows no personal data. */
@Component({
  selector: 'vms-track',
  imports: [AuthFrame, DatePipe, RouterLink],
  template: `
    <vms-auth-frame>
      <div hero>
        <h2>Your privacy request</h2>
        <p class="lead">This page shows where your request is. It holds no personal data.</p>
      </div>
      <div class="panel auth">
        @if (status(); as s) {
          <h1>{{ s.key }} {{ s.typeName }}</h1>
          <p>
            <strong>{{ s.label }}</strong>. Received on {{ s.receivedAt | date: 'd MMMM y' }},
            answer due by {{ s.dueAt | date: 'd MMMM y' }}.
          </p>
          <ol>
            @for (step of s.steps; track $index) {
              <li>{{ step.step }}, {{ step.doneAt | date: 'd MMMM y, HH:mm' }}</li>
            }
          </ol>
        } @else if (missing()) {
          <h1>Request not found</h1>
          <p>The link is not complete. Please use the whole link of the email.</p>
        } @else {
          <h1>Your privacy request</h1>
          <p role="status">Loading.</p>
        }
        <p><a routerLink="/sign-in">Go to sign in</a></p>
      </div>
    </vms-auth-frame>
  `,
  styles: `
    ol {
      padding-left: 18px;
    }
    li {
      padding: 2px 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Track {
  protected readonly status = signal<Status | null>(null);
  protected readonly missing = signal(false);

  constructor() {
    const found = new URLSearchParams(location.hash.slice(1));
    const id = found.get('id') ?? '';
    inject(Api)
      .get<Status>(
        `privacy/track/${encodeURIComponent(id)}?token=${encodeURIComponent(found.get('token') ?? '')}`,
      )
      .then(
        (s) => this.status.set(s),
        () => this.missing.set(true),
      );
  }
}
