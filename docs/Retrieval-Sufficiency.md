# Retrieval sufficiency

Asks the decision model whether the retrieved chunks, together, can answer the customer's question.
It does not check or write answers.

`RAG:RetrievalSufficiency:Enabled` is also the master switch for reranking in every shared search
consumer. When disabled, neither reranking nor chat decision evaluation runs. When enabled, reranking
still requires its own assigned model and can be skipped or fall back; decision evaluation runs only in
RAG-mode chat, not standalone searches. The decision model assesses the candidate set, not individual
chunks or their scores. Instructions-only chat does neither. Requests and query DTOs cannot turn either
stage on or off; configure the switch centrally instead.

## Flow

1. Hybrid search, then reranking when eligible; if reranking is skipped or fails, keep hybrid results.
2. The resulting candidates **before the 0.3 cut-off** (at most `MaxChunks`) and the question go to the decision
   model in one `DecisionCommand`, with three questions: `verdict` (choice: sufficient / incomplete /
   irrelevant / conflicting), `conflict` (noul) and `missing` (choice of category). A conflict probability of
   0.5 or more makes the result conflicting.
3. What the agent receives:

| Result | Evidence in the message | Note to the agent |
|---|---|---|
| Sufficient | the evaluated candidates | none |
| Incomplete, conflicting | the evaluated candidates | insufficient: search once more or say what is unknown |
| Irrelevant, nothing retrieved | the normal cut-off hits | same |
| Failed, `Continue` | the normal cut-off hits | none |
| Failed, `Cautious` | the normal cut-off hits | sufficiency was not verified |

4. When the agent calls `search_knowledge_base`, it receives the pre-cut-off candidates, and these are merged
   with the earlier evidence (newest search first, no duplicates, at most `MaxChunks`). The merged set is
   evaluated once before the next model call, however many searches that round made. At
   `MaxEvaluationsPerTurn` evaluation stops and the old note is dropped.

Notes are added to the model call only; they are not saved in the conversation. Citations list the evidence in
the first message, as before.

## The 0.3 cut-off

When the feature is off there is no reranking or rerank cutoff. When on, the cutoff still applies to
the search API and tool searches without active evaluation, but it does not decide what chat evaluates.
It filters what the agent gets when the evidence is irrelevant or evaluation failed. Scores stay on
each hit as metadata; they are not sent to the decision model.

## Configuration

```json
"RAG": {
  "RetrievalSufficiency": {
    "Enabled": true,
    "RerankCandidates": 30,
    "RerankMaxPassageChars": 1000,
    "MaxChunks": 20,
    "TimeoutSeconds": 15,
    "MaxEvaluationsPerTurn": 3,
    "FailurePolicy": "Continue"
  }
}
```

The model is the one assigned to the decision-making feature on `/ai-models` (see `Decision-Making.md`).
The options default to disabled when absent; the API's checked-in configuration enables them. Reranking
also needs a model assigned to the reranking feature. For migration from root-level reranking settings,
including environment variables and secrets, see `Reranking.md`.
The wording is in `SiloAI.Agent/Contents/Instructions/Decision/retrieval-sufficiency.json` (embedded; rebuild
after editing).

## Billing and logs

Each evaluation is billed to the customer as a `DecisionMaking` usage record. It is not part of the chat
response's `price`, and its record has no conversation id. Logs carry the conversation id (or a generated one
for a new chat), chunk count, result, duration, tokens, failures and the number of additional searches. By default
they do not contain the question or chunk text. If `DecisionMaking:LogProviderErrorBody` is enabled temporarily,
the provider's error response may include that content; see `Decision-Making.md` before enabling it.

## Limitations

- The decision model returns no free text, so `Reason` and `MissingInformation` are fixed descriptions.
- Only the current question is evaluated, so a follow-up that depends on earlier turns ("and its price?") can
  be judged insufficient.
- Candidates come from the reranker's top results, or the hybrid top results when reranking is skipped or
  fails (20 for chat), not the whole retrieval pool.
