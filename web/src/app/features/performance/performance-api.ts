import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Item } from '../jobs/jobs-api';

export interface Line {
  customer: string | null;
  customerId: string | null;
  level: number;
  files: number;
  sampled: number;
  sampledPct: number;
  tat: number;
  positive: number;
  negative: number;
  customerNegative: number;
  total: number | null;
  raw: number;
  minFiles: number;
  periodDays: number;
  ownFilesOnly: boolean;
  weights: { tat: number; positive: number; negative: number; customerNegative: number };
}

export interface RatingSet {
  id: string;
  process: string;
  confirmedAt: string;
  by: string;
  remark: string | null;
  items: { name: string; rating: number }[];
}

export interface ContestRow {
  key: string;
  kind: string;
  level: number;
  customerId: string | null;
  set: string | null;
  state: string;
  createdAt: string;
  reason: string;
  answer: string | null;
}

export interface Card {
  availability: number | null;
  lines: Line[];
  ratings: RatingSet[];
  contests: ContestRow[];
}

export interface Process {
  code: string;
  name: string;
  parameters: Item[];
}

export interface VendorView {
  key: string;
  name: string;
  serviceName: string;
  card: Card;
  mayRate: boolean;
  processes: Process[];
  ai: { state: string | null; summary: string | null; ratings: Record<string, number> } | null;
}

export interface ScorePage {
  total: number;
  pages: number;
  from: string;
  to: string;
  services: Item[];
  customers: { id: string; name: string }[];
  mayMeasure: boolean;
  mayRule: boolean;
  mayDecide: boolean;
  vendors: { key: string; name: string; service: string; level: number; line: Line }[];
}

export interface RuleRow {
  id: string;
  name: string;
  isOwn: boolean;
  version: number;
  periodDays: number;
  minFiles: number;
  ownFilesOnly: boolean;
  tat: number;
  positive: number;
  negative: number;
  customerNegative: number;
}

export const CONTEST_STATES: Readonly<Record<string, string>> = {
  Open: 'Waits for a decision',
  Accepted: 'Accepted',
  Kept: 'Not changed',
};

/** 90 + 10 - 5 - 2 = 93 */
export function formula(l: Line): string {
  const part = (weight: number, value: number) =>
    weight === 1 ? `${value}` : `${weight} x ${value}`;
  const w = l.weights;
  const sum = `${part(w.tat, l.tat)} + ${part(w.positive, l.positive)} - ${part(w.negative, l.negative)} - ${part(w.customerNegative, l.customerNegative)} = ${l.raw}`;
  return l.total === null
    ? `${sum}. No score yet, because a score needs at least ${l.minFiles} files.`
    : l.total === l.raw
      ? sum
      : `${sum}, limited to ${l.total}`;
}

@Injectable({ providedIn: 'root' })
export class PerformanceApi {
  private readonly http = inject(HttpClient);

  get<T>(url: string): Promise<T> {
    return firstValueFrom(this.http.get<T>('/api/' + url));
  }

  post<T = unknown>(url: string, body: object): Promise<T> {
    return firstValueFrom(this.http.post<T>('/api/' + url, body));
  }

  put(url: string, body: object): Promise<unknown> {
    return firstValueFrom(this.http.put('/api/' + url, body));
  }

  delete(url: string): Promise<unknown> {
    return firstValueFrom(this.http.delete('/api/' + url));
  }
}
