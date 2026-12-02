import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { MyRequests } from './my-requests';

interface Overview {
  policies: { title: string; versionNo: string; givenAt: string }[];
  optional: { code: string; text: string; since: string | null }[];
}

@Component({
  selector: 'vms-my-privacy',
  imports: [DatePipe, ErrorSummary, MyRequests, RouterLink],
  template: `
    <h1>My privacy</h1>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    <section class="panel card" aria-labelledby="optional">
      <h2 id="optional">Your choices</h2>
      <p>
        These are up to you. You can change them at any time, and nothing else depends on them.
        Earlier choices stay on record as proof.
      </p>
      @for (item of data()?.optional; track item.code) {
        <div class="row between choice">
          <span>
            {{ item.text }}<br />
            <span class="small muted">{{
              item.since ? 'Allowed since ' + (item.since | date: 'd MMMM y') : 'Not allowed'
            }}</span>
          </span>
          <button class="btn" type="button" (click)="change(item.code, item.text, !item.since)">
            {{ item.since ? 'Take back' : 'Allow' }}
            <span class="visually-hidden">: {{ item.text }}</span>
          </button>
        </div>
      }
    </section>
    <section class="panel card" aria-labelledby="accepted">
      <h2 id="accepted">What you accepted</h2>
      <ul>
        @for (item of data()?.policies; track $index) {
          <li>
            {{ item.title }}, version {{ item.versionNo }}, on {{ item.givenAt | date: 'd MMMM y' }}
          </li>
        }
      </ul>
      <p><a routerLink="/privacy">Read the security policy and the privacy notice</a></p>
    </section>
    <vms-my-requests />
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .choice {
      padding: 4px 0;
      border-top: 1px solid var(--line);
    }
    ul {
      margin: 0;
      padding-left: 18px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyPrivacy {
  private readonly http = inject(HttpClient);
  protected readonly data = signal<Overview | null>(null);
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load();
  }

  protected async change(code: string, text: string, give: boolean): Promise<void> {
    this.problem.set('');
    this.said.set('');
    const url = '/api/privacy/consents/' + code;
    try {
      await firstValueFrom(give ? this.http.put(url, {}) : this.http.delete(url));
      await this.load();
      this.said.set(text + (give ? ': allowed.' : ': taken back.'));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private async load(): Promise<void> {
    try {
      this.data.set(await firstValueFrom(this.http.get<Overview>('/api/privacy/consents')));
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
