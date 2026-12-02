export interface MenuItem {
  readonly label: string;
  readonly icon: string;
  /** Left out until the page is built. */
  readonly path?: string;
  /** The right a person needs to see it. */
  readonly needs?: string;
}

export interface MenuGroup {
  readonly label: string;
  readonly items: readonly MenuItem[];
}

export const MENU: readonly MenuGroup[] = [
  {
    label: 'Work',
    items: [
      { label: 'Start', icon: 'M3 11l9-8 9 8v10H3z', path: '/' },
      {
        label: 'Registration',
        icon: 'M5 3h14v18H5zM8 8h8M8 12h8M8 16h5',
        path: '/registration',
        needs: 'registration.self',
      },
      {
        label: 'Onboarding status',
        icon: 'M4 12h4l2-6 4 12 2-6h4',
        path: '/onboarding',
        needs: 'registration.self',
      },
      {
        label: 'Applications',
        icon: 'M12 12a4 4 0 100-8 4 4 0 000 8zM4 21c0-5 16-5 16 0',
        path: '/applications',
        needs: 'applications.read',
      },
      {
        label: 'Invitations',
        icon: 'M3 6h18v12H3zM3 7l9 6 9-6',
        path: '/invitations',
        needs: 'invitations.send',
      },
      {
        label: 'Active roster',
        icon: 'M4 5h16v14H4zM4 10h16M9 10v9',
        path: '/roster',
        needs: 'roster.read',
      },
      {
        label: 'Contracts and bank details',
        icon: 'M3 10l9-6 9 6zM5 10v8M10 10v8M14 10v8M19 10v8M3 20h18',
        path: '/finance',
        needs: 'contracts.read',
      },
      {
        label: 'Contracts',
        icon: 'M6 3h9l4 4v14H6zM9 11h6M9 17c2-3 3 2 6-1',
        path: '/contracts',
        needs: 'registration.self',
      },
      {
        label: 'Bank details',
        icon: 'M3 10l9-6 9 6zM5 10v8M10 10v8M14 10v8M19 10v8M3 20h18',
        path: '/bank',
        needs: 'registration.self',
      },
      {
        label: 'Capacity and absences',
        icon: 'M4 6h16v14H4zM4 10h16M8 3v4M16 3v4',
        path: '/capacity',
        needs: 'registration.self',
      },
      {
        label: 'Jobs and allocation',
        icon: 'M4 5h7v14H4zM13 5h7v8h-7z',
        path: '/jobs',
        needs: 'jobs.read',
      },
      {
        label: 'My work',
        icon: 'M4 5h7v14H4zM13 5h7v8h-7z',
        path: '/assignments',
        needs: 'registration.self',
      },
      {
        label: 'Assessments',
        icon: 'M6 3h12v18H6zM9 8h6M9 12h6M9 16l2 2 4-4',
        path: '/assessments',
        needs: 'registration.self',
      },
      { label: 'Feedback', icon: 'M4 5h16v11H9l-5 4z', path: '/feedback', needs: 'feedback.read' },
      {
        label: 'My feedback',
        icon: 'M4 5h16v11H9l-5 4z',
        path: '/my-feedback',
        needs: 'registration.self',
      },
      {
        label: 'Invoices',
        icon: 'M6 3h12v18l-3-2-3 2-3-2-3 2zM9 8h6',
        path: '/invoices',
        needs: 'invoices.read',
      },
      {
        label: 'My invoices',
        icon: 'M6 3h12v18l-3-2-3 2-3-2-3 2zM9 8h6',
        path: '/my-invoices',
        needs: 'registration.self',
      },
      {
        label: 'My help requests',
        icon: 'M12 21a9 9 0 100-18 9 9 0 000 18zM9 9c0-4 6-4 6 0 0 2-3 2-3 5M12 17v1',
        path: '/my-help',
        needs: 'registration.self',
      },
      {
        label: 'Help requests',
        icon: 'M12 21a9 9 0 100-18 9 9 0 000 18zM9 9c0-4 6-4 6 0 0 2-3 2-3 5M12 17v1',
        path: '/help/requests',
        needs: 'support.read',
      },
      { label: 'Help', icon: 'M4 5h7v15H4zM13 5h7v15h-7zM11 8h2', path: '/help' },
    ],
  },
  {
    label: 'Insights',
    items: [
      {
        label: 'Performance',
        icon: 'M4 20V10M10 20V4M16 20v-8M22 20H2',
        path: '/performance',
        needs: 'performance.read',
      },
      {
        label: 'My performance',
        icon: 'M4 20V10M10 20V4M16 20v-8M22 20H2',
        path: '/my-performance',
        needs: 'registration.self',
      },
      {
        label: 'Onboarding measures',
        icon: 'M12 21a9 9 0 100-18 9 9 0 000 18zM12 7v5l4 2',
        path: '/measures',
        needs: 'measures.read',
      },
      {
        label: 'Reports',
        icon: 'M6 3h9l4 4v14H6zM9 12h6M9 16h6',
        path: '/reports',
        needs: 'reports.read',
      },
    ],
  },
  {
    label: 'Admin',
    items: [
      {
        label: 'Customers',
        icon: 'M4 21V4h9v17M13 9h7v12M7 8h3M7 12h3',
        path: '/customers',
        needs: 'setup.read',
      },
      {
        label: 'Users and roles',
        icon: 'M9 11a4 4 0 100-8 4 4 0 000 8zM2 21c0-6 14-6 14 0M17 8v6M14 11h6',
        path: '/admin/users',
        needs: 'users.read',
      },
      {
        label: 'Role requests',
        icon: 'M5 4h14v16H5zM8 12l3 3 5-6',
        path: '/admin/requests',
        needs: 'roles.approve',
      },
      {
        label: 'Test files',
        icon: 'M6 3h9l4 4v14H6zM9 13l2 2 4-5',
        path: '/admin/tests',
        needs: 'tests.manage',
      },
      {
        label: 'Services and units',
        icon: 'M4 6h7v5H4zM13 13h7v5h-7zM7 11v5h6',
        path: '/admin/services',
        needs: 'services.map',
      },
      {
        label: 'Reopen applications',
        icon: 'M4 12a8 8 0 108-8M4 4v5h5',
        path: '/admin/reopen',
        needs: 'applications.reopen',
      },
      {
        label: 'Lists and holidays',
        icon: 'M8 6h12M8 12h12M8 18h12M4 6h1M4 12h1M4 18h1',
        path: '/admin/lists',
        needs: 'lists.manage',
      },
      {
        label: 'Connected systems',
        icon: 'M4 8h6v8H4zM14 8h6v8h-6zM10 12h4',
        path: '/admin/systems',
        needs: 'integration.manage',
      },
      {
        label: 'Audit log',
        icon: 'M12 8v5l3 2M12 21a9 9 0 100-18 9 9 0 000 18z',
        path: '/admin/audit',
        needs: 'audit.read',
      },
      {
        label: 'Privacy requests',
        icon: 'M12 3l8 3v6c0 5-4 8-8 9-4-1-8-4-8-9V6z',
        path: '/privacy/requests',
        needs: 'privacy.read',
      },
    ],
  },
];
