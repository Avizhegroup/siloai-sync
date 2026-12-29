# RAG Search and Retrieval-Augmented Generation Mechanism

This document describes the implemented RAG pipeline in SiloAI for both developers and operators. It covers document indexing, SQL Server vector storage, search-time scope filtering, hybrid ranking, reranking, retrieval sufficiency evaluation, prompt construction, final LLM generation, conversation persistence, attachment handling, and billing.

Related documents:

- [`RAG-Chat-Guide.md`](RAG-Chat-Guide.md) — public HTTP API integration guide.
- [`Reranking.md`](Reranking.md) — reranking configuration and troubleshooting.
- [`Retrieval-Sufficiency.md`](Retrieval-Sufficiency.md) — retrieval sufficiency summary and settings.
- [`Decision-Making.md`](Decision-Making.md) — the decision-model service and `api/decisions`.
- [`AGENTS.md`](../AGENTS.md) — repository-wide coding-agent conventions.
- [`DESIGN.md`](../DESIGN.md) — admin UI design system.

## 1. Pipeline overview

```mermaid
flowchart LR
    U[User query or uploaded document] --> A{Operation}
    A -->|Upload or rebuild| I[Extract text]
    I --> C[Chunk text]
    C --> E[Generate embedding vectors]
    E --> V[(SQL Server VECTOR column)]

    A -->|Chat or document search| Q[Resolve caller scope]
    Q --> QE[Embed the user query]
    QE --> VS[Filtered vector search]
    VS --> H[Hybrid vector + keyword ranking]
    H --> RR[Optional reranking model]
    RR --> SE{"RAG chat with sufficiency evaluation on?"}
    SE -->|No| K[Top-K passages]
    SE -->|Yes| DM[Decision model judges the candidates together]
    DM --> K
    K --> P[Instructions + chunks + question]
    P --> LLM[Support-chat / RAG chat model]
    LLM --> O[Answer, citations, usage]
```

There are two independently important pipelines:

1. **Indexing:** documents become chunks and vectors.
2. **Querying:** a question becomes a query vector, retrieves passages, may be reranked, may be checked for sufficiency (RAG chat only), and is sent to the final chat model.

The main implementation files are:

| Responsibility | Implementation |
|---|---|
| Text extraction | `SiloAI.Agent/Rag/TextExtractionDispatcher.cs` |
| Chunking | `SiloAI.Agent/Rag/TextChunkingService.cs` |
| Embeddings | `SiloAI.Agent/Rag/OpenAIEmbeddingService.cs` |
| Indexing and rebuild | `SiloAI.Agent/Rag/RagIndexingService.cs` |
| Search and hybrid ranking | `SiloAI.Agent/Rag/RagSearchService.cs` |
| Reranking service | `SiloAI.Agent/Rag/LlmRagRerankService.cs` |
| Native rerank HTTP call | `SiloAI.Agent/Rag/RerankInvoker.cs` |
| Sufficiency evaluation | `SiloAI.Agent/Rag/Sufficiency/*` |
| Decision-model call and billing | `SiloAI.Application.Api/Features/DecisionMaking/DecisionCommandHandler.cs` |
| Final chat generation | `SiloAI.Application.Api/Features/RagChat/Commands/Send/RagChatSendHandler.cs` |
| Agent/session/model loop | `SiloAI.Agent/Chat/ChatAgentService.cs` |
| Scope rules | `SiloAI.Application.Shared/Features/RelatedAccounts/RelatedAccountRules.cs` |

## 2. Data model and ownership

RAG data is stored in these principal tables:

| Table | Purpose |
|---|---|
| `tbl_RagDocuments` | Original file metadata, owner workspace, optional related account, DocType, Key, processing status and chunk count |
| `tbl_RagDocumentChunks` | Chunk text, chunk position, token estimate, document/workspace/related-account scope, and SQL Server `VECTOR` embedding |
| `tbl_RagInstructions` | Workspace or customer-specific instructions selected for a chat |
| `tbl_AiChatSessions` | Server-side serialized agent session, owner, mode and turn index |
| `tbl_UsageRecords` | Usage and billing history for chat, embedding, reranking and decision-making calls |
| `tbl_LedgerAccounts` / ledger transactions | Customer credit and append-only financial movements |

### 2.1 Workspace and related-account scope

```mermaid
flowchart TD
    C[Authenticated caller] --> R{Customer resolved?}
    R -->|API key| CK[Customer from key]
    R -->|Admin| AK[Customer chosen by X-Customer-Id]
    R -->|No customer| NC[No workspace]

    CK --> RA{X-Related-Account-Id?}
    AK --> RA
    RA -->|Yes| RI[Resolve or create related account]
    RA -->|No| SH[Shared account scope]

    RI --> WS[Workspace from customer]
    SH --> WS
    WS --> FI[Filter documents and chunks]
    NC --> EMPTY[Searchable scope is empty]
```

A caller never chooses its customer with a request body or API-key request field. API keys resolve to their linked customer on the server. An admin may choose a customer with `X-Customer-Id`.

The scope rules are:

- A document belongs to one workspace.
- A document may belong to one related account; `null` means shared across the workspace.
- Chunk rows copy the document's `WorkspaceId` and `RelatedAccountId`.
- A shared chunk uses `RelatedAccountId = Guid.Empty`.
- Search includes:
  - chunks in the caller's workspace;
  - shared chunks (`Guid.Empty`); and
  - chunks private to the caller's resolved related account.
- Search excludes other workspaces and other related accounts.
- A caller with no workspace/ customer cannot retrieve RAG documents or instructions.
- Admins may manage documents, but document search still requires customer/workspace context.

This isolation is applied on the chunk itself as well as on document metadata, so it does not depend on a later post-filter.

## 3. Document indexing pipeline

The indexing pipeline starts when a document is uploaded or rebuilt.

```mermaid
sequenceDiagram
    participant Client
    participant API as Rag document handler
    participant Indexer as RagIndexingService
    participant Extractor
    participant Chunker
    participant Embed as Embedding model
    participant DB as SQL Server

    Client->>API: Upload or rebuild file
    API->>API: Resolve workspace and account
    API->>DB: Insert document metadata / mark Processing
    API->>Indexer: Send file stream
    Indexer->>Extractor: Extract plain text
    Extractor-->>Indexer: Text
    Indexer->>Chunker: Split text
    Chunker-->>Indexer: Ordered chunks
    Indexer->>Embed: Generate one vector per chunk
    Embed-->>Indexer: Float vectors
    Indexer->>DB: Insert chunk metadata/content
    Indexer->>DB: Raw SQL CAST(JSON as VECTOR(N))
    Indexer->>DB: Mark Completed or Failed
    API-->>Client: Chunk count and processing state
```

### 3.1 Upload and metadata

`UploadRagDocumentCommandHandler`:

1. Resolves the workspace from the caller or admin-selected customer.
2. Verifies the workspace exists.
3. Computes the SHA-256 file hash.
4. Creates a `RagDocument` with:
   - original file name;
   - stored file name;
   - content type;
   - workspace;
   - optional related account;
   - DocType name;
   - optional Key and Category;
   - `Pending` processing status.
5. Saves document metadata.
6. Starts indexing.

Supported extensions and size limits come from `RAG` configuration. The defaults are `.txt` and `.md`, with a 25 MiB maximum.

### 3.2 Text extraction

The extraction dispatcher chooses an extractor using file name/content type:

- Plain text `.txt` — text decoder/extraction service.
- Markdown `.md` — Markdown extraction service that normalizes the content to text.

Extraction errors mark the document as `Failed` and preserve a truncated error description.

### 3.3 Chunking

`TextChunkingService` uses approximate tokens rather than a full third-party tokenizer:

```text
estimated tokens = ceil(character count / 4)
```

The defaults are:

- target chunk size: **800 estimated tokens**;
- overlap: **100 estimated tokens**.

The algorithm:

1. Split text on blank lines (paragraph boundaries).
2. Split paragraphs on sentence punctuation: `.`, `!`, `?`, `؟`.
3. Pack complete fragments until the next fragment would exceed the target size.
4. Before starting the next chunk, carry trailing fragments totaling approximately the configured overlap.
5. If one fragment itself exceeds the target, hard-split it on whitespace at approximately `chunkSize × 4` characters.

The formula for overlap is approximate:

```text
carry fragments while tailEstimatedTokens < ChunkOverlap
```

Each chunk receives:

- sequential `ChunkIndex`;
- text content;
- estimated `TokenCount`;
- document ID;
- copied workspace ID;
- copied or empty related-account ID.

### 3.4 Embedding generation

The embedding service reads the active default RAG model from `tbl_AiModels`:

- model kind: `AiModelKind.Rag`;
- `IsDefaultRagModel = true`;
- `IsActive = true`;
- `EmbeddingDimensions` must be configured.

The provider is called with the chunk texts in a batch. The returned vectors must equal the number of chunks. If they do not match, indexing fails.

A vector has the configured width, commonly 1536 for `text-embedding-3-small`, but the system does not assume dimensions in the database migration. It uses the dimensions configured in the model record and the SQL `VECTOR(N)` definition.

### 3.5 SQL Server vector persistence

EF Core 9 does not model SQL Server's native `VECTOR` type directly. Therefore `RagIndexingService`:

1. inserts chunk rows and ordinary fields through EF Core;
2. formats each float vector as JSON such as `[0.123,-0.456,...]` using invariant culture;
3. executes raw SQL with the configured dimensions:

```sql
UPDATE [tbl_RagDocumentChunks]
SET [fld_Embedding] = CAST(@vectorLiteral AS VECTOR(@dimensions))
WHERE [fld_Id] = @chunkId;
```

The implementation confirms write and read behavior by using SQL Server `CAST(... AS VECTOR(N))` rather than an unverified vector-store write path.

### 3.6 Rebuild behavior

Rebuild deletes all existing chunk rows for the document and reruns extraction, chunking, embedding and vector persistence. The document metadata and owner scope remain the document's existing scope.

Indexing ends in one of these states:

- `Completed` — all chunks and vectors persisted;
- `Completed`, `ChunkCount = 0` — text extraction produced no usable chunks;
- `Failed` — processing error is logged and truncated to 2,000 characters.

### 3.7 Embedding billing

Customer uploads are billed for embedding. The implementation uses:

- estimated chunk token total, not provider-reported embedding usage;
- `UsageFeature.Embedding`;
- the default RAG embedding model;
- idempotency key `embed:{documentId:N}:{chunkCount}`.

The formula is:

```text
embeddingCostUsd = (estimatedChunkTokens / 1,000,000) × embeddingInputPricePerMillionUsd
costToman       = embeddingCostUsd × globalTomanPerUsd
chargeToman     = costToman × customerMultiplier
```

Admin uploads with no customer are not charged. The rebuild handler currently rebuilds/chunks/embeds but does not execute the upload handler's embedding charge logic; it must not be assumed that every rebuild creates a charge.

## 4. Query authentication and request scope

RAG chat and document search accept JWT admin authentication or API-key authentication.

```mermaid
flowchart TD
    H[Request] --> A{Credential}
    A -->|X-Api-Key| K[Hash key and validate active and expiry]
    K --> C[Resolve linked customer]
    C --> AC[Resolve optional related account]
    A -->|JWT| J[Resolve admin identity]
    J --> SC[Optional X-Customer-Id customer selection]
    SC --> SAC[Optional X-Related-Account-Id]

    AC --> SX[Server-written scope claims]
    SAC --> SX
    SX --> CHAT[RAG chat handler]
    SX --> SEARCH[Document search endpoint]
```

API-key secrets are hashed. The request body does not determine customer ownership. Admin and API-key caller facts are written as server-side claims and converted to `DataScope` by the application pipeline.

## 5. Chat entry and session lifecycle

`POST api/rag/chat/send` and `POST api/rag/chat/send-with-files` use the same `RagChatSendHandler`.

```mermaid
sequenceDiagram
    participant Client
    participant Controller
    participant Handler as RagChatSendHandler
    participant Ledger
    participant Instructions
    participant Search as RagSearchService
    participant Rerank
    participant Suff as Sufficiency evaluator
    participant Agent as ChatAgentService
    participant Model as Final chat model
    participant DB

    Client->>Controller: Send JSON or multipart
    Controller->>Handler: MediatR send command
    Handler->>Ledger: Ensure credit
    Handler->>DB: Find/authorize conversation
    Handler->>Instructions: Load active instructions
    Handler->>Search: Retrieve up to 20 scoped chunks
    Search->>Rerank: Optional reranking
    Rerank-->>Search: Ranked passages or fallback
    Search-->>Handler: Hits, plus pre-cut-off candidates when evaluation is on
    opt Sufficiency evaluation on
        Handler->>Suff: Question and candidates
        Suff-->>Handler: Sufficient, insufficient or failed
    end
    Handler->>Handler: Choose evidence and build augmented message
    Handler->>Agent: Run turn with session state
    Agent->>Model: Instructions + user turn + chunks + attachments
    Model-->>Agent: Answer and usage
    Agent-->>Handler: Answer, serialized session, usage
    Handler->>DB: Save session and usage/ledger
    Handler-->>Controller: Answer, citations, price
    Controller-->>Client: JSON response
```

### 5.1 Conversation mode

A conversation has a fixed mode stored in `AiChatSession.ChatType`:

- `Rag` — knowledge retrieval and agent search tools are enabled.
- `Chat` — instructions only; no retrieval, reranking or search tool.

The mode is selected when the conversation is new. `UseRag = false` creates instructions-only mode. Reusing an existing conversation keeps its original mode, even if a later request sends a different `UseRag` value.

A conversation ID that is unknown or belongs to another caller's owner/related account returns `404 ConversationNotFoundException`.

### 5.2 Server session state

The session stores the Microsoft Agents SDK serialized session, not the retrieval chunks for every turn.

This is intentional:

- the saved history stores the original user text plus attachment names;
- retrieved chunks are substituted only into the model view of the current turn;
- images and PDFs are similarly shown only for the current turn;
- old chunks are not appended to every serialized turn, which prevents prompt growth over repeated messages.

The server also keeps:

- conversation ID;
- owner key;
- related-account ID;
- chat type;
- turn index;
- created/updated timestamps;
- serialized session state.

## 6. Instruction loading

Before retrieval, the handler loads active instructions for the requested DocType.

Instructions are selected according to:

```text
instruction.WorkspaceId = caller.WorkspaceId
AND (instruction.CustomerId is null OR instruction.CustomerId = caller.CustomerId)
AND instruction.IsActive = true
AND instruction.DocType = requested DocType
```

Selection behavior:

- workspace-wide instructions apply to all customers in the workspace;
- customer-limited instructions apply only to that customer;
- the customer's own instruction choice wins over a workspace-wide instruction of the same kind;
- instructions are ordered deterministically for prompt construction.

A systematic instruction is the RAG prompt template. It contains placeholders:

- `{CHUNKS}` — retrieved and labeled passages, or a no-results message;
- `{QUESTION}` — the user's question;
- `{DOCTYPE_INSTRUCTIONS}` — replaced with an empty string in the current handler.

In instructions-only mode, systematic RAG template instructions are omitted because they would contain unresolved chunk placeholders.

## 7. Query embedding and candidate generation

For a user search, `RagSearchService`:

1. rejects empty/whitespace queries;
2. clamps `topK` from 1 to 100;
3. resolves the server-written caller `DataScope`;
4. generates a query embedding with the active default RAG embedding model;
5. builds the workspace/related-account vector filter;
6. optionally adds DocType and Key document filters;
7. retrieves a wider vector candidate pool;
8. adds keyword matching;
9. optionally reranks candidates;
10. returns the final hits and, through `SearchWithCandidatesAsync`, also the ranked candidates from before the 0.3 cut-off.

```mermaid
flowchart TD
    Q[User question] --> EMB[Generate query embedding]
    EMB --> F{DocType or Key?}
    F -->|Yes| DID[Find matching document IDs]
    F -->|No| CF[Scope-only chunk filter]
    DID --> CF2[Scope + document-ID filter]
    CF --> VS[(Vector search)]
    CF2 --> VS
    VS --> C[Candidate chunk rows]
    C --> DOC[Batch-load document metadata]
    DOC --> HY[Calculate hybrid score]
    HY --> ORD[Order candidates]
    ORD --> RR{Reranking enabled and valid?}
    RR -->|Yes| RM[Native rerank model]
    RR -->|No| TOP[Take top K]
    RM --> SCORE{"Score >= 0.3?"}
    SCORE -->|Yes| TOP
    SCORE -->|No| DROP[Left out of hits]
    RM --> CAND[All ranked candidates, no cut-off]
```

### 7.1 Candidate pool size

The vector candidate count is:

```text
baseTopK = clamp(requestTopK, 1, 100)
candidateCount = clamp(baseTopK × hybridCandidateMultiplier, baseTopK, 100)
```

The default multiplier is `4`:

- topK 5 → 20 candidates;
- topK 20 → 80 candidates;
- topK 100 → 100 candidates.

This wider pool lets exact-token keyword matching affect candidates that will later be reranked.

### 7.2 Vector distance and similarity

The SQL/vector collection uses cosine distance:

```text
Distance = cosineDistance(queryVector, chunkVector)
Similarity = 1 - Distance
```

With this convention:

- vector 1 has cosine distance 0 and similarity 1;
- unrelated vectors can produce larger distances and lower similarity;
- a provider/vector-store score is converted by the service from a distance to similarity.

The hit exposes both `Distance` and `Similarity`.

### 7.3 Keyword score

The query is split on spaces, punctuation and Persian separators. Words shorter than two characters are removed and duplicate words are deduplicated case-insensitively.

The keyword score is:

```text
matchedDistinctQueryWords = count(queryWord where chunkContent contains queryWord)
keywordScore = matchedDistinctQueryWords / totalDistinctQueryWords
```

Matching is deliberately substring-based and case-insensitive, including Persian text, rather than regex word-boundary matching.

### 7.4 Hybrid score

The default keyword weight is `0.25`, so the default semantic weight is `0.75`:

```text
finalScore = (0.75 × similarity) + (0.25 × keywordScore)
```

The general formula is:

```text
keywordWeight = clamp(RAG:HybridKeywordWeight, 0, 1)
semanticWeight = 1 - keywordWeight
finalScore = semanticWeight × similarity + keywordWeight × keywordScore
```

Candidates are initially sorted in descending `finalScore`.

### 7.5 DocType and Key filters

If DocType or Key is supplied:

1. the service queries `tbl_RagDocuments` inside the caller's searchable document scope;
2. DocType compares its **name**, for example `GeneralChat`, `Report`, or `Support`;
3. Key compares the exact optional `RagDocument.Key` string;
4. matching document IDs are returned;
5. search is rerun with the scope filter plus `DocumentId IN (...)`.

If no document IDs match, the search returns an empty list without embedding or rerank work.

DocType is stored in `tbl_RagDocuments.fld_DocType` as a string name, not an ordinal integer.

## 8. Reranking stage

Reranking is a second-stage relevance model applied after vector + keyword ranking.

```mermaid
flowchart LR
    O[Hybrid-ordered candidates] --> P[Take rerank candidate pool]
    P --> TR[Truncate query and passages]
    TR --> API[POST endpoint/rerank]
    API --> RESP[results: index + relevance_score]
    RESP --> VALID{Exactly top_n distinct valid indices?}
    VALID -->|Yes| FILTER[Keep score >= 0.3]
    VALID -->|No| FALL[Keep hybrid order]
    FILTER --> TOP[Top K reranked hits]
```

### 8.1 Candidate pool sent to reranking

```text
rerankPoolSize = min(
    availableCandidateCount,
    max(requestedTopK, min(configuredRerankCandidates, 100))
)
```

Rules:

- never fewer than topK;
- never more than 100;
- never more than available candidates.

Default topK 5 and 30 configured candidates sends at most 30 passages.

### 8.2 Rerank request

The native invoker sends:

```json
{
  "model": "<assigned reranking model identifier>",
  "query": "<truncated query>",
  "documents": ["<candidate 1>", "<candidate 2>"],
  "top_n": 5
}
```

The query is truncated to 1,000 characters by default rules. Passages use `RAG:RetrievalSufficiency:RerankMaxPassageChars`, default 1,000 characters.

The invoker uses:

- `OpenAI:Endpoint + "/rerank"`;
- bearer authentication;
- `RAG:RetrievalSufficiency:RerankApiKey` if configured;
- otherwise `OpenAI:ApiKey`.

`RAG:RetrievalSufficiency:RerankEndpoint` is a supported configuration concept but the current invoker does not use it directly.

### 8.3 Rerank response

The expected provider response contains:

```json
{
  "results": [
    { "index": 2, "relevance_score": 0.91 },
    { "index": 0, "relevance_score": 0.74 }
  ]
}
```

The implementation validates:

- root is an object;
- `results` is an array;
- result count equals `top_n`;
- every index is in range;
- every index is unique;
- every score is finite and from 0 through 1.

The service sorts by descending score and preserves the original pool index for ties.

### 8.4 0.3 cut-off

A successful rerank then removes every result below `0.3` from the **hits**:

```text
keep = rerankedItem.score >= 0.3
```

This cut-off is applied after reranking in `RagSearchService`. A score exactly `0.3` is kept.

If every reranked result is below `0.3`, search returns no hits. It does not fall back to the original hybrid order after a successful rerank. Provider scores are not assumed to be calibrated probabilities.

`SearchWithCandidatesAsync` returns the same hits and, in addition, `Candidates`: every reranked result in score order, without the cut-off (at most `topK`). RAG chat uses the candidates only when sufficiency evaluation is enabled (section 9). The cut-off still applies to:

- the standalone search endpoint;
- tool searches in a turn without an active evaluation;
- the evidence given to the chat model when the initial evaluation says irrelevant or fails.

### 8.5 Reranking fallback conditions

Reranking returns `null` and search keeps hybrid order when:

- `RAG:RetrievalSufficiency:Enabled` is false;
- fewer than two candidates exist;
- no reranking model is assigned;
- the assigned model kind is not `Reranking`;
- the assigned model cannot process text input/output;
- the customer cannot be billed under its credit policy;
- the provider call fails;
- the response is malformed or incomplete;
- no usable scores are returned.

Reranking never makes a search fail because of reranking-specific errors. Billing or configuration failures are handled as independent fallbacks.

## 9. Retrieval sufficiency evaluation

`RAG:RetrievalSufficiency:Enabled` defaults to false when absent (the API's checked-in configuration enables it). It gates reranking for all shared search consumers and decision evaluation only for RAG-mode chat, including main chat. Instructions-only chat does neither; standalone search does not call the decision model. The evaluation decides whether the retrieved chunks, **taken together**, can answer the question. It does not write or verify answers.

```mermaid
flowchart TD
    S["Search: hits and candidates"] --> ON{"Feature enabled?"}
    ON -->|No| LEG["Use hybrid hits"]
    ON -->|Yes| ANY{"Any candidate with text?"}
    ANY -->|No| INS[Insufficient, no model call]
    ANY -->|Yes| DEC["One DecisionCommand: verdict, conflict, missing"]
    DEC --> R{Result}
    R -->|Sufficient| A["Candidates, no note"]
    R -->|"Incomplete or conflicting"| B["Candidates plus insufficiency note"]
    R -->|Irrelevant| C["Cut-off hits plus insufficiency note"]
    R -->|Failed| P{FailurePolicy}
    P -->|Continue| CUT["Use normal cut-off hits"]
    P -->|Cautious| CAU["Cut-off hits plus not-verified note"]
    INS --> C
```

### 9.1 What the decision model receives

The evaluator sends the existing `DecisionCommand`, so model assignment, credit check and billing are the ones in `Decision-Making.md`. The model is the one assigned to `UsageFeature.DecisionMaking`, customer-specific first, then the global default.

- **State:** the current question and at most `MaxChunks` candidates, each with rank, file name and full chunk text. Rerank scores are not sent.
- **`verdict` (choice):** `sufficient`, `incomplete`, `irrelevant` or `conflicting`.
- **`conflict` (noul):** probability of a contradiction. `0.5` or more makes the result conflicting.
- **`missing` (choice):** the kind of information that is missing.

The wording is in `SiloAI.Agent/Contents/Instructions/Decision/retrieval-sufficiency.json`, embedded in the assembly. The decision model returns no free text, so the reason and missing information are fixed descriptions.

### 9.2 Result status

| Status | Meaning |
|---|---|
| Sufficient | verdict `sufficient` without a conflict |
| Insufficient | incomplete, irrelevant, conflicting, or nothing retrieved |
| Failed | timeout, provider error, invalid output, refused or missing verdict, no assigned model, no credit |

A failure is never treated as sufficient or insufficient; `FailurePolicy` decides what happens.

### 9.3 Additional searches in the same turn

While a turn is evaluated, `search_knowledge_base` returns the pre-cut-off candidates. They are merged with the earlier evidence: the best result of each search first, newest search first, without duplicate chunks, at most `MaxChunks`.

The merged set is evaluated once before the next model call, not once per chunk or per search. At most `MaxEvaluationsPerTurn` evaluations happen, the initial one included. After that, new evidence is not evaluated and the old note is dropped.

The note is added to the model call only and is not saved in the conversation.

## 10. Final chat answer construction

The chat handler performs up-front RAG search independently of the agent framework. The agent's automatic context provider is disabled to prevent a duplicate retrieval pass.

```mermaid
flowchart TD
    QUERY[Plain user question] --> SEARCH[Up-front scoped search]
    QUERY --> ATT{Attachments?}

    SEARCH --> EV["Sufficiency evaluation if enabled (section 9)"]
    EV --> HIT{Evidence found?}
    HIT -->|Yes| CHUNK[Format numbered chunks]
    HIT -->|No| NONE[Add no-knowledge-found marker]

    CHUNK --> TEMPLATE[Replace CHUNKS and QUESTION in systematic instruction]
    NONE --> TEMPLATE
    ATT -->|Text| TXT[Append decoded text]
    ATT -->|Image/PDF| MULTI[Attach as model content]

    TEMPLATE --> TXT
    TXT --> MODELMSG[This-turn model message]
    MULTI --> MODELMSG

    INSTR[Selected active instructions] --> AGENT[Chat agent with resolved model]
    MODELMSG --> AGENT
    HISTORY[Serialized prior session] --> AGENT
    AGENT --> FINAL[Final LLM answer]
```

### 10.1 Up-front chat search

RAG chat calls `SearchAsync`, or `SearchWithCandidatesAsync` when sufficiency evaluation is enabled, with:

```text
Search(query = request.Message,
           topK = 20,
           docType = request.DocType,
           key = request.Key)
```

The JSON `topK`/multipart `TopK` field is currently not used by this up-front chat call: the handler uses fixed `topK = 20`. The standalone document-search endpoint does use the request's `TopK`.

The fixed chat search is reranked once by the shared search service. The handler does not rerank the same hits again. With evaluation enabled, the chunks placed in the message are chosen as described in section 9, so they can include chunks scored below 0.3.

### 10.2 Augmented message

For normal chat (`IsMainChat = false`), each chunk is formatted as:

```text
[1] فایل: <fileName> | قطعه: <chunkIndex> | شباهت: <three-decimal similarity>
<chunk content>
---
```

This makes the model aware of the source label, chunk position and similarity. Citations also use the chunk and document IDs later, but these IDs are not necessarily sent in chunk text.

For main chat (`IsMainChat = true`), source markers and file names are omitted from the model text and the response citations are empty.

When no hit is returned, the model receives:

```text
(هیچ قطعه‌ای از پایگاه دانش برای این پرسش پیدا نشد.)
```

### 10.3 Attachments

`send-with-files` supports up to five attachments and validates size/type limits.

- text files are decoded and appended to the augmented model message;
- images become `DataContent` with `MediaType` and file name;
- PDFs become `DataContent` and require a model with file input support;
- all attachments are current-turn context only;
- the stored history adds a note such as `[Attached files: a.pdf, b.png]`;
- attachments cannot be re-read from a later turn unless sent again.

The attachment reader is the same for text/JSON and multipart paths, and the chat handler revalidates attachments so no caller can bypass limits.

### 10.4 Agent search tool

RAG conversations are also given a callable `search_knowledge_base` tool.

The tool:

- accepts a model-chosen focused query;
- accepts a result count from 1 to 20;
- defaults to 5;
- is bound to the conversation's DocType and Key;
- cannot choose another scope;
- calls the same `RagSearchService` and therefore the same reranking behavior;
- returns the pre-cut-off candidates, and records them for re-evaluation, when the turn is being evaluated (section 9.3);
- lets the model search again after the initial augmentation if context is insufficient or the conversation has moved on.

```mermaid
sequenceDiagram
    participant Agent
    participant Tool as search_knowledge_base
    participant Search as RagSearchService
    participant Rerank
    participant Final as Final chat model

    Agent->>Tool: Focused follow-up query
    Tool->>Search: Search with bound DocType/Key
    Search->>Rerank: Optional rerank
    Rerank-->>Search: Ranked snippets or fallback
    Search-->>Tool: Rerank-aware hits
    Tool-->>Agent: File name, chunk, content, similarity
    Agent->>Final: Tool result plus tool call context
```

A tool follow-up is not added again to the response citations unless the initial citations are separately returned by the handler. The initial up-front hits are what `RagChatResponse.Citations` contains.

## 11. Final LLM call and usage

The final chat model is resolved from the database per customer and feature:

```text
customer-specific SupportChat assignment
    OR global default SupportChat assignment
```

The model must support text input and text output. If attachments require image or file input, the resolved model must advertise the corresponding capability.

The model call receives:

- resolved active instructions;
- the substituted current-turn augmented message;
- current-turn attachments, if any;
- the prior session state;
- optionally a callable RAG search tool;
- the sufficiency note as a system message, when there is one (not saved);
- function-invocation support for tool calls.

The provider response returns usage:

- input tokens;
- cached input tokens;
- output tokens;
- total tokens, when available.

Missing usage counters are treated as zero.

## 12. Citations and response shape

For normal chat, the response builds at most one citation from each chunk placed in the first message (with evaluation enabled, this can include chunks below the 0.3 cut-off; chunks found later by the tool are not cited):

| Field | Meaning |
|---|---|
| `ChunkId` | ID of the retrieved chunk |
| `DocumentId` | source document ID |
| `FileName` | original uploaded file name |
| `Category` | document category, if set |
| `ChunkIndex` | chunk position in the document |
| `Similarity` | `1 - cosineDistance` |
| `RerankScore` | 0–1 rerank score, or `null` |
| `Snippet` | truncated first 280 characters of chunk content |

Main chat omits citations entirely. Standalone search responses expose `ChunkId`, `DocumentId`, file/category metadata, chunk content and both vector distance/similarity plus optional rerank score.

## 13. Standalone RAG search endpoint

The search query handler calls the same `RagSearchService` used by chat.

A search request accepts:

- `Query`;
- `TopK`;
- optional `DocType`;
- optional `Key`.

Reranking is controlled centrally by `RAG:RetrievalSufficiency:Enabled`; there is no request override.
Clients should remove the former `rerank` field: it is ignored, so `false` no longer prevents a reranking
call or its associated charges when the setting is enabled.

Standalone search does not run decision-based evidence evaluation or construct a final chat LLM. It charges reranking if reranking runs and is billable, but it is otherwise a retrieval-only operation.

## 14. Billing calculations

SiloAI snapshots each charge in the usage record and ledger record.

### 14.1 General formula

The provider-independent formula is:

```text
normalInputCost = (inputTokens - cachedTokens) / 1,000,000 × inputPricePerMillionUSD
cachedInputCost = cachedTokens / 1,000,000 × cachedInputPricePerMillionUSD
outputCost      = outputTokens / 1,000,000 × outputPricePerMillionUSD

costUsd     = normalInputCost + cachedInputCost + outputCost
costToman   = costUsd × effectiveTomanPerUsd
chargeToman = costToman × customerMultiplier
```

Cached tokens are never allowed to exceed input tokens.

The current FX rate is the latest row whose `EffectiveFrom <= now`. The customer's multiplier and model prices come from database records. Missing FX, customer or model configuration fails instead of silently falling back.

### 14.2 Final RAG chat charge

After the final chat model returns:

```text
usage = actual input, cached input and output tokens
feature = SupportChat
model = resolved SupportChat model
idempotencyKey = ragchat:{conversationId}:{turnIndex}
```

The turn index is advanced even if an attempt is duplicate or session persistence was lost after a previously committed charge. This prevents later turns from reusing an existing idempotency key incorrectly.

### 14.3 Reranking charge

Reranking resolves a model for:

```text
customer-specific Reranking assignment
    OR global Reranking assignment
```

If provider usage includes input tokens, the charge is:

```text
input and/or cached/output token usage
× reranking model price
× FX rate
× customer multiplier
```

The idempotency key is unique per rerank call:

```text
rerank:{usageRecordId:N}
```

A reranking call is billed even if reranked results are unusable or the final result list becomes empty, provided billable token usage is reported.

### 14.4 Search-unit billing limitation

If the provider reports `search_units` or does not report billable token usage:

- customer reranking is not charged through the current engine;
- an error is logged for manual reconciliation;
- provider/operator charges may still apply;
- search results are still returned.

Billing failures do not remove reranked or hybrid search results.

### 14.5 Decision-making charge

Each sufficiency evaluation that calls the model is a `UsageFeature.DecisionMaking` usage record, priced from the decision model's tokens, so one chat turn can add up to `MaxEvaluationsPerTurn` records.

- The idempotency key is `decision:{guid}`, new for every evaluation.
- It is not included in the chat response's `price`, and the record has no conversation ID.
- Admin calls are not billed.
- Reported usage is billed even if the answer is unusable. If no usage is reported, an error is logged and nothing is charged.
- A timeout that happens after the provider has answered does not cancel the charge.

### 14.6 Embedding charge

Customer document upload charges the estimated chunk token count under `UsageFeature.Embedding`:

```text
estimatedChunkTokens = sum(chunk.TokenCount)
costUsd = estimatedChunkTokens / 1,000,000 × embeddingInputPricePerMillionUSD
```

The idempotency key is `embed:{documentId:N}:{chunkCount}`. A retried upload response cannot charge twice.

### 14.7 When billing does not occur

There is no customer charge for:

- admin-only calls with no customer;
- no-model retrieval/search calls;
- instructions-only chat, unless the chat model itself is called and then its normal chat charge applies;
- document list/get/delete operations;
- rerank calls with no customer;
- search-unit-only rerank providers under the current billing implementation;
- rerank calls skipped by policy or configuration;
- decision calls with no customer, or a sufficiency result for empty retrieval (no model is called).

## 15. Failure and fallback behavior

```mermaid
flowchart TD
    START[Search begins] --> QUERYV{Query embedding succeeds?}
    QUERYV -->|No| FAIL[Provider/search error]
    QUERYV -->|Yes| DB{Scoped vector candidates?}
    DB -->|0| EMPTY[Return no hits]
    DB -->|Some| HY[Hybrid ranking]
    HY --> RR{Reranking eligible?}
    RR -->|No| HYHITS[Return hybrid hits]
    RR -->|Yes| RPC{Rerank call valid?}
    RPC -->|No| HYHITS
    RPC -->|Yes| CUTOFF[Apply 0.3 cut-off]
    CUTOFF -->|No passing results| NORR[Return no reranked hits]
    CUTOFF -->|Passing results| RRHITS[Return reranked hits]

    HYHITS --> SUF["Sufficiency evaluation if enabled (section 9)"]
    RRHITS --> SUF
    NORR --> SUF
    EMPTY --> SUF
    SUF --> PROMPT[Augment final prompt]
    PROMPT --> LLM{Final model call}
    LLM -->|Success| ANSWER[Answer and usage]
    LLM -->|Failure| ERROR[Request/model error]
```

Important fallback distinctions:

- no candidates: return no hits and tell the chat model no passage was found;
- reranking unavailable: retain the hybrid vector + keyword order;
- reranking succeeds but no item reaches 0.3: search returns no hits, though with evaluation enabled the candidates can still be judged and used;
- sufficiency evaluation fails: chat continues according to `FailurePolicy` and a warning is logged;
- reranking billing fails: search/rerank results remain available;
- chat LLM fails: the RAG pipeline may have succeeded, but no answer is returned;
- attachment model capability fails: return `400 Bad Request` before the provider call.

## 16. Configuration reference

| Setting | Default | Effect |
|---|---:|---|
| `RAG:ChunkSize` | 800 | approximate target tokens per chunk |
| `RAG:ChunkOverlap` | 100 | approximate overlap carried between chunks |
| `RAG:MaxFileSize` | 25 MiB | maximum upload size |
| `RAG:SupportedExtensions` | `.txt`, `.md` | allowed extraction formats |
| `RAG:HybridKeywordWeight` | 0.25 | keyword portion of hybrid score |
| `RAG:HybridCandidateMultiplier` | 4 | vector candidate multiplier |
| `RAG:RetrievalSufficiency:Enabled` | false | master switch for reranking and RAG chat decision evaluation |
| `RAG:RetrievalSufficiency:RerankCandidates` | 30 | rerank candidate pool target |
| `RAG:RetrievalSufficiency:RerankMaxPassageChars` | 1000 | rerank passage truncation |
| `RAG:RetrievalSufficiency:RerankEndpoint` | null | documented concept, not directly used by current invoker |
| `RAG:RetrievalSufficiency:RerankApiKey` | null | optional reranking key; falls back to `OpenAI:ApiKey` |
| `RAG:RetrievalSufficiency:MaxChunks` | 20 | most chunks per evaluation |
| `RAG:RetrievalSufficiency:TimeoutSeconds` | 15 | evaluation timeout |
| `RAG:RetrievalSufficiency:MaxEvaluationsPerTurn` | 3 | evaluation limit per chat turn |
| `RAG:RetrievalSufficiency:FailurePolicy` | `Continue` | `Continue` or `Cautious` |
| `DecisionMaking:Endpoint` / `ApiKey` | empty | optional; fall back to `OpenAI:*` |
| `DecisionMaking:TimeoutSeconds` | 60 | decision HTTP call timeout |
| `OpenAI:ApiKey` | required | embedding/chat/rerank credential unless override |
| `OpenAI:Endpoint` | provider endpoint | chat/embedding/rerank base endpoint |

The embedding and chat models are resolved from database assignments, not just `OpenAI:*` settings.
Legacy root-level `RAG:Rerank*` settings must be migrated; see `Reranking.md` for the mapping and startup validation.

## 17. Operational debugging

### 17.1 No search hits

Check:

1. the document status is `Completed`;
2. the chunk vector is present;
3. the caller has the correct workspace and related account;
4. DocType and Key match the document names exactly;
5. the rerank 0.3 cut-off did not remove every result;
6. the reranking model is assigned to `UsageFeature.Reranking`;
7. the embedding model is active and the default RAG model;
8. embedding dimensions match the SQL `VECTOR(N)` column and configured model.

### 17.2 Rerank requested but no rerank scores

Check:

1. `RAG:RetrievalSufficiency:Enabled`;
2. at least two candidates exist;
3. the customer assignment resolves a reranking model;
4. the model kind is `AiModelKind.Reranking`;
5. `OpenAI:Endpoint` is HTTPS and usable as `endpoint/rerank`;
6. API credentials and provider plan are valid;
7. the provider returned valid distinct indices and scores;
8. provider result count equals `top_n`.

### 17.3 Sufficiency evaluation

Search the logs for `Retrieval sufficiency`. Entries carry the conversation ID (a generated ID for a new chat), chunk count, result, duration, tokens and the number of additional searches, without question or chunk text.

If nothing is logged, check that the feature is enabled and the conversation is in RAG mode. If the result is `Failed`, check the decision-making assignment, the model kind, credit, the endpoint and the timeout.

### 17.4 Unexpected results

Review the stage that produced the problem:

- wrong document scope → ownership/filter rules;
- semantically close but exact code/name missing → hybrid keyword weight;
- vector matches but irrelevant ordering → reranking quality or 0.3 cut-off;
- answer does not use chunks → systematic prompt template or model instruction;
- answer forgets old context → agent session serialization/persistence;
- duplicate or missing charge → idempotency key and ledger status;
- customer-specific instruction missing → workspace/customer/DocType/IsActive rules.

## 18. Code map

| Area | Location |
|---|---|
| RAG options | `SiloAI.Agent/Rag/RagOptions.cs` |
| Text extraction | `SiloAI.Agent/Rag/*TextExtraction*.cs` |
| Chunking | `SiloAI.Agent/Rag/TextChunkingService.cs` |
| Embeddings | `SiloAI.Agent/Rag/OpenAIEmbeddingService.cs` |
| Indexing | `SiloAI.Agent/Rag/RagIndexingService.cs` |
| Vector collection | `SiloAI.Agent/Rag/RagDocumentChunkCollectionOptionsFactory.cs` |
| Search | `SiloAI.Agent/Rag/RagSearchService.cs` |
| Rerank rules | `SiloAI.Application.Shared/Features/Rag/RerankRules.cs` |
| Rerank service | `SiloAI.Agent/Rag/LlmRagRerankService.cs` |
| Native rerank HTTP | `SiloAI.Agent/Rag/RerankInvoker.cs` |
| Search tool | `SiloAI.Agent/Rag/RagSearchToolFactory.cs` |
| Sufficiency evaluator and options | `SiloAI.Agent/Rag/Sufficiency/RetrievalSufficiency*.cs` |
| Per-turn evidence and note | `SiloAI.Agent/Rag/Sufficiency/RetrievalEvidenceTurn.cs` |
| Sufficiency prompt | `SiloAI.Agent/Contents/Instructions/Decision/retrieval-sufficiency.json` |
| Decision service | `SiloAI.Agent/DecisionMaking/*` |
| Automatic context provider | `SiloAI.Agent/Rag/RagContextProviderFactory.cs` |
| Chat handler | `SiloAI.Application.Api/Features/RagChat/Commands/Send/RagChatSendHandler.cs` |
| Final agent/session | `SiloAI.Agent/Chat/ChatAgentService.cs` |
| Current-turn prompt substitution | `SiloAI.Agent/Chat/TurnMessageSubstitution.cs` |
| Ownership/scope | `SiloAI.Application.Shared/Features/RelatedAccounts/RelatedAccountRules.cs` |
| Pricing formula | `SiloAI.Application.Shared/Features/Financial/ChargeResult.cs` |
| Database entities | `SiloAI.Domains/Entities/RagDocument.cs`, `RagDocumentChunk.cs`, `RagInstruction.cs` |
