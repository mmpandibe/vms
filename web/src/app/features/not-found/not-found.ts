import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'vms-not-found',
  imports: [RouterLink],
  template: `
    <h1>Page not found</h1>
    <p>The address may be wrong, or the page may have moved.</p>
    <p><a routerLink="/">Go to the start page</a></p>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotFound {}
