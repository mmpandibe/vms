import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApplicationView } from '../onboarding/onboarding-api';

export interface ListRow {
  key: string;
  name: string | null;
  service: string;
  state: string;
  label: string;
  priority: string;
  route: string;
  assignee: string;
  due: string | null;
}

export interface ListPage {
  total: number;
  pages: number;
  now: string;
  applications: ListRow[];
}

export interface Unit {
  id: string;
  name: string;
}

export interface RatedProcess {
  code: string;
  name: string;
  parameters: { code: string; name: string }[];
}

export interface AssessmentView {
  missing: boolean;
  tests?: TestOption[];
  test?: string;
  assignedAt?: string;
  due?: string;
  submittedAt?: string | null;
  files?: { kind: string; label: string }[];
  result?: string | null;
  remarks?: string | null;
  ratings?: { name: string; rating: number }[];
  processes?: RatedProcess[] | null;
  mayExtend?: boolean;
}

export interface TestOption {
  id: string;
  name: string;
  versionNo: number;
}

export interface AiItem {
  purpose: string;
  state: string | null;
  values: { field: string; value: string; evidence: string | null; isUnsure: boolean }[] | null;
  ratings: Record<string, number>;
}

export interface CodeItem {
  code: string;
  name: string;
}

export interface ContractView {
  state: string;
  msa: string;
  termId: string | null;
  terms: { label: string; value: string }[] | null;
  hidden: boolean;
  signedAt: string | null;
  files: { kind: string; label: string }[];
  actions: string[];
  units: CodeItem[] | null;
  currencies: CodeItem[] | null;
  paymentTerms: CodeItem[] | null;
}

export interface LastStepView {
  needsContract: boolean;
  needsBank: boolean;
  hasBank: boolean;
  capacity: { unit: string; unitName: string; perDay: number } | null;
  units: CodeItem[];
  maySetCapacity: boolean;
}

export interface DetailView {
  key: string;
  name: string | null;
  service: string;
  state: string;
  label: string;
  priority: string;
  route: string;
  isShortForm: boolean;
  assignee: string;
  due: string | null;
  now: string;
  version: string;
  unit: string | null;
  usualUnit: string | null;
  units: Unit[] | null;
  steps: ApplicationView['steps'];
  sections: { title: string; items: { label: string; value: string }[] }[];
  files: { kind: string; label: string }[];
  hidden: string[];
  activity: { at: string; to: string; by: string | null; reason: string | null }[];
  notes: { at: string; author: string | null; text: string }[] | null;
  mayNote: boolean;
  maySetPriority: boolean;
  mayAllowReopen: boolean;
  reopenAllowed: string | null;
  actions: string[];
  assessment: AssessmentView | null;
  tests: TestOption[] | null;
  contract: ContractView | null;
  lastStep: LastStepView | null;
  ai: { allowed: boolean; items: AiItem[] } | null;
}

export interface ServicesView {
  units: Unit[];
  services: { code: string; name: string; unitId: string | null }[];
}

export interface ReopenRow {
  id: string;
  key: string;
  service: string;
  label: string;
  allowedAt: string;
  mayReopen: boolean;
}

@Injectable({ providedIn: 'root' })
export class ApplicationsApi {
  private readonly http = inject(HttpClient);

  search(query: object): Promise<ListPage> {
    return firstValueFrom(this.http.post<ListPage>('/api/applications/search', query));
  }

  export(query: object): Promise<Blob> {
    return firstValueFrom(
      this.http.post('/api/applications/export', query, { responseType: 'blob' }),
    );
  }

  detail(key: string): Promise<DetailView> {
    return firstValueFrom(this.http.get<DetailView>('/api/applications/' + key));
  }

  post(url: string, body: object = {}): Promise<unknown> {
    return firstValueFrom(this.http.post('/api/' + url, body));
  }

  put(url: string, body: object): Promise<unknown> {
    return firstValueFrom(this.http.put('/api/' + url, body));
  }

  upload(url: string, file: File): Promise<unknown> {
    return firstValueFrom(
      this.http.put('/api/' + url, file, {
        headers: {
          'X-File-Name': encodeURIComponent(file.name),
          'Content-Type': 'application/octet-stream',
        },
      }),
    );
  }

  services(): Promise<ServicesView> {
    return firstValueFrom(this.http.get<ServicesView>('/api/services'));
  }

  reopenable(): Promise<ReopenRow[]> {
    return firstValueFrom(this.http.get<ReopenRow[]>('/api/reopen'));
  }
}

export const ROUTES: Readonly<Record<string, string>> = {
  adhoc: 'Ad hoc registration',
  invited: 'Invited',
  direct: 'Direct',
};

export const STATES: readonly [string, string][] = [
  ['HeldForHr', 'With HR'],
  ['NdaPending', 'Sign the NDA'],
  ['HrReview', 'HR review'],
  ['BuReview', 'BU review'],
  ['AssessmentAssigned', 'Assessment'],
  ['AssessmentReview', 'Assessment review'],
  ['Contracting', 'Contract and rates'],
  ['Onboarding', 'Bank and capacity'],
  ['Active', 'On the active roster'],
  ['NotAccepted', 'Not accepted'],
  ['NotPassed', 'Assessment not passed'],
  ['Withdrawn', 'Withdrawn'],
];

/** Says in words when something is late, not only in colour. */
export function dueText(due: string | null, now: string): string {
  if (!due) {
    return '';
  }
  const late = Math.floor((Date.parse(now) - Date.parse(due)) / 86_400_000);
  return Date.parse(now) <= Date.parse(due)
    ? ''
    : late < 1
      ? 'Overdue'
      : `Overdue ${late} ${late === 1 ? 'day' : 'days'}`;
}
