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
| `noul` | optional object with `true` / `false` (needs instructions or criteria); the provider requires both, so a missing one is sent as `Yes` / `No` | `noul`: probability of true |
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

## Configuration

`HttpDecisionService` uses `OpenAI:Endpoint` and `OpenAI:ApiKey`, with `/decisions` appended to the endpoint.
Use an HTTPS endpoint; the code does not enforce it. The timeout is fixed at 60 seconds (the retrieval gate
cancels its own call after 5 seconds). A `DecisionMaking` configuration section is not read.

## Test page

`/decision-making` (admin only) builds questions and shows the answers. It uses the global default model.
The answer grid projects dictionary entries into reference-type rows because Telerik data binding does not support struct row models such as `KeyValuePair`.

## Database

No migration: the model kind (8) and usage feature (12) are integers in existing columns.
