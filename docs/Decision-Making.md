# Decision making

A decision model reads a `state` and typed questions and returns a typed answer with probabilities for each.

## Setup (admin panel, `/ai-models`)

1. Create a model of kind **Decision** with the provider identifier (for example `openai/gpt-6-luna-decisions`)
   and its token prices.
2. On the assignment tab, assign it to the decision-making feature: a global default and/or per customer.
   A decision model can only serve this feature, and this feature only accepts a decision model.

## API

`POST api/decisions` — admin JWT or customer API key.

```json
{
  "state": "text, object or array",
  "questions": {
    "is_philosophical": { "type": "noul", "instructions": "...", "criteria": { "true": "...", "false": "..." } },
    "complexity": { "type": "choice", "instructions": "...", "criteria": { "low": "...", "high": "..." } },
    "urgency": { "type": "score", "instructions": "...", "criteria": ["lowest", "middle", "highest"] }
  },
  "requestId": "optional GUID"
}
```

The response holds `model`, `answers` (keyed like the questions), `tokenUsage` and `price` (null when not billed).
A question the provider declines comes back with `"type": "refusal"`.

| Type | Criteria | Answer fields |
|---|---|---|
| `noul` | optional object with `true` / `false` (needs instructions or criteria) | `noul`: probability of true |
| `choice` | object of 2–255 keys | `choice`, `confidence`, `probabilities` |
| `score` | array of 2–10 levels, lowest first | `score`, `confidence`, `probabilities` |

Limits applied by SiloAI: 50 questions, question ids up to 100 characters, 200,000 characters of content, 1 MB body.

Errors: `400` invalid request, `402` no credit, `422` no model assigned or invalid provider answer,
`502` provider failure or timeout. The platform's invalid-content (SQL injection) filter also applies to this route.

## Using it from code

Send `DecisionCommand` through MediatR (validation, credit check, model resolution and billing included).
`IDecisionService` is the bare provider call, with no billing.

## Billing

Usage feature `DecisionMaking`, priced per token from the model entry. Admin calls are not billed.
Credit is checked before the call. Reported usage is billed even if the answers turn out invalid, because
the provider has already charged for it. If the provider reports no usage, an error is logged and the call
is not billed. `requestId` deduplicates the charge of an identical request from the same customer; the
provider is still called again.

## Configuration (optional)

```json
"DecisionMaking": { "Endpoint": "", "ApiKey": "", "TimeoutSeconds": 60, "LogProviderErrorBody": false }
```

Empty values use `OpenAI:Endpoint` and `OpenAI:ApiKey`. The endpoint must be HTTPS; `/decisions` is appended.

For a provider HTTP error such as 400, temporarily set `DecisionMaking:LogProviderErrorBody` to `true`
(or `DecisionMaking__LogProviderErrorBody=true` as an environment variable) and inspect warning logs.
Only the first 4096 characters are logged. Provider responses can contain customer data or secrets: restrict
access to the logs, sanitize before sharing, and turn the setting off after diagnosis. The API response remains
generic. Verify the assigned model identifier and endpoint belong to the same provider service. A 400 can have
multiple causes; use the provider's error body rather than assuming a request format issue.

## Test page

`/decision-making` (admin only) builds questions and shows the answers. It uses the global default model.

## Database

No migration: the model kind (8) and usage feature (12) are integers in existing columns.
