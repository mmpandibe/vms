import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { Session } from '../core/session';
import { MENU } from './menu-items';
import { MenuState } from './menu-state';

@Component({
  selector: 'vms-icon-menu',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './icon-menu.html',
  styleUrl: './icon-menu.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class.rail]': '!menu.expanded()',
    '[class.no-tip]': 'tipsClosed()',
    '(document:keydown.escape)': 'tipsClosed.set(true)',
    '(mouseover)': 'tipsClosed.set(false)',
    '(focusin)': 'tipsClosed.set(false)',
  },
})
export class IconMenu {
  protected readonly menu = inject(MenuState);
  private readonly session = inject(Session);
  protected readonly groups = computed(() =>
    MENU.map((group) => ({
      label: group.label,
      // Freelancers see only what is theirs; staff also see what is still to come.
      items: group.items.filter((item) =>
        item.needs ? this.session.can(item.needs) : item.path || !this.session.isVendor(),
      ),
    })).filter((group) => group.items.length),
  );
  protected readonly tipsClosed = signal(false);
}
