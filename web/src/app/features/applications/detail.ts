import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { codeOf } from '../../core/answers';
import { say } from '../../core/messages';
import { ErrorSummary } from '../../ui/error-summary';
import { FlowDiagram } from '../onboarding/flow-diagram';
import { AiHelp } from './ai-help';
import { ApplicationsApi, DetailView, ROUTES, RatedProcess, dueText } from './applications-api';
import { AssessmentPanel } from './assessment-panel';
import { ContractPanel } from './contract-panel';

interface Action {
  label: string;
  done: string;
  needs?: 'reason' | 'unit' | 'due' | 'ratings';
}

const ACTIONS: Readonly<Record<string, Action>> = {
  'hr-continue': { label: 'Lift the hold and continue', done: 'The hold was lifted.' },
  'hr-decline': {
    label: 'Confirm the decline',
    done: 'The decline was confirmed.',
    needs: 'reason',
  },
  'hr-pass': { label: 'Send to the BU Head', done: 'Sent to the BU Head.', needs: 'unit' },
  'hr-reject': {
    label: 'Reject with a reason',
    done: 'The application was rejected.',
    needs: 'reason',
  },
  'bu-assess': { label: 'Pass to assessment', done: 'Passed to assessment.', needs: 'due' },
  'bu-pass': { label: 'Pass', done: 'The assessment was passed.', needs: 'ratings' },
  'bu-fail': { label: 'Do not pass', done: 'The assessment was not passed.', needs: 'reason' },
  'bu-close': {
    label: 'Close: the test was not undertaken',
    done: 'The application was closed.',
    needs: 'reason',
  },
  'bu-accept': { label: 'Accept without assessment', done: 'The vendor was accepted.' },
  'bu-reject': {
    label: 'Reject for this service',
    done: 'The application was rejected.',
    needs: 'reason',
  },
};

@Component({
  selector: 'vms-application',
  imports: [
    AiHelp,
    AssessmentPanel,
    ContractPanel,
    DatePipe,
    ErrorSummary,
    FlowDiagram,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './detail.html',
  styleUrl: './detail.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Detail {
  private readonly api = inject(ApplicationsApi);
  private readonly key = inject(ActivatedRoute).snapshot.paramMap.get('key')!;
  protected readonly view = signal<DetailView | null>(null);
  protected readonly missing = signal(false);
  protected readonly problem = signal('');
  protected readonly said = signal('');
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly action = signal('');
  protected readonly busy = signal(false);
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly unit = new FormControl('', { nonNullable: true });
  protected readonly test = new FormControl('', { nonNullable: true });
  protected readonly remarks = new FormControl('', { nonNullable: true });
  protected readonly process = signal<RatedProcess | null>(null);
  protected readonly ratings = signal<Readonly<Record<string, number>>>({});
  private timer: ReturnType<typeof setTimeout> | undefined;
  private gone = false;
  protected readonly due = new FormControl('', { nonNullable: true });
  protected readonly note = new FormControl('', { nonNullable: true });
  protected readonly reopen = new FormControl('', { nonNullable: true });
  protected readonly routes = ROUTES;

  constructor() {
    void this.load();
    inject(DestroyRef).onDestroy(() => {
      this.gone = true;
      clearTimeout(this.timer);
    });
  }

  protected setProcess(event: Event): void {
    const code = (event.target as HTMLSelectElement).value;
    this.process.set(this.view()?.assessment?.processes?.find((p) => p.code === code) ?? null);
    this.ratings.set({});
  }

  protected rate(code: string, event: Event): void {
    const value = Number((event.target as HTMLSelectElement).value);
    this.ratings.update((r) => ({ ...r, [code]: value }));
  }

  /** The suggested ratings become a starting point that the BU Head still saves or changes. */
  protected useRatings(suggested: Record<string, number>): void {
    const processes = this.view()?.assessment?.processes ?? [];
    const process =
      this.process() ?? processes.find((p) => p.parameters.every((x) => suggested[x.code])) ?? null;
    if (!process) {
      return;
    }
    this.process.set(process);
    this.action.set('bu-pass');
    this.ratings.set(
      Object.fromEntries(
        process.parameters.flatMap((p) => (suggested[p.code] ? [[p.code, suggested[p.code]]] : [])),
      ),
    );
    this.said.set('The suggested ratings are in the form. Please check each one.');
    setTimeout(() => document.getElementById('decide')?.focus());
  }

  protected async refresh(done = ''): Promise<void> {
    await this.load(true);
    this.said.set(done);
  }

  protected async contractChanged(done: string): Promise<void> {
    await this.refresh(done);
    document.getElementById('title')?.focus();
  }

  protected label(action: string): string {
    return ACTIONS[action]?.label ?? action;
  }

  protected needs(action: string): string {
    return ACTIONS[action]?.needs ?? '';
  }

  protected late(view: DetailView): string {
    return dueText(view.due, view.now);
  }

  protected async decide(event: Event): Promise<void> {
    event.preventDefault();
    const action = this.action();
    const needs = this.needs(action);
    this.errors.set({});
    if (!action) {
      this.fail('action', 'Choose a decision.', 'decision');
    } else if (needs === 'reason' && this.reason.value.trim().length < 3) {
      this.fail('reason', say('reason'), 'reason');
    } else if (needs === 'unit' && !this.unit.value) {
      this.fail('unit', say('unit-choose'), 'unit');
    } else if (needs === 'due' && !this.test.value) {
      this.fail('test', say('test-choose'), 'test');
    } else if (needs === 'due' && !this.due.value) {
      this.fail('due', say('due'), 'due');
    } else if (needs === 'ratings' && this.unrated()) {
      this.fail('ratings', say('ratings'), this.unrated());
    } else {
      await this.run(ACTIONS[action].done, () =>
        this.api.post(`applications/${this.key}/decision`, {
          version: this.view()!.version,
          action,
          reason: needs === 'reason' ? this.reason.value : null,
          unitId: needs === 'unit' ? this.unit.value : null,
          dueOn: needs === 'due' ? this.due.value : null,
          testFileId: needs === 'due' ? this.test.value : null,
          process: this.process()?.code ?? null,
          ratings: this.process() ? this.ratings() : null,
          remarks: needs === 'ratings' ? this.remarks.value : null,
        }),
      );
    }
  }

  protected setPriority(event: Event): Promise<void> {
    const priority = (event.target as HTMLSelectElement).value;
    return this.run(`Priority: ${priority}.`, () =>
      this.api.put(`applications/${this.key}/priority`, { priority }),
    );
  }

  protected async addNote(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    if (!this.note.value.trim()) {
      this.fail('note', say('note'), 'note');
      return;
    }
    await this.run('The note was added.', async () => {
      await this.api.post(`applications/${this.key}/notes`, { text: this.note.value });
      this.note.setValue('');
    });
  }

  protected async allowReopen(event: Event): Promise<void> {
    event.preventDefault();
    this.errors.set({});
    if (this.reopen.value.trim().length < 3) {
      this.fail('reopen', say('reason'), 'reopen');
      return;
    }
    await this.run('A Technology Admin can now reopen it.', () =>
      this.api.post(`applications/${this.key}/allow-reopen`, { text: this.reopen.value }),
    );
  }

  /** The first field that still needs a rating. */
  private unrated(): string {
    const processes = this.view()?.assessment?.processes ?? [];
    if (!processes.length) {
      return '';
    }
    const process = this.process();
    return process
      ? (process.parameters.find((p) => !this.ratings()[p.code])?.code ?? '')
      : 'process';
  }

  private fail(field: string, text: string, focus: string): void {
    this.errors.set({ [field]: text });
    document.getElementById(focus)?.focus();
  }

  private async run(done: string, work: () => Promise<unknown>): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.problem.set('');
    this.said.set('');
    try {
      await work();
      await this.load();
      this.said.set(done);
      document.getElementById('title')?.focus();
    } catch (error) {
      const code = codeOf(error);
      if (code === 'changed-elsewhere') {
        await this.load();
      }
      this.problem.set(say(code));
    } finally {
      this.busy.set(false);
    }
  }

  /** Keeping: what the person is typing stays while a suggestion arrives. */
  private async load(keep = false): Promise<void> {
    clearTimeout(this.timer);
    try {
      const view = await this.api.detail(this.key);
      this.view.set(view);
      if (!keep) {
        this.action.set('');
        this.reason.setValue('');
        this.unit.setValue(view.usualUnit ?? '');
        this.ratings.set({});
        const processes = view.assessment?.processes ?? [];
        this.process.set(processes.length === 1 ? processes[0] : null);
      }
      if (view.ai?.items.some((i) => i.state === 'Requested') && !this.gone) {
        this.timer = setTimeout(() => void this.load(true), 1500);
      }
    } catch {
      this.missing.set(true);
    }
  }
}
