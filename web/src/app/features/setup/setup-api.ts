import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { say } from '../../core/messages';

export interface Item {
  code: string;
  name: string;
}

export interface Person {
  id: string;
  name: string | null;
}

export interface Options {
  activities: Item[];
  units: Item[];
  cycles: Item[];
  pms: Person[];
  managers: Person[];
}

export interface CustomersView {
  customers: {
    id: string;
    code: string;
    name: string;
    isActive: boolean;
    unit: string | null;
    titles: number;
  }[];
  units: Person[] | null;
}

export interface UploadRule {
  code: string;
  name: string;
  pattern: string;
  types: string[];
  maxMegabytes: number;
  source: 'customer' | 'general' | 'document';
}

export interface CustomerView {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
  version: string;
  unit: string | null;
  mayManage: boolean;
  titles: {
    id: string;
    code: string;
    name: string;
    activity: string;
    complexityLevel: number;
    isActive: boolean;
    pm: string | null;
  }[];
  vendors: { id: string; vendorId: string; name: string | null; service: string }[];
  candidates: {
    service: string;
    serviceName: string;
    vendorId: string;
    key: string;
    name: string | null;
  }[];
  uploadRules: UploadRule[];
  fileTypes: string[];
  options: Options | null;
}

export interface Rule {
  mode: string;
  pool: string;
  method: string;
  qc: string;
  qcEvery: number | null;
  version: number;
  effectiveFrom: string;
  effectiveTo: string | null;
  by: string | null;
  vendors: { vendorId: string; name: string | null; inScope: boolean }[];
}

export interface ServiceRules extends Item {
  rule: Rule | null;
  history: Rule[];
  vendors: { vendorId: string; name: string | null }[];
}

export interface TitleView {
  id: string;
  customer: { id: string; name: string };
  code: string;
  name: string;
  activity: string;
  activityName: string;
  complexity: number;
  pm: string;
  pmName: string | null;
  accountManager: string | null;
  accountManagerName: string | null;
  thresholdUnit: string | null;
  thresholdUnitName: string | null;
  thresholdValue: number | null;
  isActive: boolean;
  cycle: string;
  cycleName: string;
  alertDays: number;
  version: string;
  mayManage: boolean;
  mayChangePeople: boolean;
  options: Options | null;
  services: ServiceRules[];
}

@Injectable({ providedIn: 'root' })
export class SetupApi {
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

/** The problems of single fields, or null. */
export function fieldsOf(error: unknown): Record<string, string> | null {
  const found =
    error instanceof HttpErrorResponse
      ? (error.error as { errors?: Record<string, string[]> } | null)?.errors
      : undefined;
  return found ? Object.fromEntries(Object.entries(found).map(([k, v]) => [k, say(v[0])])) : null;
}
