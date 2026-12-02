import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { ErrorSummary } from '../../ui/error-summary';
import { FlowDiagram } from './flow-diagram';
import { ApplicationView, OnboardingApi, StatusView } from './onboarding-api';

const TODO = {
  contract: { label: 'Read and sign the contract', path: '/contracts' },
  bank: { label: 'Enter your bank details', path: '/bank' },
  capacity: { label: 'Enter your capacity', path: '/capacity' },
} as const;

@Component({
  selector: 'vms-status',
  imports: [DatePipe, Dialog, ErrorSummary, FlowDiagram, RouterLink],
  template: `
    <h1 id="title" tabindex="-1">Onboarding status</h1>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (status(); as s) {
      @if (!s.registered) {
        <section class="panel card">
          <p>Your registration is not sent yet.</p>
          <div><a class="btn primary" routerLink="/registration">Go to registration</a></div>
        </section>
      } @else {
        <p>Each service you applied for is reviewed separately.</p>
        @if (s.ndaToSign) {
          <section class="panel card" aria-labelledby="nda">
            <h2 id="nda">Please sign the NDA</h2>
            <p>The review starts after you have signed the non-disclosure agreement.</p>
            <div>
              <a class="btn primary" routerLink="/onboarding/nda">Read and sign the NDA</a>
            </div>
          </section>
        }
        @for (app of s.applications; track app.id) {
          <section class="panel card" [attr.aria-labelledby]="'app-' + app.id">
            <div class="row between">
              <h2 [id]="'app-' + app.id">{{ app.service }}</h2>
              <span class="row">
                <span class="small muted">{{ app.key }}</span>
                <span
                  class="tag"
                  [class.good]="app.state === 'Active'"
                  [class.bad]="app.ended"
                  [class.warn]="app.state === 'NdaPending'"
                  >{{ app.label }}</span
                >
              </span>
            </div>
            @if (app.state === 'AssessmentAssigned') {
              <div>
                <a class="btn primary" routerLink="/assessments"
                  >Open the assessment<span class="visually-hidden"> for {{ app.service }}</span></a
                >
              </div>
            }
            @if (app.todo.length) {
              <div class="row">
                @for (item of app.todo; track item) {
                  <a class="btn primary" [routerLink]="todo[item].path"
                    >{{ todo[item].label
                    }}<span class="visually-hidden"> for {{ app.service }}</span></a
                  >
                }
              </div>
            }
            <vms-flow-diagram [steps]="app.steps" [label]="'Steps for ' + app.service" />
            <details>
              <summary>
                History<span class="visually-hidden"> of {{ app.service }}</span>
              </summary>
              <ul>
                @for (entry of app.history; track $index) {
                  <li>{{ entry.changedAt | date: 'dd-MMM-y, HH:mm' }}: {{ entry.to }}</li>
                }
              </ul>
            </details>
            @if (app.mayWithdraw) {
              <div>
                <button class="btn" type="button" (click)="asking.set(app)">
                  Withdraw<span class="visually-hidden"> {{ app.service }}</span>
                </button>
              </div>
            }
          </section>
        }
        @if (s.ndaSigned) {
          <p>
            <a class="btn" href="/api/onboarding/nda/signed" download>Download the signed NDA</a>
          </p>
        }
        <p class="small muted">HR means Human Resources. BU means business unit.</p>
      }
    }
    <vms-dialog
      dialogId="withdraw"
      [heading]="'Withdraw ' + (asking()?.service ?? '') + '?'"
      [open]="asking() !== null"
      (closed)="asking.set(null)"
    >
      <p>Your application for this service ends. You cannot undo this yourself.</p>
      <div class="row">
        <button class="btn primary" type="button" (click)="withdraw()">Withdraw</button>
        <button class="btn" type="button" (click)="asking.set(null)">Cancel</button>
      </div>
    </vms-dialog>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    summary {
      min-height: 24px;
      cursor: pointer;
    }
    ul {
      margin: 0;
      padding-left: 18px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Status {
  private readonly api = inject(OnboardingApi);
  protected readonly status = signal<StatusView | null>(null);
  protected readonly todo = TODO;
  protected readonly asking = signal<ApplicationView | null>(null);
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load();
  }

  protected async withdraw(): Promise<void> {
    const app = this.asking()!;
    this.asking.set(null);
    this.problem.set('');
    try {
      await this.api.withdraw(app.id);
      this.said.set(`${app.service} was withdrawn.`);
      document.getElementById('title')?.focus();
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
    await this.load();
  }

  private async load(): Promise<void> {
    try {
      this.status.set(await this.api.status());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
