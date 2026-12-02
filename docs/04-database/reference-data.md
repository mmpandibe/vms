# Reference data

Status: approved by Muthu on 30 November 2026 (Stage 3). "Placeholder" items come from tables inside `vms.docx` and wait for the real Excel lists (O-03). They carry IsPlaceholder in catalog.CodeItem.

## Services (placeholder, from Appendix 5)

| Code | Service | Capacity unit | Billing unit |
|---|---|---|---|
| CE | Copyediting | Manuscript pages or words | Manuscript pages or words |
| EP | Editorial proofreading | PDF pages | PDF pages or words |
| ATW | Alt-text writing | Images (30 to 80 a day) | Image, by complexity |
| ATR | Alt-text review | Images (50 to 120 a day) | Image, by complexity |
| GR | Graphics | Not given | Not given |
| P2W | Conversion from PDF to Word | PDF page | PDF page |
| XML | Conversion from PDF, TeX or Word to XML | PDF page | PDF page |
| MATH | Math equation re-keying and conversion | Manuscript page | Page |
| ACC | Digital accessibility | PDF page | PDF page |
| IDX | Indexing | Proof pages | Proof pages |
| IDXP | Page number filling for index entries | Proof pages | Proof pages |

Language is asked only for CE, ATW, ATR and IDX (REG-07).

## Other placeholder lists

| List | Items |
|---|---|
| Platforms | Word, TeX, PDF, Excel, PowerPoint, Illustrator, Photoshop, Adobe Acrobat or equivalent, LaTeX editor, MathType, MathJax, ePub, HTML, XML |
| Specializations | Humanities, Science, Technology, Engineering (civil, mechanical), Maths, Statistics, Calculus, Chemistry, Physics, Philosophy, Medicine, Anatomy and Physiology, Sociology, Zoology, Botany, Computer Science, Marketing and Advertising |
| Style manuals | APA, Chicago, AMA, Other (only these three are named in the document) |
| Languages | To be supplied |
| File naming | Article ID or chapter `_ed` (CE), `_pred` (EP), ISBN `_alt text` (ATW, ATR), Book ID `_Index` (IDX, IDXP); others not given |

Every service list has an "Other" item with free text, saved encrypted.

## Roles

Client, CEO, Technology Admin, BU Head, Manager, Team Leader, Project Manager, HR Team, Financial Team, Vendor. MFA and permissions follow the requirements.

## States

| Record | States |
|---|---|
| Vendor | Draft, Registered, Active, OnLeave, Suspended, Exited |
| Application | Invited, Draft, HeldForHr, NdaPending, HrReview, BuReview, AssessmentAssigned, AssessmentReview, Contracting, Onboarding, Active, NotAccepted, NotPassed, Withdrawn, Suspended, Exited |
| Job | Received, NeedsPerson, Assigned, InProgress, Submitted, InQc, Returned, ThresholdHold, Completed, Withdrawn |
| Feedback | Open, WaitingForVendor, WaitingForPm, Closed |
| Invoice | Draft, VendorConfirm, ToApprove, SentBack, Approved, FinanceApproved, Paid, Closed |
| AI suggestion | Requested, Ready, Accepted, Changed, Rejected, Failed, Expired |
| Data request | Received, IdentityCheck, Review, Approved, Running, Verifying, Closed, Refused |
| Document scan | Waiting, Clean, Blocked, Failed |
| Invitation | Sent, Accepted, Declined, Expired, Cancelled |

Moves between states are allowed only by the state machine in the module.

## Questionnaires

- **Individual security:** the 5 questions in §11.1.2.
- **Company security:** the 9 questions in §11.1.4. A "No" holds the application for HR (D-11).
- **Company ESG:** the 11 questions in §11.1.4. Answers: Yes, No, Under development or in progress; the last question uses Partially. The first three are Yes or No. ESG answers about ownership by women, minorities or veterans can be personal data for a sole owner, so access is limited to HR.

## Other lists

| List | Items |
|---|---|
| Work type | Part time, Full time |
| Priority | High, Medium, Low |
| Complexity | 1 easy, 2 medium, 3 difficult |
| Unavailable reason | Holiday, Other work, Personal, Other (no free text) |
| Feedback type | Positive, Negative, Customer negative, Subjective (not scored) |
| QC setting | None, All, Random, Every Xth |
| Allocation | Manual, Automatic; dedicated or open pool; round robin, primary/secondary, performance |
| Gender (optional) | Female, Male, Non-binary or third gender, Prefer to self-describe, Prefer not to say |
| PAN holder type | P, C, H, F, A, T, B, L, J, G |

Micro performance parameters are loaded from Appendix 7 of the document and marked for checking, because its table is uneven.
