import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Item } from '../jobs/jobs-api';

export interface Row {
  key: string;
  job: string;
  article: string;
  title: string;
  vendor: string;
  type: string;
  state: string;
  label: string;
  openedAt: string;
  due: string | null;
}

export interface Page {
  total: number;
  pages: number;
  now: string;
  types: Item[];
  threads: Row[];
}

export interface Thread {
  key: string;
  job: string;
  article: string;
  title: string;
  service: string;
  vendor: string;
  type: string;
  typeName: string;
  state: string;
  label: string;
  openedAt: string;
  closedAt: string | null;
  due: string | null;
  now: string;
  version: string;
  mayWrite: boolean;
  types: Item[];
  messages: { isVendor: boolean; by: string; sentAt: string; text: string }[];
}

export interface OfJob {
  threads: { key: string; type: string; state: string; label: string; openedAt: string }[];
  mayOpen: boolean;
  types: Item[];
  ai: boolean;
}

export interface Suggestion {
  state: string;
  type: string | null;
  typeName: string | null;
  theme: string | null;
  draft: string | null;
}

export const SENSITIVE =
  'The text has words about health, belief, origin, politics, private life or identity numbers. Please remove them, unless the work cannot be described without them.';

@Injectable({ providedIn: 'root' })
export class FeedbackApi {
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
}
