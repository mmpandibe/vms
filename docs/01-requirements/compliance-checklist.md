# Compliance checklist

Status: Stage 1 approved by Muthu on 30 November 2026, with automatic allocation (D-03). This maps obligations to requirements. It does not show that anything is compliant yet: evidence is added as each stage is built.

"Software" means VMS implements it. "Organization" means it needs your policies, people or contracts. "Both" means VMS supports it and the organization operates it.

## 1. ISO 27001 controls

These are the 64 controls selected in `vms.docx` §17. People controls (6.x), physical controls (7.x) and some 5.x and 8.x controls are not in that selection. Your ISO 27001 team must justify the exclusions in its Statement of Applicability.

### Organizational

| Control | Subject | Responsibility | VMS contribution |
|---|---|---|---|
| 5.1 | Policies | Both | Policy acceptance with version (SGN-08, GEN-12) |
| 5.2 | Roles and responsibilities | Both | Role model (requirements section 4) |
| 5.3 | Segregation of duties | Both | Separate approve and execute rights (PRV-06, INV-02) |
| 5.4 | Management responsibilities | Organization | - |
| 5.5 | Contact with authorities | Organization | - |
| 5.7 | Threat intelligence | Organization | Dependency alerts |
| 5.8 | Security in project management | Both | Security review at every stage |
| 5.9 | Asset inventory | Both | Data inventory (Appendix A) |
| 5.10 | Acceptable use | Organization | Policy display |
| 5.12 | Classification | Both | Classification per field |
| 5.13 | Labelling | Both | Labels on exports |
| 5.14 | Information transfer | Both | GEN-07, INT-01 |
| 5.15 | Access control | Software | GEN-05, Appendices A and B |
| 5.16 | Identity management | Both | Account lifecycle and statuses |
| 5.17 | Authentication information | Software | SGN-06, SGN-07 |
| 5.18 | Access rights | Both | Access review report |
| 5.19 | Supplier relationships | Organization | AI provider gate (AIR-12) |
| 5.20 | Supplier agreements (printed as "5.2" in the document) | Organization | - |
| 5.21 | ICT supply chain | Both | Dependency scanning and locked versions |
| 5.22 | Supplier monitoring | Organization | API and AI call logs |
| 5.23 | Cloud services | Both | O-08 |
| 5.24 | Incident planning | Organization | - |
| 5.25 | Event assessment | Both | Security event log |
| 5.26 | Incident response | Both | Account suspension, evidence export |
| 5.27 | Learning from incidents | Organization | - |
| 5.28 | Evidence collection | Both | Protected audit log (GEN-04) |
| 5.29 | Security during disruption | Both | AIR-11 manual fallback |
| 5.30 | Continuity readiness | Both | Backup and restore tests |
| 5.31 | Legal requirements | Organization | O-02 |
| 5.32 | Intellectual property | Both | Restricted file access |
| 5.33 | Protection of records | Both | Retention and audit |
| 5.34 | Privacy and PII | Both | Section 2 below |
| 5.35 | Independent review | Organization | - |
| 5.37 | Operating procedures | Both | Runbooks in Stage 15 |

### Technological

| Control | Subject | Responsibility | VMS contribution |
|---|---|---|---|
| 8.2 | Privileged access | Both | MFA and logging for privileged roles |
| 8.3 | Access restriction | Software | GEN-05 |
| 8.4 | Source code access | Organization | Git repository; branch protection on the host |
| 8.5 | Secure authentication | Software | SGN-06, SGN-07 |
| 8.6 | Capacity | Both | Health metrics |
| 8.7 | Malware | Both | GEN-06 |
| 8.8 | Vulnerabilities | Both | Scans in the build |
| 8.9 | Configuration | Both | Versioned configuration, no secrets in code |
| 8.10 | Deletion | Software | PRV-02, PRV-03 |
| 8.11 | Masking | Software | Appendix A |
| 8.12 | Leakage prevention | Both | GEN-10 |
| 8.13 | Backup | Both | Encrypted backups (O-08, O-12) |
| 8.15 | Logging | Software | GEN-04 |
| 8.16 | Monitoring | Both | Security event alerts |
| 8.17 | Clock synchronization | Both | UTC times (GEN-09) |
| 8.18 | Privileged utilities | Organization | - |
| 8.19 | Software installation | Organization | Release package |
| 8.20 | Network security | Organization | TLS |
| 8.21 | Network services | Organization | - |
| 8.22 | Network segregation | Organization | Separable web, API and database tiers |
| 8.24 | Cryptography | Both | GEN-03 and key management |
| 8.25 | Secure development | Both | Stage approvals and reviews |
| 8.26 | Application security requirements | Software | This baseline |
| 8.27 | Secure architecture | Software | Stage 2 |
| 8.28 | Secure coding | Both | Static analysis |
| 8.29 | Security testing | Both | Stage 15; penetration test by a third party |
| 8.31 | Environment separation | Both | Separate configuration per environment |
| 8.32 | Change management | Both | Git history and release notes |
| 8.33 | Test information | Both | Synthetic data only |
| 8.34 | Audit testing | Organization | - |

## 2. GDPR and DPDP

| Obligation | Where it is met | Responsibility |
|---|---|---|
| Lawful basis and notice (Art. 5, 6, 13; DPDP 5, 6) | GEN-12; notice names AI and client recipients | Both |
| Data minimization | D-09; blood group and security questions not built | Software |
| Special category data (Art. 9) | Optional gender; AI-10 and fixed list for unavailability | Both |
| Access and correction (Art. 15, 16) | PRV-01 | Both |
| Erasure (Art. 17) | PRV-02, PRV-03 | Both |
| Restriction, portability, objection (Art. 18, 20, 21) | PRV-01, extended to these request types | Both |
| Automated decisions (Art. 22) | AIR-01, D-04, KPI-06, PM reassignment (ALC-05); legal review O-02 includes rule-based automatic allocation by score (D-03) | Both |
| Privacy by design (Art. 25) | GEN-05, GEN-06, AIR-05 | Software |
| Processor contracts (Art. 28) | AIR-12 | Organization |
| Records of processing (Art. 30) | Data inventory, AI call log | Both |
| Security (Art. 32) | GEN-03 to GEN-07 | Both |
| Breach notification (Art. 33, 34) | Event log and breach record; 72-hour process | Both |
| DPIA (Art. 35) | O-02 | Organization |
| International transfers (Chapter V) | O-02, O-08 | Organization |
| Storage limitation | PRV-04, O-05 | Both |
| Aadhaar Act | D-09, O-09 | Both |
| California deletion and access rights | PRV-01 | Both |

Status of the document's 17 findings: F-01 and F-10 (D-09), F-02 (D-09), F-03 (GEN-12), F-04 (GEN-10), F-05 (GEN-03, ONB-06), F-06 (SGN-07; salted adaptive hashing), F-07 (PRV-03), F-08 (AI-10, fixed list), F-09 (D-09), F-11 (GEN-04), F-12 (REG-18; CC/BCC limited to company domains), F-13 (O-02), F-14 (GEN-06), F-15 (notice and Appendix A), F-16 (O-05), F-17 (synthetic data only). All are planned; none is built.

## 3. WCAG 2.2

Target: Level A and AA (55 criteria), as Muthu decided on 30 November 2026 (D-19).

### A and AA

| Guideline | Criteria |
|---|---|
| Text alternatives | 1.1.1 |
| Time-based media | 1.2.1 to 1.2.5 (not applicable while there is no media) |
| Adaptable | 1.3.1 to 1.3.5 |
| Distinguishable | 1.4.1 to 1.4.5, 1.4.10 to 1.4.13 |
| Keyboard | 2.1.1, 2.1.2, 2.1.4 |
| Enough time | 2.2.1, 2.2.2 |
| Seizures | 2.3.1 |
| Navigable | 2.4.1 to 2.4.7, 2.4.11 |
| Input | 2.5.1 to 2.5.4, 2.5.7, 2.5.8 |
| Readable | 3.1.1, 3.1.2 |
| Predictable | 3.2.1 to 3.2.4, 3.2.6 |
| Input assistance | 3.3.1 to 3.3.4, 3.3.7, 3.3.8 |
| Compatible | 4.1.2, 4.1.3 |

### AAA criteria from the document (not a target)

The document plans these 25. They are kept for reference only:

1.3.6, 1.4.6, 1.4.8, 1.4.9, 2.1.3, 2.2.3, 2.2.4, 2.2.5, 2.2.6, 2.3.2, 2.3.3, 2.4.8, 2.4.9, 2.4.10, 2.4.12, 2.4.13, 2.5.5, 2.5.6, 3.1.3, 3.1.4, 3.1.5, 3.2.5, 3.3.5, 3.3.6, 3.3.9.

Main design effects at AA: 4.5:1 text contrast (3:1 for large text and control borders), 24 by 24 pixel targets, reflow at 320 pixels, text resizable to 200%, full keyboard use, visible focus, no repeated entry of the same data, error suggestions, review before legal or financial submissions, and login that allows paste and password managers.

Verification: automated checks in the build, plus manual keyboard, zoom and screen reader testing. Automated checks alone cannot establish conformance.
