import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface ApplicationView {
  id: string;
  key: string;
  service: string;
  state: string;
  label: string;
  since: string;
  ended: boolean;
  mayWithdraw: boolean;
  todo: ('contract' | 'bank' | 'capacity')[];
  steps: { name: string; who: string; state: 'done' | 'now' | 'later' | 'ended' }[];
  history: { changedAt: string; to: string }[];
}

export interface StatusView {
  registered: boolean;
  ndaToSign: boolean;
  ndaSigned: boolean;
  applications: ApplicationView[];
}

@Injectable({ providedIn: 'root' })
export class OnboardingApi {
  private readonly http = inject(HttpClient);

  status(): Promise<StatusView> {
    return firstValueFrom(this.http.get<StatusView>('/api/onboarding'));
  }

  withdraw(id: string): Promise<unknown> {
    return firstValueFrom(this.http.post(`/api/onboarding/${id}/withdraw`, {}));
  }

  nda(): Promise<{ text: string; name: string }> {
    return firstValueFrom(this.http.get<{ text: string; name: string }>('/api/onboarding/nda'));
  }

  sign(signature: object): Promise<unknown> {
    return firstValueFrom(this.http.post('/api/onboarding/nda', signature));
  }
}
