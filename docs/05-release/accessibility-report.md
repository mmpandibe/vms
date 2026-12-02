# Accessibility conformance report, WCAG 2.2 AA

Status: Stage 15, 2 December 2026. Target: WCAG 2.2 level AA (decided by Muthu). This report says how each criterion was checked. **A test with real screen readers by people who use them is still open**; it is needed before VMS can claim conformance.

## 1. How it was tested

| Method | What |
|---|---|
| axe-core (AA rules) in every browser test | Every screen state the tests reach, at 320, 768 and 1366 pixels wide |
| Menu walk | Every menu page for the vendor, Technology Admin, HR, CEO, BU Head and Project Manager, at three widths (`every page of the menu meets WCAG 2.2 AA`) |
| Own checks in the tests | Targets at least 24 by 24 pixels, no horizontal scrolling at 320 pixels, unique ids, focus moved to the right place after every action and error |
| Contrast script | All colour pairs of the design, lowest text pair 5.16 to 1 |
| Keyboard tests | Skip link, menu, tooltips, dialogs and Escape, Enter on forms |
| Not done | Screen readers (NVDA, JAWS, VoiceOver), speech input, high-contrast mode in Windows, 400 % zoom by a person |

## 2. Criteria

A = checked automatically in tests, R = checked by me in code and screenshots, P = needs a person.

| Criterion | Level | How | Notes |
|---|---|---|---|
| 1.1.1 Non-text content | A | A, R | Icons are hidden from screen readers and have text labels |
| 1.2.x Media | A, AA | - | No audio or video |
| 1.3.1 Info and relationships | A | A, R | Headings, tables with headers, fieldsets with legends, labels |
| 1.3.2 Meaningful sequence | A | R | Order of the code is the order on screen |
| 1.3.3 Sensory characteristics | A | R | Instructions never rely on colour or position |
| 1.3.4 Orientation | AA | A | Works upright and sideways |
| 1.3.5 Identify input purpose | AA | R | autocomplete on personal fields |
| 1.4.1 Use of colour | A | R | Status tags have words |
| 1.4.3 Contrast (minimum) | AA | A | Contrast script and axe |
| 1.4.4 Resize text | AA | A, P | Reflow tested; 200 % zoom by a person open |
| 1.4.5 Images of text | AA | R | None |
| 1.4.10 Reflow | AA | A | 320 pixels without horizontal scrolling; wide tables scroll in their own region |
| 1.4.11 Non-text contrast | AA | A, R | Borders of fields and focus ring |
| 1.4.12 Text spacing | AA | R | No fixed heights on text |
| 1.4.13 Content on hover or focus | AA | A | Menu tooltips can be closed with Escape |
| 2.1.1 Keyboard | A | A | All actions in the tests are done by keyboard or click on real buttons and links |
| 2.1.2 No keyboard trap | A | A | Dialogs return focus |
| 2.1.4 Character key shortcuts | A | - | None |
| 2.2.1 Timing adjustable | A | R, P | Sign-out after 30 idle minutes warns first and can be extended |
| 2.2.2 Pause, stop, hide | A | R | Nothing moves; reduced motion is respected |
| 2.3.1 Three flashes | A | R | None |
| 2.4.1 Bypass blocks | A | A | Skip link |
| 2.4.2 Page titled | A | A | Each page has its own title |
| 2.4.3 Focus order | A | A | Focus moves to headings and the first error |
| 2.4.4 Link purpose | A | R | Hidden text names the record, such as "Correct alt-1" |
| 2.4.5 Multiple ways | AA | R | Menu, start page and links between records |
| 2.4.6 Headings and labels | AA | R | |
| 2.4.7 Focus visible | AA | A, R | A visible ring on every control |
| 2.4.11 Focus not obscured (minimum) | AA | R | No sticky bars over content |
| 2.5.1 Pointer gestures | A | R | None |
| 2.5.2 Pointer cancellation | A | R | Standard buttons |
| 2.5.3 Label in name | A | A | Visible text starts the accessible name |
| 2.5.4 Motion actuation | A | - | None |
| 2.5.7 Dragging movements | AA | R | The drawn signature can also be typed |
| 2.5.8 Target size (minimum) | AA | A | At least 24 by 24 pixels, tested |
| 3.1.1 Language of page | A | A | |
| 3.1.2 Language of parts | AA | - | One language |
| 3.2.1, 3.2.2 On focus, on input | A | R | Nothing changes without a button |
| 3.2.3, 3.2.4 Consistent navigation and identification | AA | R | One menu and one layout |
| 3.2.6 Consistent help | A | R | Help is in the same place of the menu on every page |
| 3.3.1 Error identification | A | A | Errors are named and focused |
| 3.3.2 Labels or instructions | A | A, R | Required fields marked, hints connected |
| 3.3.3 Error suggestion | AA | R | Messages say what to enter |
| 3.3.4 Error prevention (legal, financial, data) | AA | R | Confirmation before deletion, sending, payment and approvals |
| 3.3.7 Redundant entry | A | R | The resume fills the form; earlier answers are kept |
| 3.3.8 Accessible authentication (minimum) | AA | R | Paste and password managers allowed, passkeys, no puzzle |
| 4.1.2 Name, role, value | A | A | |
| 4.1.3 Status messages | AA | A, R | Status and alert regions |

## 3. To do before a conformance claim

1. Tests with NVDA and JAWS on Windows and VoiceOver on a phone, by people who use them.
2. 200 % and 400 % zoom and Windows high-contrast mode, checked by a person.
3. A published accessibility statement with a contact for problems.
