import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { ApplicationsApi, ServicesView } from './applications-api';

@Component({
  selector: 'vms-services',
  imports: [ErrorSummary],
  template: `
    <h1>Services and units</h1>
    <p>
      The business unit that normally reviews a service. HR can choose another one for a single
      application.
    </p>
    <p role="status" [class.note]="said()" [class.good]="said()">{{ said() }}</p>
    <vms-error-summary [message]="problem()" />
    @if (view(); as v) {
      <section class="panel card grid">
        @for (service of v.services; track service.code) {
          <div class="field">
            <label [for]="service.code">{{ service.name }}</label>
            <select [id]="service.code" (change)="set(service.code, service.name, $event)">
              <option value="" [selected]="!service.unitId">Not set</option>
              @for (unit of v.units; track unit.id) {
                <option [value]="unit.id" [selected]="unit.id === service.unitId">
                  {{ unit.name }}
                </option>
              }
            </select>
          </div>
        }
      </section>
      @if (!v.units.length) {
        <p>There is no business unit yet. A Technology Admin adds them under Users and roles.</p>
      }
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
      grid-template-columns: repeat(auto-fit, minmax(min(260px, 100%), 1fr));
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Services {
  private readonly api = inject(ApplicationsApi);
  protected readonly view = signal<ServicesView | null>(null);
  protected readonly problem = signal('');
  protected readonly said = signal('');

  constructor() {
    void this.load();
  }

  protected async set(code: string, name: string, event: Event): Promise<void> {
    this.problem.set('');
    this.said.set('');
    const unitId = (event.target as HTMLSelectElement).value || null;
    try {
      await this.api.put('services/' + code, { unitId });
      this.said.set(name + ': saved.');
    } catch (error) {
      this.problem.set(say(codeOf(error)));
      await this.load();
    }
  }

  private async load(): Promise<void> {
    try {
      this.view.set(await this.api.services());
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
