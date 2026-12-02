import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { Api } from '../../core/api';
import { say } from '../../core/messages';
import { Session } from '../../core/session';
import { ErrorSummary } from '../../ui/error-summary';

interface Tile {
  label: string;
  count: number;
  path: string;
  isAlert: boolean;
}

/** The dashboard of each role (HLP-02). */
@Component({
  selector: 'vms-start',
  imports: [ErrorSummary, RouterLink],
  template: `
    <h1>Vendor Management System</h1>
    <vms-error-summary [message]="problem()" />
    @if (session.can('registration.self')) {
      <section class="panel card" aria-labelledby="state">
        <h2 id="state">Your registration</h2>
        <p>Start with your resume, or fill in the form yourself. You can stop and finish later.</p>
        <div><a class="btn primary" routerLink="/registration">Go to registration</a></div>
      </section>
    }
    @if (tiles(); as list) {
      <section class="panel card" aria-labelledby="open">
        <h2 id="open">Your open work</h2>
        @if (list.length) {
          <ul class="tiles">
            @for (t of list; track t.label) {
              <li>
                <a [routerLink]="t.path" [class.alert]="t.isAlert">
                  <span class="count">{{ t.count }}</span> {{ t.label }}
                  @if (t.isAlert) {
                    <span class="tag bad">Please look</span>
                  }
                </a>
              </li>
            }
          </ul>
        } @else {
          <p>Nothing waits for you.</p>
        }
      </section>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .tiles {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(190px, 100%), 1fr));
      gap: 8px;
    }
    .tiles a {
      display: block;
      height: 100%;
      padding: 8px 12px;
      border: 1px solid var(--line);
      border-radius: 8px;
      background: var(--panel, #fff);
      text-decoration: none;
      overflow-wrap: anywhere;
    }
    .tiles a:hover {
      text-decoration: underline;
    }
    .tiles a.alert {
      border-width: 2px;
    }
    .count {
      display: block;
      font-size: 20px;
      font-weight: 700;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Start {
  protected readonly session = inject(Session);
  protected readonly tiles = signal<Tile[] | null>(null);
  protected readonly problem = signal('');

  constructor() {
    inject(Api)
      .get<Tile[]>('start')
      .then(
        (tiles) => this.tiles.set(tiles),
        (error: unknown) => this.problem.set(say(codeOf(error))),
      );
  }
}
