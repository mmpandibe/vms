# Decisions and open items

Status: Stage 1 approved by Muthu on 30 November 2026, with automatic allocation (D-03).

## Decided by Muthu (30 November 2026)

| ID | Decision |
|---|---|
| D-01 | New build. It does not replace nVMS and no data is migrated. |
| D-02 | VMS provides endpoints for external systems. |
| D-03 | Allocation is automatic by configured rules. This replaced an earlier answer, the same day, that a person confirms every allocation. |
| D-04 | A person reviews AI results and makes the decision. |
| D-05 | Real AI programs come later. Claude's reading: screens, review steps and a swappable connection with a fake agent are built now. Muthu has not objected to or confirmed this reading. |
| D-06 | The stricter privacy rule wins in a conflict. The nine GDPR-section roles apply, plus freelancer/vendor. |
| D-21 | UI design approved on 30 November 2026: light green and navy, compact ticket-tracking layout, icon menu, onboarding flow diagram. Files in `docs/02-ui-design`. |
| D-22 | All PII is encrypted in the database. |

Also stated by Muthu: Angular 22, .NET 10 C#, MS SQL, and approval at every stage and before files are created. Resume auto-fill moves from the document's Phase 2 to Stage 7.

## Proposed by Claude, approved with Stage 1

| ID | Conflict or gap in `vms.docx` | Proposed resolution |
|---|---|---|
| D-07 | Roles outside the nine | Admin becomes Technology Admin without "master rights", because the GDPR section masks personal data for it. BU Users become BU Head, Manager, Team Leader or PM. Account Manager becomes Manager. Vendor Module Product Owner becomes Manager plus a configuration permission. |
| D-08 | Escrow, KYB, paid tests and disputes appear in the security controls | Out of scope: they describe a marketplace, and payment integration is excluded elsewhere. The general control still applies. |
| D-09 | Aadhaar and gender mandatory in the form; the GDPR section says otherwise (F-01, F-09, F-10) | Aadhaar optional and kept masked only; gender and date of birth optional, with an 18+ confirmation. Staff blood group and security questions are not built. |
| D-10 | Bank details and contracts emailed as PDFs; credentials in emails; "unlimited" uploads | Secure links only, no credentials, and upload limits (proposed 10 MB resume, 2 MB photo, configurable job files). |
| D-11 | A "No" security answer rejects automatically | Show the document's message and hold the application; HR confirms the decline. This follows the rule that people decide rejections. |
| D-12 | Vendors are customer-specific, yet a later section allows a freelancer across publishers | Scoped by default; a BU Head may add a vendor to another customer. |
| D-13 | Sign-up says whether an email is registered | Neutral screen message, with an email to the account owner. |
| D-14 | Unreviewed invoices are generated and sent automatically | Escalate, and never approve without a person. |
| D-15 | PAN typed as Number, Aadhaar as Alphanumeric; date format contradicts its example | PAN is 10 alphanumeric characters, Aadhaar 12 digits, and dates display as DD-MMM-YYYY. |
| D-16 | The overdue assessment chaser (11.1.14) is addressed to the BU Head but written to the vendor; 11.1.12 and 11.1.13 are the same; 11.1.15 refers to the wrong stage | Send 11.1.14 to the vendor, keep one of the duplicates, and correct the wording of 11.1.15. |
| D-17 | City is optional, yet part of a mandatory address | City optional for individuals; street, country and PIN code mandatory. |
| D-18 | §15 allows only automatic allocation | Kept as the document says, with PM reassignment added (D-03). |
| D-19 | WCAG level: the document lists 25 AAA criteria | Muthu decided on 30 November 2026 that WCAG 2.2 Level AA is enough. The AAA criteria are not a target. This replaces the approved Stage 1 text. |
| D-20 | Pre-editing files are already allocated by a Team Leader in SMART | Record that allocation as is; VMS does not allocate the file again. |

## Open items

| ID | Question | Needed by | Default until answered |
|---|---|---|---|
| O-01 | Which AI provider and region? | Before real data | Fake agent, synthetic data |
| O-02 | Legal review: DPIA, GDPR Art. 22 (including automatic allocation by performance score), EU AI Act, transfers from outside India | Before real data | No real data used |
| O-03 | Excel lists (services, platforms, style manuals), NDA, MSA, SOW, security policy, contract screenshots, GDPR companion workbook | Stage 3 | Placeholder data marked as such |
| O-04 | SMART, nCollab and WMS specifications | Stage 10 | Test stub |
| O-05 | Retention periods and DPO approval | Stage 3 | Document's proposals, configurable |
| O-06 | Contract access: Appendix 2 says HR and Finance only; the matrix gives CEO and BU Head the NDA and Finance none | Stage 3 | MSA/SOW: HR and Finance. NDA: HR only. Vendor sees own copies |
| O-07 | The total KPI score can run from -200 to 200, though it is described as "out of 100" | Stage 12 | Keep the formula, limit the result to 0-100, show the parts |
| O-08 | Hosting provider and region, backups, email service | Stage 2 | Local development only |
| O-09 | PAN and Aadhaar background verification service; legality of Aadhaar checks | Stage 8 | PAN format check only; no Aadhaar check |
| O-10 | Staff sign-in: company SSO (such as Microsoft Entra) or VMS accounts? | Stage 2 | VMS accounts with MFA |
| O-11 | E-signature method and its legal standing | Stage 9 | Built-in draw/type signature with audit record |
| O-12 | Production SQL Server edition | Stage 2 | Express for development |
| O-13 | A clean copy of `vms.docx`: letters are missing in much of its first part | Stage 3 | Claude's reading of the damaged text |
| O-14 | Other languages in the interface? | Stage 4 | English only |
| O-15 | Expected users, vendors and files per month | Stage 2 | Small to medium load |
| O-16 | Company's legal name for notices and emails | Stage 6 | "The company" |
