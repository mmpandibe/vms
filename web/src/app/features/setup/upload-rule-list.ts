import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { Dialog } from '../../ui/dialog';
import { SetupApi, UploadRule } from './setup-api';

const SOURCE = {
  customer: 'For this customer',
  general: 'For all customers',
  document: 'Starting value',
} as const;

/** File name, types and size for each service. */
@Component({
  selector: 'vms-upload-rule-list',
  imports: [Dialog, ReactiveFormsModule],
  template: `
    <section class="panel card" aria-labelledby="uploads">
      <h2 id="uploads" tabindex="-1">Upload rules</h2>
      <p class="small">
        In a file name, {{ '{code}' }} stands for the article, book or ISBN, and * for any text.
      </p>
      <div class="scroll" tabindex="0" role="region" aria-labelledby="uploads">
        <table class="table">
          <thead>
            <tr>
              <th scope="col">Service</th>
              <th scope="col">File name</th>
              <th scope="col">File types</th>
              <th scope="col">Size up to</th>
              <th scope="col">Rule</th>
              @if (mayEdit()) {
                <th scope="col">Actions</th>
              }
            </tr>
          </thead>
          <tbody>
            @for (r of rules(); track r.code) {
              <tr>
                <th scope="row">{{ r.name }}</th>
                <td>{{ r.pattern }}</td>
                <td>{{ r.types.join(', ') }}</td>
                <td>{{ r.maxMegabytes }} MB</td>
                <td>{{ source[r.source] }}</td>
                @if (mayEdit()) {
                  <td>
                    <div class="row">
                      <button class="btn" type="button" (click)="ask(r)">
                        Change<span class="visually-hidden"> the rule for {{ r.name }}</span>
                      </button>
                      @if (r.source === 'customer') {
                        <button class="btn" type="button" (click)="remove(r)">
                          Remove<span class="visually-hidden"> the own rule for {{ r.name }}</span>
                        </button>
                      }
                    </div>
                  </td>
                }
              </tr>
            }
          </tbody>
        </table>
      </div>
      <p class="error" role="alert">{{ problem() }}</p>
    </section>
    <vms-dialog
      dialogId="upload"
      [heading]="'Upload rule: ' + (asking()?.name ?? '')"
      [open]="asking() !== null"
      (closed)="asking.set(null)"
    >
      <form class="stack" (submit)="save($event)" novalidate>
        <div class="field">
          <label for="pattern">File name *</label>
          <input
            id="pattern"
            autocomplete="off"
            aria-required="true"
            aria-describedby="pattern-error"
            [attr.aria-invalid]="errors()['pattern'] ? true : null"
            [formControl]="pattern"
          />
          <span class="error" id="pattern-error">{{ errors()['pattern'] }}</span>
        </div>
        <fieldset aria-describedby="types-error">
          <legend>File types *</legend>
          <div class="row">
            @for (type of fileTypes(); track type) {
              <label class="pick"
                ><input
                  type="checkbox"
                  [checked]="chosen().includes(type)"
                  (change)="toggle(type)"
                />{{ type }}</label
              >
            }
          </div>
          <span class="error" id="types-error">{{ errors()['types'] }}</span>
        </fieldset>
        <div class="field">
          <label for="max">Size up to, in MB *</label>
          <input
            id="max"
            inputmode="numeric"
            autocomplete="off"
            aria-required="true"
            aria-describedby="max-error"
            [attr.aria-invalid]="errors()['max-size'] ? true : null"
            [formControl]="max"
          />
          <span class="error" id="max-error">{{ errors()['max-size'] }}</span>
        </div>
        <div class="row">
          <button class="btn primary" type="submit">Save</button>
          <button class="btn" type="button" (click)="asking.set(null)">Cancel</button>
        </div>
      </form>
    </vms-dialog>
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
    .error:empty {
      display: none;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UploadRuleList {
  private readonly api = inject(SetupApi);
  readonly rules = input.required<UploadRule[]>();
  readonly fileTypes = input.required<string[]>();
  readonly mayEdit = input.required<boolean>();
  /** The address of the rules: of a customer, or of all. */
  readonly url = input.required<string>();
  readonly changed = output<string>();
  protected readonly source = SOURCE;
  protected readonly asking = signal<UploadRule | null>(null);
  protected readonly chosen = signal<string[]>([]);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly pattern = new FormControl('', { nonNullable: true });
  protected readonly max = new FormControl('', { nonNullable: true });

  protected ask(rule: UploadRule): void {
    this.errors.set({});
    this.pattern.setValue(rule.pattern);
    this.chosen.set(rule.types);
    this.max.setValue(String(rule.maxMegabytes));
    this.asking.set(rule);
  }

  protected toggle(type: string): void {
    this.chosen.update((c) => (c.includes(type) ? c.filter((t) => t !== type) : [...c, type]));
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const rule = this.asking()!;
    this.errors.set({});
    const size = Number(this.max.value);
    try {
      await this.api.put(`${this.url()}/${rule.code}`, {
        pattern: this.pattern.value,
        types: this.chosen(),
        maxMegabytes: Number.isInteger(size) ? size : null,
      });
      this.asking.set(null);
      this.changed.emit(`${rule.name}: the upload rule was saved.`);
    } catch (error) {
      const code = codeOf(error);
      const field = ['pattern', 'types', 'max-size'].includes(code) ? code : 'pattern';
      this.errors.set({ [field]: say(code) });
      document.getElementById(field === 'max-size' ? 'max' : 'pattern')?.focus();
    }
  }

  protected async remove(rule: UploadRule): Promise<void> {
    this.problem.set('');
    try {
      await this.api.delete(`${this.url()}/${rule.code}`);
      this.changed.emit(`${rule.name}: the general rule is used again.`);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }
}
