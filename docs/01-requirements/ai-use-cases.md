# AI use cases

Status: Stage 1 approved by Muthu on 30 November 2026, with automatic allocation (D-03).

## Rules for every AI use

| ID | Rule |
|---|---|
| AIR-01 | AI only suggests. A named person accepts, changes or rejects each result before it has any effect (D-04). |
| AIR-02 | Real AI agents are connected later. Until then a fake agent returns synthetic results through the same interface (D-05). |
| AIR-03 | The provider must be swappable by configuration, without changes to the modules. |
| AIR-04 | The backend sends data to AI. The browser never holds provider keys or calls the provider. |
| AIR-05 | Aadhaar, PAN, GSTIN, bank details, passwords, tokens, signatures, identity images, gender and date of birth must not be sent as data fields, and must not be inputs to ranking or rating. |
| AIR-06 | A resume is free text and may contain those values anyway. It must pass malware scanning, text extraction and automatic redaction first. Redaction can miss items, so the provider agreement and the notice must cover this residual risk. |
| AIR-07 | The vendor must be told before upload that AI is used, and may skip it and complete the form manually with no disadvantage. |
| AIR-08 | Uploaded text is data. Instructions found inside a resume or file must not be followed. Output must match a fixed schema and is validated. |
| AIR-09 | Each call records purpose, model and prompt version, fields sent (not their contents), result, reviewer, decision and time. |
| AIR-10 | AI results are labelled as suggestions, with confidence or evidence where the agent supplies it. |
| AIR-11 | If AI is unavailable, every workflow must still work manually. |
| AIR-12 | No provider may be used with real personal data before a signed data processing agreement, a chosen region, no training on our data, and a DPIA (O-01, O-02). |
| AIR-13 | Ranking, rating and evaluation uses (AI-03 to AI-05, AI-07) need a legal check under GDPR Article 22 and the EU AI Act, plus a bias test, before real use. |

## Use cases

| ID | Use | Input sent | Output | Person who decides | Stage |
|---|---|---|---|---|---|
| AI-01 | Resume to registration form | Redacted resume text | Suggested name, contact, qualifications, experience, subjects, skills, languages, summary | Vendor reviews each field and submits | 7 |
| AI-02 | Applicant summary | Professional details from the submitted form | Short summary of experience and services | HR and BU Head | 8 |
| AI-03 | Service and skill matching | Skills, services, experience | Suggested services and gaps | BU Head | 8 |
| AI-04 | Assessment evaluation | Test file, submitted file, parameters; no name | Suggested 1 to 5 ratings and errors found | BU Head | 8 |
| AI-05 | Allocation suggestion | Vendor ID (pseudonym), skills, capacity, score, job details | Ranked vendors with reasons | PM confirms any AI suggestion; rule-based assignment does not use AI | 10 |
| AI-06 | Feedback help | Feedback text with names removed | Suggested type, theme, draft wording | PM | 12 |
| AI-07 | KPI summary and micro rating | Calculated KPI values, pseudonym | Plain-language summary and suggested ratings | PM or BU Head; vendor may contest | 12 |
| AI-08 | Invoice anomaly check | Amounts, units, rates, pseudonym; no bank data | Items worth checking | PM and Finance | 13 |
| AI-09 | Help assistant | The user's question and public help content | Suggested answer and link | User; staff handle escalation | 13 |
| AI-10 | Sensitive free-text detection | Free text being saved, checked by local rules first | Warning that the text may contain sensitive data | Author edits the text | 12 |
| AI-11 | Deletion support | Data category names, not values | Suggested classification and guidance | Privacy reviewer | 14 |

The KPI figures themselves are calculated by fixed formulas, not by AI.

## Resume flow (AI-01)

1. The vendor signs in, reads the AI notice, and uploads a resume or chooses manual entry.
2. VMS scans the file, extracts text and redacts restricted values.
3. The agent (fake at first) returns values in the agreed schema.
4. VMS validates them and fills the form, marking each value as suggested.
5. The vendor reviews, edits or clears values. Unreviewed mandatory values block submission.
6. VMS stores the submitted values and which suggestions were changed. The raw AI response is deleted after submission or 30 days, whichever is first (proposed, O-05).

Aadhaar, PAN, bank details, gender and date of birth are always typed by the vendor and are never auto-filled.
