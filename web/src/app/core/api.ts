import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

/** Calls to the server with promises. */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  get<T>(url: string): Promise<T> {
    return firstValueFrom(this.http.get<T>('/api/' + url));
  }

  post<T = unknown>(url: string, body: object = {}): Promise<T> {
    return firstValueFrom(this.http.post<T>('/api/' + url, body));
  }

  put(url: string, body: object): Promise<unknown> {
    return firstValueFrom(this.http.put('/api/' + url, body));
  }

  file(url: string, body: object): Promise<Blob> {
    return firstValueFrom(this.http.post('/api/' + url, body, { responseType: 'blob' }));
  }
}
