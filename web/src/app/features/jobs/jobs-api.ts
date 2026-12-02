import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface Item {
  code: string;
  name: string;
}

export interface TitleOption {
  id: string;
  name: string;
  customer: string;
}

export interface JobOptions {
  titles: TitleOption[];
  ownTitles: TitleOption[];
  services: (Item & { units: Item[] })[];
}

export interface JobRow {
  key: string;
  title: string;
  customer: string;
  article: string;
  service: string;
  state: string;
  label: string;
  need: string | null;
  priority: string;
  vendor: string | null;
  due: string;
}

export interface JobPage {
  total: number;
  pages: number;
  now: string;
  jobs: JobRow[];
}

export interface FileView {
  id: string;
  name: string;
  size: number;
}

export interface ResultView {
  rounds: {
    round: number;
    submittedAt: string;
    unitsActual: number;
    isLate: boolean;
    files: FileView[];
    check: { passed: boolean; checkedAt: string; by: string | null; remark: string | null } | null;
  }[];
  unitsFinal: number | null;
  isQcNeeded: boolean;
  threshold: {
    requestedValue: number;
    limitValue: number;
    unitName: string;
    reason: string;
    decision: string | null;
    by: string | null;
    remark: string | null;
  } | null;
}

export interface JobDetail {
  key: string;
  title: { id: string; name: string; customer: string };
  pm: string | null;
  article: string;
  service: string;
  complexity: number;
  units: number;
  unitName: string;
  state: string;
  label: string;
  need: string | null;
  priority: string;
  due: string;
  now: string;
  version: string;
  vendor: string | null;
  vendorId: string | null;
  files: FileView[];
  assignments: { vendor: string; mode: string; assignedAt: string; endedAt: string | null }[];
  why: {
    decidedAt: string;
    ruleVersion: number;
    chosen: string | null;
    candidates: { vendor: string; free: number; result: string; score: number | null }[];
  } | null;
  activity: {
    at: string;
    to: string;
    code: string | null;
    by: string | null;
    reason: string | null;
  }[];
  mayManage: boolean;
  mayAssign: boolean;
  mayCheck: boolean;
  mayDecideThreshold: boolean;
  mayWithdraw: boolean;
  result: ResultView | null;
  external: string | null;
  isPartnerAllocated: boolean;
  candidates: { vendorId: string; name: string; free: number; result: string }[];
  ai: {
    state: string | null;
    vendorId: string | null;
    vendor: string | null;
    reason: string | null;
  } | null;
}

export interface Made {
  key: string;
  state: string;
  need: string | null;
  vendor: string | null;
}

export interface Mine {
  key: string;
  title: string;
  customer: string;
  article: string;
  service: string;
  units: number;
  unitName: string;
  state: string;
  label: string;
  priority: string;
  due: string;
  late: boolean;
  elsewhere: boolean;
  open: boolean;
  mayReject: boolean;
  remark: string | null;
  results: FileView[];
  expected: { name: string; types: string[]; maxMegabytes: number } | null;
  threshold: { unit: string; value: number; same: boolean } | null;
  files: FileView[];
}

/** Why a person is needed. */
export const NEEDS: Readonly<Record<string, string>> = {
  'no-rule': 'No rule',
  manual: 'Manual rule',
  full: 'All vendors are full',
  service: 'Unknown service',
  rejected: 'Rejected by vendors',
  withdrawn: 'Taken back from a vendor',
  files: 'Files are missing',
  partner: 'The other system allocates',
};

/** What a vendor is for a job. */
export const RESULTS: Readonly<Record<string, string>> = {
  fits: 'Has room',
  full: 'Full',
  away: 'Away until the due date',
  unit: 'Counts in another unit',
  rejected: 'Rejected this job',
  gone: 'Not on the roster or not added to the customer',
};

export const STATES: readonly [string, string][] = [
  ['NeedsPerson', 'Needs a person'],
  ['Assigned', 'Assigned'],
  ['InProgress', 'In progress'],
  ['Received', 'Received'],
  ['InQc', 'Quality check'],
  ['Returned', 'Returned for correction'],
  ['ThresholdHold', 'Threshold decision'],
  ['Completed', 'Completed'],
  ['Withdrawn', 'Withdrawn'],
];

@Injectable({ providedIn: 'root' })
export class JobsApi {
  private readonly http = inject(HttpClient);

  get<T>(url: string): Promise<T> {
    return firstValueFrom(this.http.get<T>('/api/' + url));
  }

  delete(url: string): Promise<unknown> {
    return firstValueFrom(this.http.delete('/api/' + url));
  }

  post<T = unknown>(url: string, body: object = {}): Promise<T> {
    return firstValueFrom(this.http.post<T>('/api/' + url, body));
  }

  zip(url: string, keys: string[]): Promise<Blob> {
    return firstValueFrom(this.http.post('/api/' + url, { keys }, { responseType: 'blob' }));
  }

  upload<T>(url: string, file: File, params: Record<string, string> = {}): Promise<T> {
    return firstValueFrom(
      this.http.put<T>('/api/' + url, file, {
        params: new HttpParams({ fromObject: params }),
        headers: {
          'X-File-Name': encodeURIComponent(file.name),
          'Content-Type': 'application/octet-stream',
        },
      }),
    );
  }
}

export const size = (bytes: number): string =>
  bytes < 1024 * 1024
    ? `${Math.max(1, Math.round(bytes / 1024))} KB`
    : `${(bytes / 1024 / 1024).toFixed(1)} MB`;
