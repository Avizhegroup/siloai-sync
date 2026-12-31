# RAG Search and Retrieval-Augmented Generation Mechanism

This document describes the implemented RAG pipeline in SiloAI for both developers and operators. It covers document indexing, SQL Server vector storage, search-time scope filtering, hybrid ranking, reranking, the optional retrieval gate, prompt construction, final LLM generation, conversation persistence, attachment handling, and billing.

Related documents:

- [`RAG-Chat-Guide.md`](RAG-Chat-Guide.md) — public HTTP API integration guide.
- [`Reranking.md`](Reranking.md) — reranking configuration and troubleshooting.
- [`Retrieval-Gate.md`](Retrieval-Gate.md) — gate setup and admin API.
- [`Decision-Making.md`](Decision-Making.md) — the decision service the gate calls.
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
    Q -->|Document search| QE[Embed the user query]
    Q -->|Chat| G{Retrieval gate, if enabled}
    G -->|Search| QE
    G -->|Clearly not needed| LLM
    QE --> VS[Filtered vector search]
    VS --> H[Hybrid vector + keyword ranking]
    H --> RR[Optional reranking model]
    RR --> K[Top-K grounded passages]
    K --> P[Instructions + chunks + question]
    P --> LLM[Support-chat / RAG chat model]
    LLM --> O[Answer, citations, usage]
```

There are two independently important pipelines:

1. **Indexing:** documents become chunks and vectors.
2. **Querying:** a question becomes a query vector, retrieves passages, may be reranked, and is sent to the final chat model.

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
| Retrieval gate | `SiloAI.Application.Api/Services/RagRetrievalGate.cs` |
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
| `tbl_AiChatSessions` | Server-side serialized agent session, owner, mode, turn index and the last exchange |
| `tbl_RagRetrievalGateSettings` | Gate settings: one default row plus at most one per workspace |
| `tbl_RagRetrievalGateLogs` | One row per gate evaluation: workspace, customer, score, threshold, outcome, duration and charge |
| `tbl_UsageRecords` | Usage and billing history for chat, embedding and reranking calls |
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
    participant Gate as RagRetrievalGate
    participant Search as RagSearchService
    participant Rerank
    participant Agent as ChatAgentService
    participant Model as Final chat model
    participant DB

    Client->>Controller: Send JSON or multipart
    Controller->>Handler: MediatR send command
    Handler->>Ledger: Ensure credit
    Handler->>DB: Find/authorize conversation
    Handler->>Instructions: Load active instructions
    Handler->>Gate: Is retrieval needed? (RAG turns, if eligible)
    Gate-->>Handler: Search or skip, plus its price
    Note over Handler,Rerank: Retrieval and reranking run only when the answer is search
    Handler->>Search: Retrieve up to 20 scoped chunks
    Search->>Rerank: Optional reranking
    Rerank-->>Search: Ranked passages or fallback
    Search-->>Handler: Final hits
    Handler->>Handler: Build augmented message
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
- the last user message and answer, shortened (`fld_LastExchange`, at most 1500 characters);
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

### 6.1 Retrieval gate (optional)

Before searching, a decision model can judge whether the turn needs the knowledge base. It is off until an
admin enables a settings row.

**When it runs.** RAG conversations only, for messages of at most 2000 characters with no attachments. This
covers `send`, `send-with-files` without files, and voice chat. The systematic instruction must still exist.

**Which settings apply.** The workspace's own row, even if disabled, otherwise the default row (no workspace).
With no enabled row, chat searches as usual. An admin call with no customer has no workspace and uses the default.

| Setting | Range and default | Effect |
|---|---|---|
| Skip threshold | 0 to 0.5, default 0.2 | Skip only when the score is below it |
| Knowledge scope | optional, 1000 characters | Describes what the knowledge base covers |

**What the model receives.** A state holding `knowledge_scope` (if set), `previous` (the last exchange, if any)
and `message`, with Persian text sent unescaped. One `noul` question, `needs_knowledge`:

- Question: "Must the company's documents be searched to answer the message?"
- `true`: "A question, request, problem report or follow-up that may need the company's documents."
- `false`: "Greeting, thanks, farewell, acknowledgement or small talk that asks for no information."

The question and criteria are constants in `RetrievalGateRules`. Changing them, the knowledge scope or the model
changes the scores, so retest the threshold afterwards. No message text or word list decides a skip.

**Outcome.** The score is the probability that the documents are needed.

| Result | Retrieval | Logged outcome |
|---|---|---|
| Score at or above the threshold | runs | Searched |
| Score below the threshold | skipped | Skipped |
| No model, provider error, refusal or 5 second timeout | runs | Failed |
| Insufficient credit | the request fails with `402` | not logged |

**A skipped turn** does no up-front search or reranking: sections 7 to 9.2 do not apply. The raw message goes
to the model without the chunk template and the response has no citations. The agent instructions and its search
tool (section 9.4) stay the same, so the model can still search.

The gate runs in its own DI scope, so a failed charge or log cannot leave changes in the chat's `DbContext`.
A log write failure does not stop the chat. Logs hold no message text and are not purged automatically.

**Checking it.** `/retrieval-gate` (admin only) shows totals for the last 30 days and the latest 200 scores.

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
10. returns the final hits.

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
    RM --> SCORE{Scores >= 0.3}
    SCORE -->|Yes| TOP
    SCORE -->|No| NONE[No reranked hits]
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

The query is truncated to 1,000 characters by default rules. Passages use `RAG:RerankMaxPassageChars`, default 1,000 characters.

The invoker uses:

- `OpenAI:Endpoint + "/rerank"`;
- bearer authentication;
- `RAG:RerankApiKey` if configured;
- otherwise `OpenAI:ApiKey`.

`RAG:RerankEndpoint` is a supported configuration concept but the current invoker does not use it directly.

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

A successful rerank then discards every result below `0.3`:

```text
keep = rerankedItem.score >= 0.3
```

This cut-off is applied after reranking in `RagSearchService`. A score exactly `0.3` is kept.

If every reranked result is below `0.3`, search returns no hits. It does not fall back to the original hybrid order after a successful rerank. Provider scores are not assumed to be calibrated probabilities.

### 8.5 Reranking fallback conditions

Reranking returns `null` and search keeps hybrid order when:

- `RAG:RerankEnabled` is false;
- the search explicitly passes `rerank: false`;
- fewer than two candidates exist;
- no reranking model is assigned;
- the assigned model kind is not `Reranking`;
- the assigned model cannot process text input/output;
- the customer cannot be billed under its credit policy;
- the provider call fails;
- the response is malformed or incomplete;
- no usable scores are returned.

Reranking never makes a search fail because of reranking-specific errors. Billing or configuration failures are handled as independent fallbacks.

## 9. Final chat answer construction

The chat handler performs up-front RAG search independently of the agent framework. The agent's automatic context provider is disabled to prevent a duplicate retrieval pass.

```mermaid
flowchart TD
    QUERY[Plain user question] --> SEARCH[Up-front scoped search]
    QUERY --> ATT{Attachments?}

    SEARCH --> HIT{Hits found?}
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

### 9.1 Up-front chat search

RAG chat calls this unless the retrieval gate (section 6.1) skips the turn:

```text
SearchAsync(query = request.Message,
           topK = 20,
           docType = request.DocType,
           key = request.Key,
           rerank = default)
```

The JSON `topK`/multipart `TopK` field is currently not used by this up-front chat call: the handler uses fixed `topK = 20`. The standalone document-search endpoint does use the request's `TopK`.

The fixed chat search is reranked once by the shared search service. The handler does not rerank the same hits again.

### 9.2 Augmented message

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

### 9.3 Attachments

`send-with-files` supports up to five attachments and validates size/type limits.

- text files are decoded and appended to the augmented model message;
- images become `DataContent` with `MediaType` and file name;
- PDFs become `DataContent` and require a model with file input support;
- all attachments are current-turn context only;
- the stored history adds a note such as `[Attached files: a.pdf, b.png]`;
- attachments cannot be re-read from a later turn unless sent again.

The attachment reader is the same for text/JSON and multipart paths, and the chat handler revalidates attachments so no caller can bypass limits.

### 9.4 Agent search tool

RAG conversations are also given a callable `search_knowledge_base` tool.

The tool:

- accepts a model-chosen focused query;
- accepts a result count from 1 to 20;
- defaults to 5;
- is bound to the conversation's DocType and Key;
- cannot choose another scope;
- calls the same `RagSearchService` and therefore the same reranking behavior;
- lets the model search again after the initial 20-hit augmentation if context is insufficient or the conversation has moved on.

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

## 10. Final LLM call and usage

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
- function-invocation support for tool calls.

The provider response returns usage:

- input tokens;
- cached input tokens;
- output tokens;
- total tokens, when available.

Missing usage counters are treated as zero.

## 11. Citations and response shape

For normal chat, the response builds at most one citation from each initial up-front hit:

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

## 12. Standalone RAG search endpoint

The search query handler calls the same `RagSearchService` used by chat.

A search request accepts:

- `Query`;
- `TopK`;
- optional `DocType`;
- optional `Key`;
- optional `Rerank` override.

The rerank override behavior is:

- `false` — skip reranking for this request;
- `true` or `null` — rerank when configured and eligible.

Standalone search does not construct or call a final chat LLM. It charges reranking if reranking runs and is billable, but it is otherwise a retrieval-only operation.

## 13. Billing calculations

SiloAI snapshots each charge in the usage record and ledger record.

### 13.1 General formula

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

### 13.2 Final RAG chat charge

After the final chat model returns:

```text
usage = actual input, cached input and output tokens
feature = SupportChat
model = resolved SupportChat model
idempotencyKey = ragchat:{conversationId}:{turnIndex}
```

The turn index is advanced even if an attempt is duplicate or session persistence was lost after a previously committed charge. This prevents later turns from reusing an existing idempotency key incorrectly.

The response `price` is this charge plus the retrieval gate's charge, when the gate was billed.

#### Retrieval gate charge

A gate evaluation is a separate `UsageFeature.DecisionMaking` charge, priced from the assigned decision model
(customer assignment, otherwise global). The minimum charge applies to it, so check its effect on cheap turns.
It is billed whether the turn then searches or skips, and stays billed if the chat call later fails. Admin calls
with no customer are not billed. The customer who sends the message pays; the workspace only supplies settings.

### 13.3 Reranking charge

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

### 13.4 Search-unit billing limitation

If the provider reports `search_units` or does not report billable token usage:

- customer reranking is not charged through the current engine;
- an error is logged for manual reconciliation;
- provider/operator charges may still apply;
- search results are still returned.

Billing failures do not remove reranked or hybrid search results.

### 13.5 Embedding charge

Customer document upload charges the estimated chunk token count under `UsageFeature.Embedding`:

```text
estimatedChunkTokens = sum(chunk.TokenCount)
costUsd = estimatedChunkTokens / 1,000,000 × embeddingInputPricePerMillionUSD
```

The idempotency key is `embed:{documentId:N}:{chunkCount}`. A retried upload response cannot charge twice.

### 13.6 When billing does not occur

There is no customer charge for:

- admin-only calls with no customer;
- no-model retrieval/search calls;
- instructions-only chat, unless the chat model itself is called and then its normal chat charge applies;
- document list/get/delete operations;
- rerank calls with no customer;
- search-unit-only rerank providers under the current billing implementation;
- rerank calls skipped by policy or configuration;
- turns the retrieval gate does not evaluate (disabled, attachments, long message or instructions-only chat);
- gate calls that end without a provider response, such as a timeout.

## 14. Failure and fallback behavior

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

    HYHITS --> PROMPT[Augment final prompt]
    RRHITS --> PROMPT
    EMPTY --> PROMPT
    PROMPT --> LLM{Final model call}
    LLM -->|Success| ANSWER[Answer and usage]
    LLM -->|Failure| ERROR[Request/model error]
```

The retrieval gate (section 6.1) sits before this flow and fails open: any failure except insufficient credit
leads to a normal search.

Important fallback distinctions:

- no candidates: return no hits and tell the chat model no passage was found;
- reranking unavailable: retain the hybrid vector + keyword order;
- reranking succeeds but no item reaches 0.3: return no hits, even though hybrid candidates existed;
- reranking billing fails: search/rerank results remain available;
- chat LLM fails: the RAG pipeline may have succeeded, but no answer is returned;
- attachment model capability fails: return `400 Bad Request` before the provider call.

## 15. Configuration reference

| Setting | Default | Effect |
|---|---:|---|
| `RAG:ChunkSize` | 800 | approximate target tokens per chunk |
| `RAG:ChunkOverlap` | 100 | approximate overlap carried between chunks |
| `RAG:MaxFileSize` | 25 MiB | maximum upload size |
| `RAG:SupportedExtensions` | `.txt`, `.md` | allowed extraction formats |
| `RAG:HybridKeywordWeight` | 0.25 | keyword portion of hybrid score |
| `RAG:HybridCandidateMultiplier` | 4 | vector candidate multiplier |
| `RAG:RerankEnabled` | true | master reranking switch |
| `RAG:RerankCandidates` | 30 | rerank candidate pool target |
| `RAG:RerankMaxPassageChars` | 1000 | rerank passage truncation |
| `RAG:RerankEndpoint` | null | documented concept, not directly used by current invoker |
| `RAG:RerankApiKey` | null | optional reranking key; falls back to `OpenAI:ApiKey` |
| `OpenAI:ApiKey` | required | embedding/chat/rerank credential unless override |
| `OpenAI:Endpoint` | provider endpoint | chat/embedding/rerank base endpoint |

The embedding and chat models are resolved from database assignments, not just `OpenAI:*` settings.

The retrieval gate is configured in the database (`/retrieval-gate`), not in `RAG:*`. It needs a decision model
assigned to the decision-making feature, and its call uses `OpenAI:Endpoint` and `OpenAI:ApiKey`.

## 16. Operational debugging

### 16.1 No search hits

First check on `/retrieval-gate` that the gate did not skip the turn. Then check:

1. the document status is `Completed`;
2. the chunk vector is present;
3. the caller has the correct workspace and related account;
4. DocType and Key match the document names exactly;
5. the rerank 0.3 cut-off did not remove every result;
6. the reranking model is assigned to `UsageFeature.Reranking`;
7. the embedding model is active and the default RAG model;
8. embedding dimensions match the SQL `VECTOR(N)` column and configured model.

### 16.2 Rerank requested but no rerank scores

Check:

1. `RAG:RerankEnabled`;
2. at least two candidates exist;
3. the customer assignment resolves a reranking model;
4. the model kind is `AiModelKind.Reranking`;
5. `OpenAI:Endpoint` is HTTPS and usable as `endpoint/rerank`;
6. API credentials and provider plan are valid;
7. the provider returned valid distinct indices and scores;
8. provider result count equals `top_n`.

### 16.3 Unexpected results

Review the stage that produced the problem:

- wrong document scope → ownership/filter rules;
- semantically close but exact code/name missing → hybrid keyword weight;
- vector matches but irrelevant ordering → reranking quality or 0.3 cut-off;
- answer does not use chunks → systematic prompt template or model instruction;
- answer forgets old context → agent session serialization/persistence;
- duplicate or missing charge → idempotency key and ledger status;
- customer-specific instruction missing → workspace/customer/DocType/IsActive rules.

### 16.4 Retrieval gate

- Greetings are still searched → settings row enabled, workspace row overriding the default, threshold, scope.
- Real questions are skipped → add the subject to the knowledge scope or lower the threshold.
- Outcome is Failed → decision model assignment, provider endpoint and key, timeouts in the API log.
- Nothing is logged → gate disabled, attachments, long message or instructions-only conversation.

## 17. Code map

| Area | Location |
|---|---|
| RAG options | `SiloAI.Agent/Rag/RagOptions.cs` |
| Text extraction | `SiloAI.Agent/Rag/*TextExtraction*.cs` |
| Chunking | `SiloAI.Agent/Rag/TextChunkingService.cs` |
| Embeddings | `SiloAI.Agent/Rag/OpenAIEmbeddingService.cs` |
| Indexing | `SiloAI.Agent/Rag/RagIndexingService.cs` |
| Vector collection | `SiloAI.Agent/Rag/RagDocumentChunkCollectionOptionsFactory.cs` |
| Gate rules and question | `SiloAI.Application.Shared/Features/RetrievalGate/RetrievalGateRules.cs` |
| Gate service | `SiloAI.Application.Api/Services/RagRetrievalGate.cs` |
| Gate admin handlers | `SiloAI.Application.Api/Features/RetrievalGate/RetrievalGateHandlers.cs` |
| Gate API | `SiloAI.Api/Controllers/RetrievalGateController.cs` |
| Gate admin page | `SiloAI.UI/Pages/RetrievalGate.razor` |
| Gate entities | `SiloAI.Domains/Entities/RagRetrievalGate.cs` |
| Decision provider call | `SiloAI.Agent/Decision/HttpDecisionService.cs` |
| Search | `SiloAI.Agent/Rag/RagSearchService.cs` |
| Rerank rules | `SiloAI.Application.Shared/Features/Rag/RerankRules.cs` |
| Rerank service | `SiloAI.Agent/Rag/LlmRagRerankService.cs` |
| Native rerank HTTP | `SiloAI.Agent/Rag/RerankInvoker.cs` |
| Search tool | `SiloAI.Agent/Rag/RagSearchToolFactory.cs` |
| Automatic context provider | `SiloAI.Agent/Rag/RagContextProviderFactory.cs` |
| Chat handler | `SiloAI.Application.Api/Features/RagChat/Commands/Send/RagChatSendHandler.cs` |
| Final agent/session | `SiloAI.Agent/Chat/ChatAgentService.cs` |
| Current-turn prompt substitution | `SiloAI.Agent/Chat/TurnMessageSubstitution.cs` |
| Ownership/scope | `SiloAI.Application.Shared/Features/RelatedAccounts/RelatedAccountRules.cs` |
| Pricing formula | `SiloAI.Application.Shared/Features/Financial/ChargeResult.cs` |
| Database entities | `SiloAI.Domains/Entities/RagDocument.cs`, `RagDocumentChunk.cs`, `RagInstruction.cs` |
