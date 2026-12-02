import { HttpErrorResponse, HttpEvent, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, from, switchMap, tap, throwError } from 'rxjs';
import { ProveAgain } from './prove-again';
import { Session } from './session';

export function codeOf(error: unknown): string {
  const body =
    error instanceof HttpErrorResponse ? (error.error as { code?: string } | null) : null;
  if (error instanceof HttpErrorResponse && error.status === 429) {
    return 'too-many';
  }
  return body?.code ?? 'failed';
}

/** Handles what any answer may say: token too old, signed out, or prove again who you are. */
export const answers: HttpInterceptorFn = (request, next) => {
  if (request.url.endsWith('/identity/session')) {
    return next(request);
  }
  const session = inject(Session);
  const router = inject(Router);
  const prove = inject(ProveAgain);
  const handle = (error: unknown): Observable<HttpEvent<unknown>> => {
    const code = codeOf(error);
    if (code === 'reload') {
      // The anti-forgery token was too old. Angular adds the new one to the copy.
      return from(session.load()).pipe(switchMap(() => next(request.clone())));
    }
    if (code === 'signed-out') {
      const here = router.url;
      return from(session.ended(true)).pipe(
        switchMap(() => from(router.navigate(['/sign-in'], { queryParams: { next: here } }))),
        switchMap(() => throwError(() => error)),
      );
    }
    if (code === 'prove-again') {
      return from(prove.ask()).pipe(
        switchMap((ok) => (ok ? next(request.clone()) : throwError(() => error))),
      );
    }
    return throwError(() => error);
  };
  return next(request).pipe(
    tap(() => session.used()),
    catchError((error: unknown) =>
      error instanceof HttpErrorResponse && error.error instanceof Blob
        ? from(readable(error, error.error)).pipe(switchMap(handle))
        : handle(error),
    ),
  );
};

/** A refused download comes as a file. Its problem code is inside. */
async function readable(error: HttpErrorResponse, file: Blob): Promise<HttpErrorResponse> {
  let body: unknown = null;
  try {
    body = JSON.parse(await file.text());
  } catch {
    // No problem code.
  }
  return new HttpErrorResponse({ error: body, status: error.status, url: error.url ?? undefined });
}
