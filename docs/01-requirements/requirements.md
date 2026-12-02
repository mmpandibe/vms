# VMS requirements baseline

Status: Stage 1 approved by Muthu on 30 November 2026, with automatic allocation (D-03). Date: 30 November 2026.

Sources: Muthu's instructions in the project, and `vms.docx`. References such as "§11.1" are section numbers in `vms.docx`. References such as "D-05" and "O-03" are entries in `decisions-and-open-items.md`. References such as "AI-01" are entries in `ai-use-cases.md`.

"Must" means required for the first release. "Later" means designed for, but built after it.

## 1. Purpose

The Vendor Management System (VMS) covers the full life cycle of production vendors, who are freelancers or companies: sign-up, registration, evaluation, onboarding, job allocation, file return, feedback, performance, invoicing and exit.

It must support ISO 27001, GDPR and WCAG 2.2. The document also names India's DPDP Act, the Aadhaar Act and California privacy law.

## 2. Scope

### In scope

- The modules in section 6, as a new build (D-01).
- API endpoints for external systems such as SMART, nCollab and WMS (D-02).
- AI assistance through a swappable provider connection. Real AI agents are connected later (D-05).
- A person reviews every AI result and makes the decision (D-04).

### Out of scope

- IT and administrative procurement.
- Payment gateways, banks and payment modules. Finance pays offline and records the status.
- Migration from any existing VMS.
- Escrow, paid tests, marketplace disputes and business-user KYB (D-08).
- Video and audio content.
- ISO 27001 certification itself, which applies to the organization and not to software.

## 3. Technology

| Layer | Choice |
|---|---|
| Frontend | Angular 22 |
| Backend | .NET 10, C# |
| Database | Microsoft SQL Server. SQL Server 2022 Express for development; production edition is O-12 |
| AI | External agent APIs behind an internal interface, with a fake test agent first |

## 4. Roles

The GDPR section's nine roles apply, plus the vendor acting for themselves (D-06).

| Role | Main responsibility | MFA |
|---|---|---|
| Client | Customer organization. Receives redacted profiles; no VMS login is assumed | If given portal access |
| CEO | Pipeline oversight; aggregates for demographic data | Yes |
| Technology Admin | User administration, support, integrations; personal data masked | Yes |
| BU Head | Application review, invitations, direct registration, assessment evaluation, commercial approval | Yes |
| Manager | Approval stage and oversight for own BU or team | Yes |
| Team Leader | Day-to-day coordination of allocated freelancers | Recommended |
| Project Manager (PM) | Allocation, availability, budget hours, feedback, invoice review | Recommended |
| HR Team | Vetting, KYC, NDA and contracts, rate negotiation | Yes |
| Financial Team | Bank details, payment, TDS and GST | Yes |
| Freelancer / Vendor (Self) | Own registration, assessments, jobs, invoices | Recommended |

§ "User Roles" names some roles that are not in this list (Admin, Vendor Module Product Owner, BU Users, Account Manager). The proposed mapping is D-07.

Appendices A and B hold the field and screen permissions. They apply equally to screens, API responses and exports.

## 5. Cross-cutting requirements

| ID | Requirement |
|---|---|
| GEN-01 | The software must be modular. |
| GEN-02 | Clients must reach data only through the API layer, never through the database directly. |
| GEN-03 | Data must be encrypted in transit and at rest. Bank, PAN and Aadhaar values must also be encrypted at column level. |
| GEN-04 | Every create, update, approval, login, view, download and export of Confidential or Highly Restricted data must be logged. Logs must be protected from change. |
| GEN-05 | Permissions must be enforced on the server by role, record and field. Hiding a field on the screen is not enough. |
| GEN-06 | Uploaded files must be size-limited, type-checked, malware-scanned, stored under GUID names, and served only through authorized downloads. |
| GEN-07 | Emails must use secure links. They must never contain credentials, bank details or identity documents. |
| GEN-08 | Working-day rules (such as 2-day chasers) must use a configurable calendar. |
| GEN-09 | Times must be stored in UTC and shown in the user's time zone. Dates display as DD-MMM-YYYY. |
| GEN-10 | List export must be limited to the roles in Appendix B, with emails masked and each export logged. |
| GEN-11 | Dropdown lists must be managed as master data, with an "Other" option for service information. |
| GEN-12 | Consent must record the flag, time, policy version and IP address, and must be withdrawable. |
| GEN-13 | All screens must meet the accessibility target in `compliance-checklist.md`. |

## 6. Modules

### 6.1 Sign-up and login (§ "One-Time Sign Up") - Stage 6

| ID | Requirement |
|---|---|
| SGN-01 | The user chooses company or individual and gives email, password, and country of residence or registration. A company also gives its name. |
| SGN-02 | A random verification code is sent to the email and must be entered correctly to create the account. |
| SGN-03 | Duplicate emails must be detected. The screen response stays neutral and the owner is told by email, so outsiders cannot test which emails are registered (D-13). |
| SGN-04 | IP address and time must be logged, and the privacy notice must say so. |
| SGN-05 | Later logins use the email as username. Contract signing is tied to this login for audit. |
| SGN-06 | MFA follows the role table. Codes must accept paste and autofill, with no puzzle CAPTCHA. |
| SGN-07 | Password reset, lockout, session expiry warning and re-login without losing entered data must be provided. |
| SGN-08 | The security policy must be read and accepted before sign-up completes (§11.1.5). |

### 6.2 Registration (§11) - Stages 7 and 8

| ID | Requirement |
|---|---|
| REG-01 | Three routes must be supported: ad hoc, invited and direct. |
| REG-02 | Forms differ for Indian individual, foreign individual and company. |
| REG-03 | The vendor may upload a resume or profile first. Extracted details auto-fill the form as suggestions (AI-01). |
| REG-04 | The vendor must be able to review, correct or clear every suggested value before submitting. Manual completion must always be available. |
| REG-05 | Personal fields: first, middle and last name, gender, email, alternate email, address, country, state, city, PIN code, work type, mobile with country code, date of birth. Gender and date of birth are optional (D-09). |
| REG-06 | Indian individuals give PAN, whose fourth character must match the vendor type. Aadhaar is optional and only the masked number is kept (D-09). |
| REG-07 | Service fields: services, platform or software, language specialization, area of specialization. Language applies only to copyediting, alt-text writing, alt-text review and indexing. Copyediting also asks for style manuals. |
| REG-08 | Company fields add primary and secondary contacts, address, comments, profile document and the 11-question ESG questionnaire. |
| REG-09 | The security questionnaire has 5 questions for individuals and 9 for companies. A "No" shows the document's decline message; HR confirms the decline (D-11). |
| REG-10 | Other fields: experience in years (mandatory), education, photo, additional information (optional). |
| REG-11 | Submission lists any missing mandatory fields in an accessible error summary. |
| REG-12 | Success shows the thank-you message and sends an acknowledgement email. |
| REG-13 | The NDA is signed after submission in the ad hoc route. |
| REG-14 | HR checks resume and details, then rejects or passes to the BU Head for each service. Each BU Head decides independently. |
| REG-15 | A BU Head must give a reason when rejecting. |
| REG-16 | Invited route: BU Head sends an invitation; vendor accepts or declines; HR and BU review follow; the BU Head chooses whether an assessment is needed. |
| REG-17 | Direct route: the BU Head chooses onboarding directly or asking the vendor to register, after checking with the customer. The BU Head can only accept. |
| REG-18 | Invitation tokens are hashed, single-use and expire in 7 days. |
| REG-19 | A rejected account can be reopened only by Technology Admin on recorded authorization from a BU Head or HR. |

### 6.3 Assessment and evaluation (§11.1, Appendix 7) - Stage 8

| ID | Requirement |
|---|---|
| ASM-01 | The BU Head assigns a test per service, with a due date. |
| ASM-02 | The vendor downloads test files by secure link and uploads the result. |
| ASM-03 | The BU Head passes or fails with a reason. A failure may attach an Excel list of corrections. |
| ASM-04 | Micro performance parameters are rated 1 to 5 by process and platform. |
| ASM-05 | AI may suggest an evaluation; the BU Head decides (AI-04). |
| ASM-06 | Later: alert the BU to change a test file after 5 attempts or every 3 months. |

### 6.4 Onboarding (§12, §13) - Stage 9

| ID | Requirement |
|---|---|
| ONB-01 | After acceptance, HR starts contract and rate negotiation. |
| ONB-02 | The vendor signs the MSA and SOW in the portal and gives bank and capacity details. |
| ONB-03 | Finance is notified by secure link. Bank details and contracts are not emailed as PDFs (D-10). |
| ONB-04 | Direct route: the BU Head chooses whether a contract and bank details are needed. Capacity is always entered. |
| ONB-05 | Completed vendors join the Active Roster, which shows standby, working, and on leave or unavailable. |
| ONB-06 | Bank detail changes need a verified change workflow. |
| ONB-07 | Contract access follows O-06. |

### 6.5 Customer setup and allocation (§14, §15, Appendices 4 and 5) - Stage 10

| ID | Requirement |
|---|---|
| ALC-01 | Setup is hierarchical: customer, activity (journal, book, proceedings and so on), then title. Each title has PM, complexity (1 to 3), threshold, vendor, QC and invoice settings. |
| ALC-02 | A title uses dedicated vendors or an open pool ranked by performance. |
| ALC-03 | Dedicated vendors use round robin or primary/secondary order. |
| ALC-04 | The open pool ranks by performance score within the complexity level; the next vendor is used when capacity is full. |
| ALC-05 | **Configured rules assign files automatically**, or the title is set to manual allocation. A PM can reassign any file with a reason (D-03). |
| ALC-06 | If every mapped vendor is full, the file moves to manual allocation and the PM is alerted. |
| ALC-07 | Files waiting for manual allocation trigger a chaser and escalation after 2 working days. |
| ALC-08 | QC setting per title: none, all files, random files, or every Xth file. |
| ALC-09 | Vendors are scoped to a customer and process unless a BU Head adds them elsewhere (D-12). |
| ALC-10 | Bulk allocation and bulk upload/download must be supported with per-file validation results. |
| ALC-11 | Upload naming rules, capacity yardsticks and billing units are configured per service (Appendix 5). |
| ALC-12 | AI may explain or suggest a vendor. It never assigns: an AI suggestion needs a PM to confirm it (AI-05). Automatic assignment uses rules only. |

### 6.6 File return (§16 to §18) - Stage 11

| ID | Requirement |
|---|---|
| RET-01 | The vendor is emailed, downloads files, works, and uploads the result, which is validated. |
| RET-02 | A vendor may reject a file. Rules assign the next vendor, or the file moves to manual allocation and alerts PM, BU Head and vendor PM. |
| RET-03 | Files go to QC according to the title's setting. |
| RET-04 | If a threshold such as word count is exceeded, the vendor gives a reason and the PM is alerted. The file cannot be invoiced until the PM approves. |
| RET-05 | The PM may withdraw a file with a reason, either permanently (no chasers) or for manual reallocation. |
| RET-06 | Completed files are reported to the external system through an API event. |

### 6.7 Feedback (§19) - Stage 12

| ID | Requirement |
|---|---|
| FBK-01 | After submission, a PM enters feedback; the vendor is notified and replies; the loop continues until the PM closes it. |
| FBK-02 | Feedback is positive, negative, customer negative, or subjective (not scored). |
| FBK-03 | Staff notes about a vendor are kept separately and disclosed on an access request. |
| FBK-04 | AI may classify or draft feedback; the PM confirms (AI-06). |

### 6.8 KPIs (§20, §21) - Stage 12

| ID | Requirement |
|---|---|
| KPI-01 | Vendor measures: files worked, files sampled and percentage, availability, TAT, negative, customer negative and positive feedback. |
| KPI-02 | The total score is TAT % + positive % - negative % - customer negative %, as the document defines it. The formula can leave the 0-100 range (O-07). |
| KPI-03 | Scores are kept per complexity level and are configurable per customer. |
| KPI-04 | Stakeholder measures: average days for HR screening, BU assessment, test review, contract closing, feedback closing, and total onboarding. |
| KPI-05 | AI may summarize performance or suggest micro ratings; a person confirms (AI-07). |
| KPI-06 | Vendors must be able to see and contest their own rating result. |

### 6.9 Invoicing (§22) - Stage 13

| ID | Requirement |
|---|---|
| INV-01 | VMS lists completed files for PM review with an alert 1 day before the due date. |
| INV-02 | A person must approve each invoice. If the date passes, VMS escalates and does not approve automatically (D-14). |
| INV-03 | The workflow covers page count update, generation, vendor approval, rejection and re-approval, payment and closure. |
| INV-04 | Finance approves, pays offline and marks the invoice "Paid". |
| INV-05 | Finance receives a status report of open items. |

### 6.10 Help, reports and dashboards - Stage 13

| ID | Requirement |
|---|---|
| HLP-01 | Vendors can send HR queries and technical or general queries. |
| HLP-02 | Default dashboards and reports are provided for each role. |
| HLP-03 | Later: custom dashboards. |
| HLP-04 | A daily allocation summary for copyediting is emailed before 9 AM IST. |

### 6.11 Privacy, deletion and exit (§ "Data deletion and exit") - Stage 14

| ID | Requirement |
|---|---|
| PRV-01 | A user can request access, correction, deletion or exit, and gets an acknowledgement with a tracking link. |
| PRV-02 | Steps: verify identity, classify data, reconcile finance, delete or anonymize, schedule backup purge, notify third parties, confirm. |
| PRV-03 | Deletion must remove database rows and files, not only set a flag, except where law requires retention. |
| PRV-04 | Retention periods are configurable and need DPO approval (O-05). |
| PRV-05 | The ten deletion KPIs in §6.3 of that section are reported. |
| PRV-06 | Deletion approval is separate from deletion verification. |

### 6.12 External integration (§32, §33, § "API Integration") - Stages 10 to 13

| ID | Requirement |
|---|---|
| INT-01 | Versioned, authenticated JSON endpoints must receive jobs and allocation signals and return status. |
| INT-02 | Job metadata accepted: journal or book ID, article or chapter ID, complexity, service, page count and files. |
| INT-03 | Every request and response must be logged with success, failure or error, with personal data masked. |
| INT-04 | Requests must be idempotent. |
| INT-05 | Pre-editing: an external system allocates and work is done in VDI. VMS records the file, notifies the freelancer, receives completion and updates invoicing. |
| INT-06 | A pre-editing allocation made by a Team Leader in the external system is recorded as is; VMS does not allocate it again. |
| INT-07 | A test stub must stand in for the real systems until their specifications are supplied (O-04). |

## 7. Vendor status labels (Appendix 1)

New, Test Queue, BU Review, Test Follow-up, Evaluation Queue, Certified Pool, Onboarding, Active Roster, Invited List. "Status Board" is a view across stages, not a status.

Proposed extra statuses that the workflows need: Declined, Rejected, Withdrawn, Suspended, Exited.

## 8. Notifications

Text comes from the named section, corrected for damaged spelling and changed to secure links where needed.

| ID | Notification | Recipient | Source |
|---|---|---|---|
| N-01 | Verification code | Vendor | Sign-up |
| N-02 | Registration acknowledgement | Vendor, HR | 11.1.7 |
| N-03 | Review chaser, 2 working days | HR | 11.1.8 |
| N-04 | New prospect | BU Head | 11.1.9 |
| N-05 | New prospect chaser, once | BU Head | 11.1.10 |
| N-06 | Application rejected | Vendor | 11.1.11 |
| N-07 | Assessment assigned (11.1.13 is a duplicate) | Vendor | 11.1.12 |
| N-08 | Assessment overdue | Vendor | 11.1.14 |
| N-09 | Submitted assessment chaser | BU Head | 11.1.15 |
| N-10 | Assessment failed | Vendor | 11.1.16 |
| N-11 | Assessment passed | Vendor | 11.1.17 |
| N-12 | Start contract and rate negotiation | HR | 11.1.18 |
| N-13 | Negotiation chaser | HR | 11.1.19 |
| N-14 | Invitation | Vendor | 11.3.1 |
| N-15 | Invitation accepted | Vendor | 11.3.2 |
| N-16 | Create account | Vendor | 11.3.3 |
| N-17 | Invitation declined | Vendor | 11.3.4 |
| N-18 | Questionnaire request | Customer | 11.4.1 |
| N-19 | Onboarding steps | Vendor | 12.1.1 |
| N-20 | Onboarding chaser | Vendor | 12.1.2 |
| N-21 | Contract and bank details ready | Finance | 12.1.3 |
| N-22 | Assignment available | Vendor | 14.1.1 |
| N-23 | Manual allocation needed | PM | 14.1.2 |
| N-24 | Manual allocation escalation | Account Manager | 14.1.3 |
| N-25 | Manual allocation, vendors full | PM | 14.1.4 |
| N-26 | Vendors full escalation | Account Manager | 14.1.5 |
| N-27 | Threshold exceeded | PM | 17.1.1 |
| N-28 | Assignment submitted | Vendor | 18.1.1 |
| N-29 | Assignment withdrawn | Vendor | 18.1.2 |
| N-30 | Feedback available | Vendor | §19 |
| N-31 | Invoice ready for review | PM | 22.1.1 |
| N-32 | Invoice ready for approval | Finance | 22.2.1 |
| N-33 | Payment status to be updated | Finance | 22.2.2 |
| N-34 | Daily allocation summary | Copyediting team | Appendix 7 |
| N-35 | Deletion request received | Requester | Data deletion |
| N-36 | Withdrawn: not needed with automatic allocation | - | D-03 |

## Appendix A. Field access

Copied from `vms.docx`. F full, E edit, V view, M masked, A aggregate, R reset only, N none. D-09 and O-06 override rows VM-005, VM-006, VM-008, VM-024, VM-038 and VM-040 where they differ.

| ID | Data item | Client | CEO | Tech Admin | BU Head | Manager | TL | PM | HR | Finance | Self | Rule |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| VM-001 | Name | V | V | V | V | V | V | V | F | V | E | Client: allocated resources only |
| VM-002 | Email ID / Alternate Email ID | N | V | M | V | V | V | V | F | V | E | Tech Admin: masked (a***@domain); full only via logged support ticket |
| VM-003 | Mobile No. / Country Code | N | M | N | V | V | V | V | F | V | E | CEO: last 4 digits |
| VM-004 | Address, City, State, Pincode, Country | N | M | N | M | N | N | N | F | V | E | CEO / BU Head: city and country only |
| VM-005 | Date of Birth | N | N | N | N | N | N | N | V | N | E | Others: age-verified flag only |
| VM-006 | Gender / Prefer to self-describe | N | A | N | N | N | N | N | V | N | E | CEO: aggregate counts only |
| VM-007 | Profile photo | N | V | N | V | V | V | V | V | N | E | |
| VM-008 | Aadhaar Number | N | N | N | N | N | N | N | M | N | E | XXXX-XXXX-1234 everywhere; full value never shown after submission |
| VM-009 | Aadhaar front / back photo | N | N | N | N | N | N | N | V | N | E | HR: at HR Review stage only; every view logged |
| VM-010 | PAN Number | N | N | N | N | N | N | N | M | V | E | HR: XXXXX1234X |
| VM-011 | PAN photo | N | N | N | N | N | N | N | V | V | E | |
| VM-012 | GSTIN | N | N | N | N | N | N | N | V | V | E | |
| VM-013 | Company name / website / vendor type | V | V | V | V | V | V | V | F | V | E | |
| VM-014 | Company contact persons (name, email, mobile) | N | V | M | V | V | V | V | F | V | E | Tech Admin: masked email and mobile |
| VM-015 | Microsoft Teams ID | N | N | V | V | V | V | V | V | N | E | |
| VM-016 | Resume file | M | V | N | V | V | V | V | F | N | E | Client: redacted profile, no contact details, address or DOB |
| VM-017 | Company profile document | M | V | N | V | V | V | V | F | N | E | Client: redacted profile |
| VM-018 | Services, platform, languages, specialisation, skills, experience | V | V | V | V | V | V | V | F | N | E | |
| VM-019 | Availability dates | N | N | N | V | V | V | E | V | N | E | |
| VM-020 | Unavailability reason | N | N | N | N | N | N | N | V | N | E | Others see Available / Unavailable only |
| VM-021 | Additional information | N | V | N | V | V | V | V | V | N | E | |
| VM-022 | Internal reviewer notes | N | N | N | V | V | N | N | E | N | N | Disclosed to the data subject on an access request |
| VM-023 | Bank details | N | N | N | N | N | N | N | N | E | E | Last 4 digits on screens; full value only in the Finance payment file |
| VM-024 | Signed NDA document | N | V | N | V | N | N | N | F | N | V | |
| VM-025 | Signature image | N | N | N | N | N | N | N | V | N | V | |
| VM-026 | Commercial terms (pay rate, budget hours, payment term) | N | V | N | E | V | N | V | V | V | V | PM: may edit budget hours only |
| VM-027 | Approval decisions and reasons | N | V | N | E | E | N | V | E | N | M | Self: status only; each role edits its own stage |
| VM-028 | Approver and audit identifiers | N | V | V | V | V | N | N | V | N | N | Read-only for all |
| VM-029 | Registration metadata | N | V | V | V | V | N | N | F | N | V | |
| VM-030 | Invitee details | N | A | M | E | N | N | N | F | N | N | Tech Admin: masked email |
| VM-031 | Inviter details | N | V | V | V | N | N | N | V | N | N | |
| VM-032 | Invitation token | N | N | R | N | N | N | N | N | N | N | Never displayed |
| VM-033 | Direct registration | N | A | M | E | N | N | N | F | N | N | Tech Admin: masked email |
| VM-034 | Service-wise approval | N | V | N | E | E | N | V | E | N | M | Self: status only |
| VM-035 | Assessment test files | N | N | N | V | V | V | V | V | N | E | |
| VM-036 | Assessment result and rating | N | A | N | E | V | V | V | V | N | M | Self: result status only |
| VM-037 | Staff user identity | N | V | F | V | V | V | V | V | N | V | BU Head / Manager / TL / PM: own team only |
| VM-038 | Password and security answer | N | N | R | N | N | N | N | N | N | E | Never displayed to anyone |
| VM-039 | Staff gender, DOB | N | N | N | N | N | N | N | V | N | E | |
| VM-040 | Staff blood group | N | N | N | N | N | N | N | V | N | E | Recommend removing the column |
| VM-041 | Staff phone, work phone, photo | N | V | V | V | V | V | V | V | N | E | |
| VM-042 | Staff address | N | N | N | N | N | N | N | V | N | E | |
| VM-043 | Login security data | N | N | V | N | N | N | N | N | N | N | |

## Appendix B. Screen access

Copied from `vms.docx`. UI-16 to UI-18 are proposed there. Columns a role sees are still limited by Appendix A.

| ID | Screen | Fields | Client | CEO | Tech Admin | BU Head | Manager | TL | PM | HR | Finance | Self | Export |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| UI-01 | Registration – Individual › Personal Info | Name, gender, DOB, email, alternate email, address, country, state, city, pincode, work type, mobile; India: Aadhaar, PAN and their photos | N | N | N | N | N | N | N | E | N | E | N/A |
| UI-02 | Registration › Service Info | Services, working platform, language and area of specialisation | N | N | N | N | N | N | N | E | N | E | N/A |
| UI-03 | Registration › Security Questionnaire | Vendor Data Protection Declaration, acknowledgement checkbox | N | N | N | N | N | N | N | V | N | E | N/A |
| UI-04 | Registration › Upload Resume / Upload Profile | Photo, resume or company profile, years of experience, additional information | N | N | N | N | N | N | N | E | N | E | N/A |
| UI-05 | Registration › NDA | Contract preview (name, address), signature by draw, type or upload | N | N | N | N | N | N | N | V | N | E | Self: own signed NDA |
| UI-06 | Registration – Company › Company Info | Company name, website, address, primary and secondary contacts, company PAN | N | N | N | N | N | N | N | E | N | E | N/A |
| UI-07 | Freelancer Inbox › Onboarding timeline | Service, stages 1–10, stage message | N | N | N | N | N | N | N | N | N | V | N/A |
| UI-08 | Freelancer › Assessment | ID, file name, assessment, assigned date, due date, status | N | N | N | N | N | N | N | N | N | E | Self: own records |
| UI-09 | HR › New (onboarding queue tabs) | Name, email, register date, vendor type, status, services, view / download | N | V | N | V | N | N | N | F | N | N | HR Team, logged |
| UI-10 | Talent Hub › Summary | Name, email, register date, freelancer type, services, status, view / download | N | V | N | V | V | V | V | F | N | N | HR Team, BU Head, logged |
| UI-11 | Invite Vendor | Name, email, register date, vendor type, status, services | N | N | N | E | N | N | N | F | N | N | HR Team, BU Head, logged |
| UI-12 | Assessment Evaluation | Name, email, service, result status | N | N | N | E | V | V | V | V | N | N | BU Head, logged |
| UI-13 | Direct Registration | Email, service, vendor type, onboard status | N | N | N | E | N | N | N | F | N | N | BU Head, HR Team, logged |
| UI-14 | Freelancer profile – View (eye icon) | Full registration profile, filtered by field-level codes | N | V | N | V | V | V | V | F | V | N | N/A |
| UI-15 | Freelancer profile – Download icon | Profile, resume, documents | N | N | N | V | V | N | N | V | N | N | Logged; no ID images or bank data |
| UI-16 | User Management (proposed) | Login ID, name, email, role, department, status | N | N | F | N | N | N | N | V | N | N | No |
| UI-17 | Finance – bank and payment (proposed) | Payee, address, PAN, GSTIN, bank details, pay rate, payment term | N | N | N | N | N | N | N | N | E | N | Payment file only |
| UI-18 | Client resource profile (proposed) | Name, services, skills, experience, languages, redacted CV | V | N | N | V | N | N | V | V | N | N | No |
