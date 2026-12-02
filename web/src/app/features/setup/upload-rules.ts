import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Session } from '../../core/session';
import { ErrorSummary } from '../../ui/error-summary';
import { SetupApi, UploadRule } from './setup-api';
import { UploadRuleList } from './upload-rule-list';

@Component({
  selector: 'vms-upload-rules',
  imports: [ErrorSummary, RouterLink, UploadRuleList],
  template: `
    <p><a routerLink="/customers">Customers</a></p>
    <h1 id="title" tabindex="-1">Upload rules for all customers</h1>
    <p>A customer can have an own rule, which is set on the page of the customer.</p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      <vms-upload-rule-list
        [rules]="v.rules"
        [fileTypes]="v.fileTypes"
        [mayEdit]="session.can('setup.customers')"
        url="upload-rules"
        (changed)="load($event)"
      />
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(200px, 100%), 1fr));
      gap: 8px 12px;
    }
    .ask {
      align-items: flex-end;
    }
    th a {
      display: inline-block;
      min-height: 24px;
      font-weight: 600;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UploadRules {
  private readonly api = inject(SetupApi);
  protected readonly session = inject(Session);
  protected readonly view = signal<{ rules: UploadRule[]; fileTypes: string[] } | null>(null);
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load('');
  }

  protected async load(said: string): Promise<void> {
    try {
      this.view.set(await this.api.get('upload-rules'));
      this.said.set(said);
      if (said) {
        document.getElementById('title')?.focus();
      }
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
