# AI architecture

Status: approved by Muthu on 30 November 2026 (Stage 2). Real AI agents are connected later (D-05). Rules AIR-01 to AIR-13 are in `../01-requirements/ai-use-cases.md`.

## 1. Flow

```mermaid
sequenceDiagram
  participant U as Person
  participant V as VMS module
  participant A as Assistant module
  participant R as Redaction
  participant P as AI agent
  U->>V: Ask for a suggestion
  V->>A: Purpose and allowed fields
  A->>A: Check purpose, notice and consent
  A->>R: Text
  R-->>A: Redacted text
  A->>P: Fixed instructions and data
  P-->>A: Structured answer
  A->>A: Check format and limits
  A-->>V: Suggestion, encrypted
  V-->>U: Labelled suggestion
  U->>V: Accept, change or clear
  V->>V: Save the person's decision
```

## 2. Agent connection

Modules see one interface and never a provider.

```csharp
public interface IAgentClient
{
    Task<AgentResult> RunAsync(AgentRequest request, CancellationToken ct);
}

public sealed record AgentRequest(
    string Purpose,          // "AI-01" to "AI-11"
    string PromptVersion,
    JsonDocument Input,      // only fields on the purpose's allow list
    JsonDocument OutputSchema);
```

Agents: `FakeAgentClient` now; provider clients later. The choice is configuration per purpose. A provider cannot be switched on outside development until the gate in section 7 is recorded as passed.

## 3. Fake agent

Returns fixed, synthetic answers for sample files, including slow, failed, empty, low-confidence and badly formatted answers, so every screen state can be tested. It makes no network call.

## 4. Data sent

Each purpose has an allow list of fields in code, reviewed like any other change. A field not on the list cannot be sent.

Never sent as fields: Aadhaar, PAN, GSTIN, bank details, passwords, tokens, signatures, identity images, gender, birth date. Ranking and rating purposes use a temporary pseudonym instead of the vendor's ID or name.

For resumes (AI-01):

1. Scan, then extract text on the server.
2. Redact patterns for ID, tax, bank and card numbers, birth dates and gender lines.
3. Names, contact details, qualifications and experience remain, because the form needs them.
4. Redaction can miss items. The notice and the provider agreement must cover this.

The provider must not keep or train on the data.

## 5. Untrusted content

Resumes, test files and messages are data. Instructions and data are kept apart, the agent has no tools and cannot act, and the answer must match the schema. Length, lists and dates are checked. Links and markup are shown as plain text.

## 6. Human review

A suggestion has states: Requested, Ready, Accepted, Changed, Rejected, Failed, Expired. Nothing outside the Assistant module changes until a person decides, and the server enforces this. Deciders are the people listed for each purpose in `ai-use-cases.md`.

Automatic allocation does not use AI. KPI figures do not use AI.

Suggestions are encrypted. Raw answers are deleted after submission or 30 days (O-05). The call log keeps purpose, model and prompt version, field names, time, cost, result, reviewer and decision, without content.

## 7. Gate before real personal data

- Provider, region and data processing agreement chosen (O-01).
- DPIA and legal review, including GDPR Article 22 and the EU AI Act (O-02).
- No training and limited retention confirmed in the contract.
- Privacy notice names the provider.
- Quality test on synthetic resumes, and bias test for AI-03 to AI-05 and AI-07.
- Person responsible for monitoring named.

## 8. When AI is unavailable

Time limit 60 seconds, two retries, then "AI is not available, please continue manually". Each purpose can be switched off separately. Every process works without it (AIR-11).

## 9. Purposes and stages

| Purpose | Module that uses it | Stage |
|---|---|---|
| AI-01 Resume to form | Vendors | 7 |
| AI-02 Applicant summary, AI-03 skill match, AI-04 assessment | Onboarding | 8 |
| AI-05 Allocation suggestion for manual cases | Work | 10 |
| AI-06 Feedback help, AI-10 sensitive text warning | Feedback | 12 |
| AI-07 KPI summary and ratings | Performance | 12 |
| AI-08 Invoice check | Billing | 13 |
| AI-09 Help assistant | Support | 13 |
| AI-11 Deletion support | Privacy | 14 |

AI-10 checks local rules first and sends text out only if a provider is approved for it.
As built in Stage 12A, AI-10 uses local rules only: they warn the writer, and a text they mark is never sent to AI-06.
AI-06 and AI-07 need the separate permission `ai-work` of the vendor. AI-07 gets figures only.
AI-08 gets amounts, units and the rate of an invoice, without names, and runs for the organization like AI-05.
AI-09 gets the question of the signed-in person and the public help texts; a question with sensitive words is not sent.
