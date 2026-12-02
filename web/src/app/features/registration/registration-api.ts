import { HttpClient, HttpEvent } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';

export interface FieldView {
  name: string;
  section: string;
  kind: string;
  when: { field: string; values: string[] } | null;
  isRequired: boolean;
  maxLength: number;
  value: string;
  state: 'empty' | 'suggested' | 'accepted' | 'changed' | 'cleared' | 'typed';
  suggestion: { value: string; evidence: string | null; isUnsure: boolean } | null;
  options: { code: string; name: string }[] | null;
}

export interface QuestionView {
  code: string;
  questionnaire: string;
  number: number;
  text: string;
  answers: { code: string; name: string }[];
  answer: string;
}

export interface RegistrationView {
  submitted: boolean;
  shortForm: boolean;
  questions: QuestionView[];
  tax: { pan: string; aadhaar: string; gstin: string; panRequired: boolean } | null;
  photo: string | null;
  panPhoto: string | null;
  kind: string;
  country: string;
  step: string;
  version: string | null;
  resume: { fileName: string; sizeBytes: number } | null;
  aiOn: boolean;
  aiAllowed: boolean;
  reading: string | null;
  suggestionCount: number;
  fields: FieldView[];
}

@Injectable({ providedIn: 'root' })
export class RegistrationApi {
  private readonly http = inject(HttpClient);

  view(): Promise<RegistrationView> {
    return firstValueFrom(this.http.get<RegistrationView>('/api/registration'));
  }

  upload(file: File): Observable<HttpEvent<unknown>> {
    return this.http.put('/api/registration/resume', file, {
      headers: {
        'X-File-Name': encodeURIComponent(file.name),
        'Content-Type': 'application/octet-stream',
      },
      observe: 'events',
      reportProgress: true,
    });
  }

  picture(kind: string, file: File): Promise<unknown> {
    return firstValueFrom(
      this.http.put('/api/registration/pictures/' + kind, file, {
        headers: {
          'X-File-Name': encodeURIComponent(file.name),
          'Content-Type': 'application/octet-stream',
        },
      }),
    );
  }

  removePicture(kind: string): Promise<unknown> {
    return firstValueFrom(this.http.delete('/api/registration/pictures/' + kind));
  }

  tax(change: Record<string, string>): Promise<unknown> {
    return firstValueFrom(this.http.put('/api/registration/tax', change));
  }

  answer(version: string | null, answers: Record<string, string>): Promise<unknown> {
    return firstValueFrom(this.http.put('/api/registration/answers', { version, answers }));
  }

  allowReview(): Promise<unknown> {
    return firstValueFrom(this.http.put('/api/privacy/consents/ai-review', {}));
  }

  submit(version: string | null, declared: boolean): Promise<{ held: boolean }> {
    return firstValueFrom(
      this.http.post<{ held: boolean }>('/api/registration/submit', { version, declared }),
    );
  }

  remove(): Promise<unknown> {
    return firstValueFrom(this.http.delete('/api/registration/resume'));
  }

  async read(): Promise<void> {
    await firstValueFrom(this.http.put('/api/privacy/consents/ai-resume', {}));
    await firstValueFrom(this.http.post('/api/registration/reading', {}));
  }

  stop(): Promise<unknown> {
    return firstValueFrom(this.http.delete('/api/registration/reading'));
  }

  save(version: string | null, fields: { name: string; value: string }[]): Promise<unknown> {
    return firstValueFrom(this.http.put('/api/registration/fields', { version, fields }));
  }

  reviewed(version: string | null): Promise<unknown> {
    return firstValueFrom(this.http.post('/api/registration/reviewed', { version }));
  }
}
