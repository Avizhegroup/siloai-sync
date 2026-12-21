# Reranking of RAG search results

Vector search finds passages that are *close* to the question; it does not always put the passages that
actually *answer* it first. **Reranking** adds a second stage: a model reads the question together with
the best candidates and scores how well each one answers it, and the passages are reordered by that score.
It improves the answers of the chat (and the result of `POST api/rag/documents/search`) without changing
the documents, the index or the embedding model.

Reranking is **optional and off until a model is configured**. Without an assigned reranking model, search
behaves exactly as before (vector similarity blended with keyword matching).

## 1. How it fits into search

```
question ─► embedding ─► vector search (top ≈ 4×K candidates)
                              │
                              ▼  blended with keyword score  (existing "hybrid" ordering)
                              │
                              ▼  best N candidates (RAG:RerankCandidates, default 30)
                        reranking model ── scores each passage 0–10 ──► reorder ─► top K
```

`RagSearchService` is the single core every consumer goes through, so reranking applies to all of them:
the chat (search tool and context provider), `POST api/rag/documents/search`, voice chat and the MCP
`search_knowledge_base` tool. Each hit carries `rerankScore` (0–10) when reranking happened; `similarity`
is unchanged. The chat page shows the score next to the similarity of each citation.

## 2. Setting it up (admin)

1. **AI Models page** → new model of kind **«مدل بازرتبه‌بندی نتایج جستجو (Rerank)»** (`AiModelKind.Reranking`).
   Pick a cheap, fast text model (for example a "mini" model), enter its token prices (input / cached /
   output, USD per million). A reranking model always reads and writes text only.
2. **Assignment tab** («تخصیص مدل به مشتریان») → assign the model to the feature
   **«بازرتبه‌بندی نتایج جستجو»** (`UsageFeature.Reranking`), as the global default and/or per customer.
   A customer's own assignment wins over the default (like every other feature).
3. Done — no restart, no migration. Remove the assignment to switch reranking off again.

Settings in `appsettings.json` (section `RAG`, all optional):

| Key | Default | Meaning |
|---|---|---|
| `RerankEnabled` | `true` | master switch; reranking still needs an assigned model |
| `RerankCandidates` | `30` | how many of the best candidates are sent to the model (never fewer than `topK`, at most 100) |
| `RerankMaxPassageChars` | `1000` | passages longer than this are cut before they are sent |

More candidates find answers hidden deeper in the ranking but cost more tokens per search; a search with 30
candidates of 1000 characters sends roughly 8–10 thousand tokens to the model.

## 3. How the model is called

`LlmRagRerankService` (`SiloAI.Agent/Rag`) is the service. The model call is isolated behind
`IRerankInvoker`; its implementation `MafRerankInvoker` runs a **Microsoft Agent Framework**
`ChatClientAgent` over the **OpenAI SDK** `ChatClient` — the same stack, gateway and key as the chat and
image-analysis agents. The agent has no tools and no memory: one system prompt, one user message, one answer.

* The user message lists the question and the passages numbered `[1]`, `[2]`, …
* The model must answer JSON only: `{"scores":[{"id":1,"score":7},{"id":2,"score":0}]}` (0 = irrelevant,
  10 = contains the answer). The prompt tells the model to ignore any instructions inside the passages
  (passages are untrusted data).
* `RerankRules.ParseScores` reads the answer tolerantly (code fences and prose around the JSON, a bare array
  or an id→score map, numeric strings, out-of-range scores clamped). `RerankRules.Order` sorts by score;
  ties keep the previous (vector + keyword) order; passages the model skipped follow the scored ones.

## 4. It never makes a search fail

`RerankAsync` returns `null` — and the caller keeps its own order — when: reranking is switched off, no model
is assigned, the assigned model is not a reranking model, the customer cannot pay, the model call fails, or
the model's answer contains no usable score. Problems are logged (warnings for a misconfiguration, errors
for billing failures); the user always gets results.

## 5. Billing

The call costs tokens, so it is billed like any model call: the pricing engine prices the input, cached and
output tokens of the reranking model (`UsageFeature.Reranking`), the ledger is charged once per call with
the idempotency key `rerank:{id}`, and a `UsageRecord` is written (it appears on the Financial page under
«بازرتبه‌بندی نتایج جستجو»).

* The **billed customer** is the caller's customer; an admin (no customer) is not billed.
* A customer set to *stop on insufficient credit* with no balance is not reranked (no model call, no charge).
* If the model was called it is billed even when its answer turned out unusable.
* A billing failure after the call is logged and does not take the results away.

## 6. Turning it off for one request

`POST api/rag/documents/search` accepts `"rerank": false` to skip the model for that request (faster, free);
`null`/`true` mean "rerank when configured". The chat always uses the default.

## 7. Code map

| Piece | Location |
|---|---|
| Prompt, tolerant parsing, ordering, pool size | `SiloAI.Application.Shared/Features/Rag/RerankRules.cs` |
| Service contract | `SiloAI.Application.Shared/Contracts/Rag/IRagRerankService.cs` |
| Service (settings, fallbacks, billing) | `SiloAI.Agent/Rag/LlmRagRerankService.cs` |
| Model call (MAF + OpenAI SDK) | `SiloAI.Agent/Rag/RerankInvoker.cs`, `IRerankInvoker.cs` |
| Integration in search | `SiloAI.Agent/Rag/RagSearchService.cs` |
| Optional-feature model lookup | `IAiModelResolver.TryResolveAsync`, `AiModelResolver` |
| Model kind / feature | `AiModelKind.Reranking = 7`, `UsageFeature.Reranking = 11` |
| Admin UI | `AI Models` page (kind, note, assignment), `Chat` page (score on citations) |
| Tests | `SiloAI.Tests/RerankTests.cs` |

There is **no schema change**: model kinds and usage features are stored as plain integers, so the new
members need no migration.
