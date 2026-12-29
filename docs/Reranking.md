# Reranking of RAG search results

Vector search finds passages that are *close* to the question; it does not always put the passages that
actually *answer* it first. **Reranking** adds a second stage: a model reads the question together with
the best candidates and scores how well each one answers it, and the passages are reordered by that score.
It improves the answers of the chat (and the result of `POST api/rag/documents/search`) without changing
the documents, the index or the embedding model.

Reranking requires `RAG:RetrievalSufficiency:Enabled` and an assigned reranking model. Without either,
search retains its vector similarity and keyword ordering. The option defaults to false when absent;
the API's checked-in configuration explicitly sets it to true.

## 1. How it fits into search

```
question ─► embedding ─► vector search (top ≈ 4×K candidates)
                              │
                              ▼  blended with keyword score  (existing "hybrid" ordering)
                              │
                              ▼  best N candidates (RAG:RetrievalSufficiency:RerankCandidates, default 30)
                        native rerank API ── scores each passage 0–1 ──► reorder ─► top K ──► score ≥ 0.3
```

After a successful rerank, search discards results with a score below **0.3**; a score of exactly 0.3 is
kept. If none pass, normal search returns no hits; RAG chat can still evaluate and use the pre-cutoff
candidates. The cutoff applies to normal hits returned by the shared search service. It does not apply
when reranking is disabled, skipped or fails, in which case the original hybrid results remain. Scores are model-dependent and are not
necessarily calibrated probabilities: small provider scores, including those in the supplied example, may
cause every result to be filtered. Calibrate this cutoff against representative queries and models.

`RagSearchService` is the single core every consumer goes through, so reranking applies to all of them:
the chat (initial retrieval, search tool and context provider), `POST api/rag/documents/search`, voice chat
and the MCP `search_knowledge_base` tool. `POST api/rag/chat/send` and `POST api/rag/chat/send-with-files`
share `RagChatSendHandler`: the multipart handler validates attachments and forwards a send command, and
both use the same DocType/Key-scoped search with up to 20 results. That search reranks once when configured;
the chat handler does not rerank again. Existing instructions-only conversations do not search or rerank.
Each hit carries the native `rerankScore` (0–1) when reranking happened; `similarity` is unchanged. Non-main chat
responses include the score on citations; the chat page shows it next to similarity when present. Main chat
continues to omit citations.

## 2. Setting it up (admin)

1. Configure `OpenAI:Endpoint` with the HTTPS API base URL; the invoker appends `/rerank`. The current
   invoker does not use `RAG:RetrievalSufficiency:RerankEndpoint`. `OpenAI:ApiKey` is used by default;
   set `RAG:RetrievalSufficiency:RerankApiKey` through environment variables or a secret store for a separate key.
2. **AI Models page** → create a model of kind **«مدل بازرتبه‌بندی نتایج جستجو (Rerank)»**
   (`AiModelKind.Reranking`), with the exact native rerank model identifier supported by your Liara plan.
   A chat-completions model is not necessarily a rerank model.
3. **Assignment tab** («تخصیص مدل به مشتریان») → assign it to **«بازرتبه‌بندی نتایج جستجو»**
   (`UsageFeature.Reranking`), as the global default and/or per customer. A customer override wins.
   Restart the API after changing configuration; assignment changes need no migration or restart.

Settings in `appsettings.json` (section `RAG:RetrievalSufficiency`, all optional):

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | `false` | master switch for reranking everywhere and decision evaluation in RAG chat |
| `RerankCandidates` | `30` | how many of the best candidates are sent to the model (never fewer than `topK`, at most 100) |
| `RerankMaxPassageChars` | `1000` | passages longer than this are cut before they are sent |
| `RerankEndpoint` | empty | currently not used by the invoker; `OpenAI:Endpoint` + `/rerank` is used instead |
| `RerankApiKey` | empty | optional secret override; falls back to `OpenAI:ApiKey` |

More candidates increase provider usage and may increase cost. Do not commit provider keys to configuration files.

**Migration:** remove `RAG:RerankEnabled` and move `RAG:RerankCandidates`,
`RAG:RerankMaxPassageChars`, `RAG:RerankEndpoint`, and `RAG:RerankApiKey` under
`RAG:RetrievalSufficiency`. Set `Enabled` there explicitly. Move environment variables and secrets too
(for example, `RAG__RerankApiKey` becomes `RAG__RetrievalSufficiency__RerankApiKey`). The API rejects
old root-level keys at startup with migration guidance. Enabling this switch also enables decision
evaluation in RAG chat; assign a DecisionMaking model as described in [Retrieval sufficiency](Retrieval-Sufficiency.md).

## 3. How the model is called

`LlmRagRerankService` calls `HttpRerankInvoker` through `IRerankInvoker`. The invoker posts JSON with
`model`, `query`, `documents` and `top_n` to the configured native endpoint using bearer authentication.
The model identifier comes from the assigned model. The response must contain a `results` array with
zero-based `index` and numeric `relevance_score` between 0 and 1. Each result must identify a distinct
candidate, and the expected number of results must be present. Results are ordered by score, with ties
preserving the original order; invalid responses keep the original hybrid order. The response DTO also
captures the provider's `id`, `model`, `provider`, optional `document.text`, and usage fields including
`total_tokens`, `cost` and `total_cost_toman`. Provider-reported costs are not used to calculate customer
charges; token usage is priced by the existing pricing engine. See the
[Liara Cohere guide](https://docs.liara.ir/ai/cohere/).

## 4. It never makes a search fail

`RerankAsync` returns `null` — and the caller keeps its own order — when: reranking is switched off, no model
is assigned, the assigned model is not a reranking model, the customer cannot pay, the model call fails, or
the model's answer contains no usable score. It also skips the model when fewer than two candidates are
available. Problems are logged (warnings for a misconfiguration or model failure, errors for billing failures).
A successful rerank can still return no search hits if every score is below 0.3. The chat page distinguishes
an empty initial source list from sources without rerank scores; these messages do not report the outcome of
any later agent-initiated search.

If a score is missing after assigning a model, check the selected DocType and Key, confirm at least two
indexed chunks are available to the caller, and check the API logs for `Reranking` warnings or skipped calls.
The model must be a native rerank model of kind `Reranking`, assigned to the **Reranking** feature (a
default embedding model is separate). A customer-specific assignment takes precedence over the global
default. Verify the HTTPS rerank URL, credentials, provider plan and model identifier.

## 5. Billing

When the provider reports token usage and does not report search-unit billing, the existing token pricing
engine charges the calling customer with a `rerank:{id}` idempotency key, even if results are unusable.
An admin without a customer is not charged. Customers blocked by their credit policy do not call the model.

**Billing limitation:** some rerank providers report `search_units` or omit token usage. The current pricing
engine cannot price search units; such calls are not charged to the customer and an error is logged for manual
reconciliation. The provider may still charge the operator. Billing failures do not remove search results.

## 6. Central control

`RAG:RetrievalSufficiency:Enabled` controls reranking for all searches and decision evaluation for RAG chat.
There is no per-request override. Clients should remove the former `rerank` request field; the API ignores
it, so a previously sent `false` no longer prevents a reranking call or its associated charges when the
central setting is enabled. Instructions-only chat still does not retrieve or rerank.

## 7. Code map

| Piece | Location |
|---|---|
| Candidate pool and text truncation | `SiloAI.Application.Shared/Features/Rag/RerankRules.cs` |
| Service contract | `SiloAI.Application.Shared/Contracts/Rag/IRagRerankService.cs` |
| Service (settings, fallbacks, billing) | `SiloAI.Agent/Rag/LlmRagRerankService.cs` |
| Native HTTP model call | `SiloAI.Agent/Rag/RerankInvoker.cs`, `IRerankInvoker.cs` |
| Integration in search | `SiloAI.Agent/Rag/RagSearchService.cs` |
| Optional-feature model lookup | `IAiModelResolver.TryResolveAsync`, `AiModelResolver` |
| Model kind / feature | `AiModelKind.Reranking = 7`, `UsageFeature.Reranking = 11` |
| Admin UI | `AI Models` page (kind, note, assignment), `Chat` page (score on citations) |
| Tests | `SiloAI.Tests/RerankTests.cs` |

There is **no schema change**: model kinds and usage features are stored as plain integers, so the new
members need no migration.

## Retrieval sufficiency evaluation

When `RAG:RetrievalSufficiency:Enabled` is true, the 0.3 cut-off described in this document no longer decides
which evidence the RAG chat evaluates. See [Retrieval sufficiency](Retrieval-Sufficiency.md).
