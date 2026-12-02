import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { CONTEST_STATES, Card, Line, RatingSet, formula } from './performance-api';

/** Scores, confirmed ratings and contests of a vendor in one service. */
@Component({
  selector: 'vms-score-card',
  imports: [DatePipe],
  template: `
    <section class="panel card" [attr.aria-labelledby]="prefix() + 'scores'">
      <h2 [id]="prefix() + 'scores'">{{ heading() }}</h2>
      @if (card().availability !== null) {
        <p>Available on {{ card().availability }}% of the last 365 days.</p>
      }
      @if (card().lines.length) {
        <div class="scroll" tabindex="0" role="region" [attr.aria-labelledby]="prefix() + 'scores'">
          <table class="table">
            <thead>
              <tr>
                <th scope="col">Rule</th>
                <th scope="col">Level</th>
                <th scope="col">Score, 0 to 100</th>
                <th scope="col">Files</th>
                <th scope="col">Sampled</th>
                <th scope="col">On time</th>
                <th scope="col">Positive</th>
                <th scope="col">Negative</th>
                <th scope="col">Customer negative</th>
                @if (own()) {
                  <th scope="col"><span class="visually-hidden">Contest</span></th>
                }
              </tr>
            </thead>
            <tbody>
              @for (l of card().lines; track (l.customerId ?? '') + l.level) {
                <tr>
                  <th scope="row">
                    {{ l.customer ?? 'Standard' }}<br />
                    <span class="small muted">{{ l.periodDays }} days</span>
                  </th>
                  <td>{{ l.level }}</td>
                  <td>
                    <strong>{{ l.total ?? 'None yet' }}</strong><br /><span class="small muted">{{
                      sum(l)
                    }}</span>
                  </td>
                  <td>{{ l.files }}</td>
                  <td>{{ l.sampled }} ({{ l.sampledPct }}%)</td>
                  <td>{{ l.tat }}%</td>
                  <td>{{ l.positive }}%</td>
                  <td>{{ l.negative }}%</td>
                  <td>{{ l.customerNegative }}%</td>
                  @if (own()) {
                    <td>
                      @if (!contested(l)) {
                        <button class="btn" type="button" (click)="contestLine.emit(l)">
                          Contest<span class="visually-hidden">
                            the score of level {{ l.level }}, {{ l.customer ?? 'standard' }}</span
                          >
                        </button>
                      }
                    </td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
        <p class="small muted">
          On time + positive - negative - customer negative feedback. A fixed formula, calculated
          without AI. The score decides who is asked first for work of the open pool.
        </p>
      } @else {
        <p>There are no files with a result yet.</p>
      }
      @for (r of card().ratings; track r.id) {
        <h3>
          Ratings for {{ r.process }}, {{ r.confirmedAt | date: 'dd-MMM-y' }}, confirmed by
          {{ r.by }}
        </h3>
        <dl class="facts">
          @for (i of r.items; track i.name) {
            <dt>{{ i.name }}</dt>
            <dd>{{ i.rating }} of 5</dd>
          }
          @if (r.remark) {
            <dt>Remark</dt>
            <dd class="text">{{ r.remark }}</dd>
          }
        </dl>
        @if (own() && !setContested(r)) {
          <div>
            <button class="btn" type="button" (click)="contestSet.emit(r)">
              Contest<span class="visually-hidden"> the ratings for {{ r.process }}</span>
            </button>
          </div>
        }
      }
      @if (card().contests.length) {
        <h3>Contested results</h3>
        <ul>
          @for (c of card().contests; track c.key) {
            <li>
              {{ c.key }}, {{ c.kind === 'score' ? 'score of level ' + c.level : 'ratings' }},
              {{ c.createdAt | date: 'dd-MMM-y' }}
              <span class="tag">{{ states[c.state] }}</span>
              <br />{{ c.reason }}
              @if (c.answer) {
                <br /><strong>Answer:</strong> {{ c.answer }}
              }
            </li>
          }
        </ul>
      }
    </section>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .error:empty {
      display: none;
    }
    textarea {
      width: 100%;
    }
    p,
    dd,
    li {
      overflow-wrap: anywhere;
    }
    h3 {
      margin: 4px 0 0;
      font-size: var(--text);
    }
    th a,
    li a,
    dd a {
      display: inline-block;
      min-width: 24px;
      min-height: 24px;
    }
    td .btn {
      white-space: nowrap;
    }
    ul {
      margin: 0;
      padding-left: 18px;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(190px, 100%), 1fr));
      gap: 8px 12px;
    }
    .text {
      white-space: pre-wrap;
    }
    td {
      min-width: 60px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ScoreCard {
  readonly card = input.required<Card>();
  readonly heading = input('Scores');
  readonly prefix = input('');
  readonly own = input(false);
  readonly contestLine = output<Line>();
  readonly contestSet = output<RatingSet>();
  protected readonly sum = formula;
  protected readonly states = CONTEST_STATES;

  protected contested(l: Line): boolean {
    return this.card().contests.some(
      (c) =>
        c.state === 'Open' &&
        c.kind === 'score' &&
        c.level === l.level &&
        c.customerId === l.customerId,
    );
  }

  protected setContested(r: RatingSet): boolean {
    return this.card().contests.some((c) => c.state === 'Open' && c.set === r.id);
  }
}
