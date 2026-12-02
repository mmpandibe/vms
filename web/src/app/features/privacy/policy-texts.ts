import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

interface Policy {
  kind: string;
  title: string;
  versionNo: string;
  publishedAt: string;
  summary: string;
  bodyText: string;
}

/** The current security policy and privacy notice. */
@Component({
  selector: 'vms-policy-texts',
  imports: [DatePipe],
  template: `
    @for (policy of policies(); track policy.kind) {
      <section class="stack" [attr.aria-labelledby]="policy.kind">
        <h2 [id]="policy.kind">{{ policy.title }}</h2>
        <p class="small muted">
          Version {{ policy.versionNo }}, published {{ policy.publishedAt | date: 'd MMMM y' }}
        </p>
        <p><strong>In short:</strong> {{ policy.summary }}</p>
        <p class="body">{{ policy.bodyText }}</p>
      </section>
    }
    @if (failed()) {
      <p class="note bad" role="alert">The texts could not be loaded. Please reload the page.</p>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 14px;
    }
    .body {
      white-space: pre-line;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PolicyTexts {
  protected readonly policies = signal<Policy[]>([]);
  protected readonly failed = signal(false);
  readonly loaded = output();

  constructor() {
    firstValueFrom(inject(HttpClient).get<Policy[]>('/api/privacy/policies')).then(
      (list) => {
        this.policies.set(list);
        this.loaded.emit();
      },
      () => this.failed.set(true),
    );
  }
}
