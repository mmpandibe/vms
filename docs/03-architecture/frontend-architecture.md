# Frontend architecture

Status: approved by Muthu on 30 November 2026 (Stage 2). The approved design is in `../02-ui-design/`.

## 1. Structure

```text
web\src\app
  core\        session, API client, error handling, permissions, time
  shell\       icon menu, top search, page frame
  ui\          shared components
  features\
    auth\  registration\  onboarding\  applications\  work\
    feedback\  performance\  invoices\  privacy\  admin\  help\
web\src\styles
  tokens.css   colours, sizes and spacing from the approved design
```

Angular 22 with standalone components, signals for state, typed forms and lazy-loaded features. The API client is generated from OpenAPI. Angular CDK supplies focus handling and overlays. No large component library, so the approved look is kept.

## 2. Design tokens

Taken from the approved `vms.css`: light green backgrounds, navy actions, amber AI notes, red for overdue, green for done, frosted panels, 13 px base text in rem, 30 px controls, 44 px on touch screens. The contrast of every token pair is checked by a test against AA.

Panels turn solid for reduced transparency and higher contrast. Motion respects the reduced-motion setting.

## 3. Shared components

| Component | From the mockup |
|---|---|
| Icon menu | Collapsed icons with tooltips, expanded text, remembered |
| Queue | Filters, list and board, paging |
| Detail panel | Fields, actions, activity |
| Status chip, priority | Always with text |
| Onboarding flow diagram | Ordered list with step details, horizontal or vertical |
| AI suggestion note | Label, source, accept, change, clear |
| Form field | Label, hint, error beside it |
| Error summary | Focused, links to fields |
| File upload | Progress, stop, scan result |
| Data table | Real table that becomes cards on phones |
| Score bars | Numbers as text, pattern as well as colour |
| Confirm step | Review before important actions |

The diagram and the actions shown come from the server's state machine, so the screen and the rules cannot disagree.

## 4. Screens and routes

| Route | Mockup |
|---|---|
| `/sign-in`, `/sign-up` | index, signup |
| `/registration/resume`, `/registration/review` | resume, review |
| `/my-work` | vendor-home |
| `/onboarding` | onboarding |
| `/applications`, `/applications/:key` | applications, application-review |
| `/allocation` | allocation |
| `/feedback` | feedback |
| `/invoices` | invoices |
| `/performance/:key` | performance |

Screens not yet designed (assessments, reports, customers and jobs, users and roles, audit log, privacy requests, help, security questions, NDA signing, bank details) follow these patterns and are shown to Muthu for approval in their stage.

## 5. Security in the browser

- No PII or tokens in local storage, session storage or addresses. Only display preferences are stored.
- Sensitive values arrive masked and are revealed by a logged request.
- Server permissions decide; hiding a button is only for convenience.
- Content security policy without inline scripts; fonts and libraries are served from VMS, not from other sites.
- Cached answers are cleared at sign-out.

## 6. Accessibility: WCAG 2.2 AA (D-19, GEN-13)

| Check | When |
|---|---|
| Lint rules for templates | Every build |
| axe on every screen and state | Every build |
| Keyboard path tests | Every build, per feature |
| 320 px width, 200% text, text spacing | Every build, per screen |
| NVDA with Firefox or Chrome, high contrast | Manually, per stage |

Automatic checks find only part of the problems, so a feature is not finished until the manual check is recorded. Page titles, focus after navigation, live messages and session warnings are part of the shell.

## 7. Tests

Vitest for units, Playwright for end-to-end and accessibility, synthetic data only. Each role has an end-to-end test that checks which fields it can and cannot see.

## 8. Language and time

English only for now (O-14), with text kept ready for translation. Dates show as DD-MMM-YYYY in the user's time zone (GEN-09).
