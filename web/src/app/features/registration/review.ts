import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary, FieldError } from '../../ui/error-summary';
import { LABELS, SECTIONS, fieldErrors } from './labels';
import { PictureField } from './picture-field';
import { FieldView, RegistrationApi, RegistrationView } from './registration-api';
import { Steps } from './steps';

const FILL: Readonly<Record<string, string>> = {
  firstName: 'given-name',
  middleName: 'additional-name',
  lastName: 'family-name',
  companyName: 'organization',
  website: 'url',
  mobile: 'tel',
  alternateEmail: 'email',
  street: 'street-address',
  city: 'address-level2',
  state: 'address-level1',
  pinCode: 'postal-code',
  birthDate: 'bday',
};
const MODES: Readonly<Record<string, string>> = {
  number: 'decimal',
  phone: 'tel',
  email: 'email',
  url: 'url',
};
const STATES: Readonly<Record<string, string>> = {
  suggested: 'Suggested by AI',
  accepted: 'Accepted',
  changed: 'Changed by you',
  cleared: 'Cleared by you',
};
const TAX = ['pan', 'aadhaar', 'gstin'] as const;

@Component({
  selector: 'vms-review',
  imports: [ErrorSummary, PictureField, RouterLink, Steps],
  templateUrl: './review.html',
  styleUrl: './review.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Review {
  private readonly api = inject(RegistrationApi);
  private readonly router = inject(Router);
  protected readonly view = signal<RegistrationView | null>(null);
  /** What was typed here and is not saved yet. */
  private readonly edits = signal<Readonly<Record<string, string>>>({});
  private readonly taxEdits = signal<Readonly<Record<string, string>>>({});
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly taxFields = TAX;
  protected readonly open = computed(
    () => this.view()?.fields.filter((f) => f.state === 'suggested').length ?? 0,
  );
  protected readonly hasSuggestions = computed(
    () => this.view()?.fields.some((f) => f.state in STATES) ?? false,
  );
  /** The fields by section; a field may depend on another answer. */
  protected readonly sections = computed(() => {
    const fields = this.view()?.fields ?? [];
    const values = new Map(fields.map((f) => [f.name, this.parts(this.shown(f))]));
    const asked = fields.filter(
      (f) => !f.when || f.when.values.some((v) => values.get(f.when!.field)?.includes(v)),
    );
    return [...new Set(asked.map((f) => f.section))].map((section) => ({
      id: section,
      label: SECTIONS[section] ?? section,
      fields: asked.filter((f) => f.section === section),
    }));
  });
  protected readonly summary = computed<FieldError[]>(() =>
    Object.keys(this.errors())
      .filter((id) => this.errors()[id])
      .map((id) => ({ id, label: `${LABELS[id] ?? id}: ${this.errors()[id]}` })),
  );

  constructor() {
    void this.load();
  }

  protected label(name: string): string {
    return LABELS[name] ?? name;
  }

  protected fill(field: FieldView): string {
    return FILL[field.name] ?? 'off';
  }

  protected mode(field: FieldView): string | null {
    return MODES[field.kind] ?? null;
  }

  protected state(field: FieldView): string {
    return STATES[field.state] ?? '';
  }

  protected shown(field: FieldView): string {
    return this.edits()[field.name] ?? field.suggestion?.value ?? field.value;
  }

  protected isEdited(field: FieldView): boolean {
    const edit = this.edits()[field.name];
    return edit !== undefined && edit.trim() !== field.suggestion?.value;
  }

  protected names(field: FieldView, value: string): string {
    return this.parts(value)
      .map((code) => field.options?.find((o) => o.code === code)?.name ?? code)
      .join(', ');
  }

  protected has(field: FieldView, code: string): boolean {
    return this.parts(this.shown(field)).includes(code);
  }

  protected toggle(field: FieldView, code: string): void {
    const parts = this.parts(this.shown(field));
    this.edit(
      field.name,
      (parts.includes(code) ? parts.filter((p) => p !== code) : [...parts, code]).join(', '),
    );
  }

  protected type(field: FieldView, event: Event): void {
    this.edit(field.name, (event.target as HTMLInputElement).value);
  }

  protected check(field: FieldView): void {
    this.edit(field.name, this.shown(field) === 'yes' ? '' : 'yes');
  }

  protected taxSaved(name: string): string {
    return (this.view()?.tax as Record<string, string> | null)?.[name] ?? '';
  }

  protected taxShown(name: string): string {
    return this.taxEdits()[name] ?? '';
  }

  protected typeTax(name: string, event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.taxEdits.update((e) => ({ ...e, [name]: value }));
    this.said.set('');
  }

  protected async clearTax(name: string): Promise<void> {
    this.taxEdits.update((e) => ({ ...e, [name]: '' }));
    if (await this.saveTax(true)) {
      this.said.set(this.label(name) + ': removed.');
      document.getElementById(name)?.focus();
    }
  }

  /** Accept, change or clear one suggestion. */
  protected async decide(field: FieldView, value: string): Promise<void> {
    const index = this.view()!.fields.indexOf(field);
    if (await this.save([{ name: field.name, value }])) {
      const after = this.view()!.fields;
      this.said.set(
        `${this.label(field.name)}: ${STATES[after[index].state]?.toLowerCase() ?? 'saved'}.`,
      );
      // The buttons of this field are gone; go to the next one to check.
      const next = [...after.slice(index), ...after.slice(0, index)].find(
        (f) => f.state === 'suggested',
      );
      setTimeout(() => document.getElementById(next?.name ?? field.name)?.focus());
    }
  }

  protected async later(): Promise<void> {
    if (await this.saveAll()) {
      this.said.set('Saved. You can come back at any time within 90 days.');
    }
  }

  protected async next(event: Event): Promise<void> {
    event.preventDefault();
    if (!(await this.saveAll())) {
      return;
    }
    try {
      await this.api.reviewed(this.view()!.version);
      await this.router.navigateByUrl(
        this.view()!.shortForm ? '/registration/submit' : '/registration/questions',
      );
    } catch (error) {
      await this.failed(error);
    }
  }

  protected async load(): Promise<void> {
    try {
      const view = await this.api.view();
      if (view.submitted) {
        await this.router.navigateByUrl('/onboarding');
        return;
      }
      this.view.set(view);
    } catch (error) {
      this.problem.set(say(codeOf(error)));
    }
  }

  private edit(name: string, value: string): void {
    this.edits.update((e) => ({ ...e, [name]: value }));
    this.said.set('');
  }

  /** Suggestions that were only looked at are not part of it: they still need a decision. */
  private async saveAll(): Promise<boolean> {
    const fields = Object.entries(this.edits()).map(([name, value]) => ({ name, value }));
    return (await this.save(fields)) && (await this.saveTax(false));
  }

  private async save(fields: { name: string; value: string }[]): Promise<boolean> {
    this.problem.set('');
    this.said.set('');
    this.errors.set({});
    if (!fields.length) {
      return true;
    }
    try {
      await this.api.save(this.view()!.version, fields);
      const saved = new Set(fields.map((f) => f.name));
      this.edits.update((e) =>
        Object.fromEntries(Object.entries(e).filter(([name]) => !saved.has(name))),
      );
      await this.load();
      return true;
    } catch (error) {
      await this.failed(error);
      return false;
    }
  }

  private async saveTax(clearing: boolean): Promise<boolean> {
    const change = Object.fromEntries(
      Object.entries(this.taxEdits()).filter(([, value]) => clearing || value.trim()),
    );
    if (!Object.keys(change).length) {
      return true;
    }
    try {
      await this.api.tax(change);
      this.taxEdits.set({});
      await this.load();
      return true;
    } catch (error) {
      await this.failed(error);
      return false;
    }
  }

  private async failed(error: unknown): Promise<void> {
    const errors = fieldErrors(error);
    if (errors) {
      this.errors.set(errors);
      return;
    }
    const code = codeOf(error);
    if (code === 'changed-elsewhere') {
      await this.load();
    }
    this.problem.set(say(code));
  }

  private parts(value: string): string[] {
    return value.split(',').flatMap((p) => p.trim() || []);
  }
}
