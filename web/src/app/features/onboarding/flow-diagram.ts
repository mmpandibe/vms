import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ApplicationView } from './onboarding-api';

const WORDS = { done: 'Done', now: 'Now', later: 'Later', ended: 'Ended here' } as const;

/** The small onboarding diagram. It is an ordered list, so it also reads well without the picture. */
@Component({
  selector: 'vms-flow-diagram',
  template: `
    <ol [attr.aria-label]="label()">
      @for (step of steps(); track step.name) {
        <li [class]="step.state" [attr.aria-current]="step.state === 'now' ? 'step' : null">
          <span class="dot" aria-hidden="true">{{
            step.state === 'done' ? '✓' : step.state === 'ended' ? '×' : $index + 1
          }}</span>
          <span class="name">{{ step.name }}</span>
          <span class="who">{{ step.who }}</span>
          <span class="visually-hidden">: {{ words[step.state] }}</span>
        </li>
      }
    </ol>
  `,
  styles: `
    ol {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(92px, 1fr));
      gap: 8px 0;
      /* The line after the last step of a row ends at the edge. */
      overflow-x: clip;
      margin: 0;
      padding: 0;
      list-style: none;
    }
    li {
      position: relative;
      display: flex;
      flex-direction: column;
      align-items: center;
      padding: 0 4px;
      text-align: center;
      font-size: var(--text-small);
      line-height: 1.3;
    }
    li:not(:last-child)::after {
      content: '';
      position: absolute;
      top: 10px;
      left: calc(50% + 14px);
      width: calc(100% - 28px);
      border-top: 2px solid var(--control);
    }
    .dot {
      display: grid;
      place-items: center;
      width: 22px;
      height: 22px;
      margin-bottom: 2px;
      border: 2px solid var(--control);
      border-radius: 50%;
      background: var(--surface);
      font-weight: 600;
    }
    .done .dot {
      border-color: var(--done);
      background: var(--done-bg);
      color: var(--done);
    }
    .now .dot {
      border-color: var(--brand);
      background: var(--brand);
      color: var(--on-brand);
    }
    .now .name {
      font-weight: 700;
    }
    .ended .dot {
      border-color: var(--danger);
      background: var(--danger-bg);
      color: var(--danger);
    }
    .who {
      color: var(--muted);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FlowDiagram {
  readonly steps = input.required<ApplicationView['steps']>();
  readonly label = input.required<string>();
  protected readonly words = WORDS;
}
