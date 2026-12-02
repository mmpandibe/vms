import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface UserRow {
  id: string;
  userType: string;
  state: string;
  name: string | null;
  email: string | null;
  lastSignInAt: string | null;
  roles: string[];
}

export interface UserPage {
  total: number;
  page: number;
  pages: number;
  users: UserRow[];
}

export interface UserDetails {
  id: string;
  userType: string;
  state: string;
  name: string | null;
  email: string | null;
  businessUnit: string | null;
  roles: { id: string; roleCode: string; name: string; grantedAt: string }[];
  openRequests: { id: string; name: string; requestedAt: string }[];
  lastSignInAt: string | null;
  isMfaRequired: boolean;
  hasSecondStep: boolean;
}

export interface Lists {
  roles: { roleCode: string; name: string; isMfaRequired: boolean }[];
  units: { id: string; name: string }[];
}

export interface RoleRequest {
  id: string;
  role: string;
  isMfaRequired: boolean;
  requestedAt: string;
  person: string | null;
  requestedBy: string | null;
  mayDecide: boolean;
}

export interface AuditPage {
  entries: {
    entryNo: number;
    at: string;
    actorUserId: string | null;
    actor: string | null;
    action: string;
    recordType: string | null;
    recordId: string | null;
    fieldGroups: string | null;
    purpose: string | null;
    result: string;
  }[];
  more: boolean;
}

export interface AuditCheck {
  isIntact: boolean;
  entries: number;
  firstProblemAt: number | null;
}

/** People's names and emails go in the body, never in an address. */
@Injectable({ providedIn: 'root' })
export class AdminApi {
  private readonly http = inject(HttpClient);

  search(query: object): Promise<UserPage> {
    return this.post('/api/admin/users/search', query);
  }

  user(id: string): Promise<UserDetails> {
    return this.get('/api/admin/users/' + id);
  }

  lists(): Promise<Lists> {
    return this.get('/api/admin/lists');
  }

  requests(): Promise<RoleRequest[]> {
    return this.get('/api/admin/role-requests');
  }

  audit(query: object): Promise<AuditPage> {
    return this.post('/api/audit/search', query);
  }

  check(): Promise<AuditCheck> {
    return this.post('/api/audit/check', {});
  }

  post<T = unknown>(url: string, body: object = {}): Promise<T> {
    return firstValueFrom(this.http.post<T>(url, body));
  }

  delete(url: string): Promise<unknown> {
    return firstValueFrom(this.http.delete(url));
  }

  private get<T>(url: string): Promise<T> {
    return firstValueFrom(this.http.get<T>(url));
  }
}

export const stateClass = (state: string): string =>
  state === 'Active' ? 'good' : state === 'Suspended' ? 'bad' : 'warn';
