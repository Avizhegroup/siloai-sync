# Retrieval gate

Before RAG chat searches the knowledge base, a decision model can judge whether the message needs it.
Greetings and thanks then skip the search. See `Decision-Making.md` for the decision service.

## Setup
1. Assign a decision model to the decision-making feature (`/ai-models`).
2. On `/retrieval-gate` (admin only) save and enable the default row, or a row for one workspace.
   A workspace row, even a disabled one, replaces the default and applies to every customer of the workspace.
   Billing stays with the customer who sends the message. With no enabled row nothing changes.

| Setting | Meaning |
|---|---|
| Skip threshold (0 to 0.5, default 0.2) | Skip only when the probability of needing knowledge is below it |
| Knowledge scope (optional, 1000 characters) | What the knowledge base covers; sent with the message |

The question and its true/false criteria are fixed in `RetrievalGateRules`, because thresholds depend on their wording.

## Behaviour
- Applies to `send`, `send-with-files` without files, and voice chat, for conversations that use RAG.
- Messages over 2000 characters or with attachments always search.
- The model receives the message, the knowledge scope and the previous exchange (`tbl_AiChatSessions.fld_LastExchange`).
- A skipped turn sends the message without the template and returns no citations. The search tool stays available.
- Fails open: no model, provider error, refusal or 5 second timeout means search. Insufficient credit still returns 402.
- The decision call is billed as `DecisionMaking` (the minimum charge applies); `price` includes it. Admin calls are not billed.

## API (admin JWT with the Admin role)
`GET/PUT admin/retrieval-gate/settings`, `DELETE admin/retrieval-gate/settings/{id}`,
`GET admin/retrieval-gate/report?workspaceId=&days=30` (totals and the latest 200 evaluations; no message text).

## Database
Migrations `20261230090000_AddRagRetrievalGate` and `20261231090000_MoveRetrievalGateToWorkspace`. No settings are seeded. Log rows are not purged automatically.
