# SiloAI

## 1. What SiloAI is

SiloAI is a **multi-tenant AI service** that sells AI usage to **customers** (companies or platforms) and
lets an **admin** operate it. It was created for the Silo WMS (warehouse management) but is generic:

| Capability | What it does | Main endpoint(s) |
|---|---|---|
| **RAG chat** | Answers questions from the customer's knowledge (uploaded documents) plus instructions | `api/rag/chat/*` |
| **Knowledge base** | Upload, index (chunk + embed), search, edit, rebuild and delete documents | `api/rag/documents*` |
| **Instructions** | Extra system-prompt text per document type, per workspace or per customer | `api/rag/instructions*` |
| **Image OCR** | Reads cards / plates from images | `api/image/ocr` |
| **Image generation** | Instructions + text + images in → generated image out (no RAG) | `api/image-generation` |
| **Image analysis** | Instructions + optional text + images in → text out (no RAG) | `api/image-analysis` |
| **Video generation** | Text prompt (+ reference image / video / remix, as the model entry allows) in → video out; asynchronous jobs, play and download | `api/video-generation*` |
| **Decision making** | A state and typed questions in → answers with probabilities out | `api/decisions` |
| **Speech** | Speech-to-text and text-to-speech (admin panel; voice chat for customers) | `api/speech/*`, `api/rag/chat/voice` |
| **Billing** | Every model call is priced and debited from the customer's credit through an append-only ledger | `admin/financial/*` |
| **Admin panel** | Blazor Server UI to manage workspaces, customers, API keys, models, pricing, knowledge, instructions | the `SiloAI.UI` project |

Two kinds of callers use the API (see §5): an **admin** (JWT) and a **customer** (API key).

---

## 2. Solution map (projects and responsibilities)

| Project | Responsibility | Depends on |
|---|---|---|
| `SiloAI.Domains` | EF Core entities, `AiApiContext`, migrations, snapshot | — |
| `SiloAI.Application.Shared` | Everything shared between UI, API and tests: DTOs, MediatR commands/queries (messages only), **pure rules** (`DataScope`, `WorkspaceRules`, `RagInstructionRules`, `ApiErrorMessage`…), contracts (`ICustomerContext`, `IPricingEngine`, …), exceptions | `Domains` |
| `SiloAI.Application.Api` | MediatR **handlers**, services (`PricingEngine`, `CreditLedgerService`, `AiModelResolver`, `CreditGuard`, speech billing), related-account resolver, purge service | `Application.Shared`, `Agent`, `Domains` |
| `SiloAI.Agent` | The AI layer: chat agent (Microsoft Agents SDK / `Microsoft.Extensions.AI`), RAG (extraction, chunking, embeddings, vector search), image generation backend, file tasks, instruction cache | `Application.Shared`, `Domains` |
| `SiloAI.Api` | ASP.NET Core Web API: controllers, authentication (JWT + API key), middlewares, the related-account resource filter, DI | `Application.*`, `Agent`, `Identity.*` |
| `SiloAI.UI` | Blazor Server admin panel (Telerik UI for Blazor + Bootstrap RTL), `AiApiClient` that calls the API | `Application.Shared`, `Identity.Client` |
| `SiloAI.Identity.Server` / `.Client` | Admin login (issuing and consuming JWTs) | — |
| `SiloAI.Tests` | xUnit tests (pure logic + source-contract tests, see §12) | `Application.Shared`, `Domains`, `Agent`, `Application.Api` |

Layering rule: **UI → API over HTTP only** (never a project reference to handlers). Shared rules that the
UI and the API must agree on live in `Application.Shared` so they are written once and unit tested.

Code conventions that every change must follow:

- **MediatR CQRS.** A feature is a folder `Features/<Feature>/{Commands,Queries,Dtos}`; message classes in
  `Application.Shared`, handlers in `Application.Api` (`namespace SiloAI.Application.Api.Features`).
  Controllers are thin: set ids / user from the route and identity, `mediator.Send`, map `null` → `404`.
- **Global usings** are declared per project (`GlobalUsings.cs`): `Features`, `Domains`, `MediatR`,
  `Microsoft.EntityFrameworkCore`, `System.ComponentModel.DataAnnotations` are usually available without
  a `using`.
- **Central package management:** versions live only in `Directory.Packages.props`.
- **Database naming:** tables `tbl_<Name>`, columns `fld_<Name>`, explicit index names
  (`IX_tbl_X_fld_Y`, `UX_…` for unique). Migrations are hand-maintained in the same style: a `.cs`, a
  `.Designer.cs` and the updated `AiApiContextModelSnapshot.cs` (the Designer body equals the snapshot body).
- **Errors:** handlers throw `BadRequestException` (400), `NotFoundException` (404) or
  `SiloValidationException` (400 with a list of messages); `AppExceptionHandlerMiddleware` maps them.
  A handler returns `null`/`false` for "not found" and the controller answers `404 { message }`.
- **Never trust the client for ownership.** The customer, the related account and the workspace of a
  request are resolved on the server (§6).

---

## 3. Domain model and ownership

### 3.1 The ownership picture

```
Workspace (tbl_AiWorkspaces)            groups customers that share knowledge
  ├─ Customer (tbl_AiCustomers)         fld_WorkspaceId (required)  — the paying account
  │    ├─ AiApiKey (tbl_AiApiKeys)           API keys of the customer
  │    ├─ LedgerAccount (1:1)                credit balance (Toman)
  │    ├─ UsageRecord / LedgerTransaction    usage and money history
  │    ├─ CustomerModelAssignment            per-customer model overrides
  │    └─ CustomerRelatedAccount             the customer's own end users (platform user ids)
  ├─ RagDocument (tbl_RagDocuments)     fld_WorkspaceId (required) [+ optional fld_RelatedAccountId]
  │    └─ RagDocumentChunk (vector)     copies fld_WorkspaceId and fld_RelatedAccountId of its document
  └─ RagInstruction (tbl_RagInstructions) fld_WorkspaceId (required) [+ optional fld_CustomerId]
```

Rules (these are the product requirements; tests enforce them):

1. A **workspace** contains customers. Each customer belongs to **exactly one** workspace.
2. A **RAG document belongs to a workspace**, not to a customer: every customer of the workspace can use it.
   A document may be **private to one related account** (a platform end user) — then only that account sees it.
3. An **instruction belongs to a workspace** and may additionally be **limited to one customer** of it.
   Limited to a customer → applies to that customer only. Not limited → applies to **all customers of the
   workspace**. A customer limitation must always point to a customer of the same workspace.
4. **API keys, usage and every financial calculation belong to the customer** and are not affected by workspaces.
5. A request with **no customer has no workspace** and therefore uses **no documents and no instructions**.

### 3.2 Entity catalogue (`SiloAI.Domains/Entities`)

| Entity | Table | Purpose / notable columns |
|---|---|---|
| `Workspace` | `tbl_AiWorkspaces` | `fld_Name` (unique, ≤200), `fld_Description` (≤1000), `fld_CreatedAt`; navigation `Customers` |
| `Customer` | `tbl_AiCustomers` | name, `fld_WorkspaceId`, price `Multiplier` (≥1, default 1), `StopOnInsufficientCredit`, legacy credit field; owns keys, ledger, related accounts |
| `CustomerRelatedAccount` | `tbl_CustomerRelatedAccounts` | `(CustomerId, ExternalId)` unique; created lazily the first time a platform sends `X-Related-Account-Id` |
| `AiApiKey` | `tbl_AiApiKeys` | `KeyValue` = **hash** of the secret (the secret is shown once), `IsRevoked`, `ExpiresAt`, `CustomerId` |
| `AiAdminUser` | `tbl_AiAdminUsers` | admin login accounts |
| `AiModel` | `tbl_AiModels` | `Identifier`, `Kind` (`Rag`=1 embedding, `Normal`=2, `ImageGeneration`=3, `SpeechToText`=4, `TextToSpeech`=5, `VideoGeneration`=6, `Reranking`=7), per-million token prices, per-image / per-audio-minute / per-character prices and, for video, a default per-second price plus **a price per resolution** (`VideoPrices`), capability flags (a video model declares `SupportsImageInput`, `SupportsVideoInput`, `VideoDurations`, `VideoSizes`), `EmbeddingDimensions`, `IsDefaultRagModel`, voices |
| `CustomerModelAssignment` | `tbl_CustomerModelAssignments` | which model serves a `UsageFeature`; `CustomerId = null` is the global default, a value overrides it for that customer |
| `RagDocument` | `tbl_RagDocuments` | file metadata, hash, `DocType` (string), `Key/Category/Tags`, `ProcessingStatus`, `ChunkCount`, `WorkspaceId`, optional `RelatedAccountId` |
| `RagDocumentChunk` | `tbl_RagDocumentChunks` | chunk text + **vector** (SQL Server `VECTOR`, mapped through `Microsoft.Extensions.VectorData`), `DocumentId`, copies of `WorkspaceId` and `RelatedAccountId` (empty Guid = shared) so the vector search filters on the chunk itself |
| `RagInstruction` | `tbl_RagInstructions` | `DocType` (int), `Key/Category/Tags`, `Content`, `IsSystematic`, `IsActive`, `WorkspaceId`, optional `CustomerId` |
| `AiChatSession` | `tbl_AiChatSessions` | server-side persisted agent session (the client only knows the id), `OwnerKey`, optional `RelatedAccountId` |
| `AiConversation` | `tbl_AiConversations` | legacy per-turn log (ask, answer, credit usage) |
| `LedgerAccount` | `tbl_LedgerAccounts` | one per customer, `BalanceToman` cached aggregate, `RowVersion` |
| `LedgerTransaction` | `tbl_LedgerTransactions` | **append-only** movements (`TopUp`, `Usage`, `Refund`, `Adjustment`), unique idempotency key |
| `UsageRecord` | `tbl_UsageRecords` | technical detail of one AI call (tokens, images, audio seconds, characters, **video seconds**, USD cost, FX used, charge), related account |
| `VideoGenerationJob` | `tbl_VideoGenerationJobs` | one video request: prompt, model, seconds, size, status (`Queued=1`, `InProgress=2`, `Completed=3`, `Failed=4`), progress, provider video id, stored output file, cost; `CustomerId` null = an admin's unbilled job (see `docs/Video-Generation.md`) |
| `FxRateSetting` | `tbl_FxRateSettings` | historical Toman-per-USD rates |

Enums: `RagDocType` = `GeneralChat, Report, ImageOCR, PageAgent, Support, ImageGeneration, ImageAnalysis`;
`UsageFeature` = `SupportChat=1, Report=2, PageAgent=3, Ocr=4, ImageGeneration=5, ImageAnalysis=6,
SpeechToText=7, TextToSpeech=8, Embedding=9, VideoGeneration=10, Reranking=11`. **Never reorder or renumber enum members** (they are stored).

### 3.3 Migrations

`SiloAI.Domains/Migrations`. The latest, `20261201090000_AddWorkspaces`, introduced workspaces:
creates `tbl_AiWorkspaces`, adds `tbl_AiCustomers.fld_WorkspaceId`, replaces `fld_CustomerId` by
`fld_WorkspaceId` on documents and chunks, adds `fld_WorkspaceId` to instructions (keeping the optional
customer), and moves existing data: a customer that owned documents gets a workspace of its own (named
after it, so isolation is preserved); every other customer and all legacy shared rows go to the workspace
named **Default**. `Down` restores the customer columns where it can (from the related account, or from a
workspace with a single customer). History before it: InitialCreate → RAG knowledge base → DocType/Key →
financial ledger → model management → customer related accounts (which replaced an earlier
customer-workspace design) → this one.

A later migration, `20261209120000_AddVideoGeneration`, added video generation: the model columns
(`fld_SupportsVideoInput`, `fld_SupportsVideoOutput`, `fld_PricePerVideoSecondUsd`, `fld_VideoDurations`,
`fld_VideoSizes`), `tbl_UsageRecords.fld_VideoSeconds` and `tbl_VideoGenerationJobs`.
`20261210100000_AddVideoResolutionPrices` then added `tbl_AiModels.fld_VideoPrices` (the price per second
of each resolution, e.g. `480p=0.02,1080p=0.14`).

When you change an entity you **must** update: the entity, `AiApiContext` (fluent config), the model
snapshot, add a migration pair (`.cs` + `.Designer.cs`), and the tests that guard the migration.

---

## 4. The scope rules — the single most important piece of logic

`SiloAI.Application.Shared/Features/RelatedAccounts/RelatedAccountRules.cs` defines
`DataScope(CustomerId, RelatedAccountId, IsAdmin, WorkspaceId)` — *whose data a request works on* — and
the **only** query expressions that decide who sees which RAG data. Every AI feature (chat, voice chat,
image generation/analysis, file tasks) and every admin endpoint goes through them.

| Method | Meaning |
|---|---|
| `ManageableDocuments()` | admin: all; customer: documents of its workspace whose related account equals the request's account (none = shared ones) |
| `AddressableDocuments()` | by id (rebuild/edit/delete): admin any; customer = `ManageableDocuments` |
| `SearchableDocuments()` / `SearchableChunks(ids?)` | retrieval: documents/chunks of the caller's workspace that are shared or private to the caller's account. No workspace → nothing |
| `ManageableInstructions()` / `AddressableInstructions()` | admin: all; customer: only instructions limited to that customer |
| `ApplicableInstructions()` | what a chat uses: `WorkspaceId == caller workspace && (CustomerId == null || CustomerId == caller customer)`. No workspace → nothing |
| `RequireWorkspaceForWrite(requested)` | where a new row is written: a customer's own workspace; an admin must choose (or work through a customer); a related-account document must live in that customer's workspace |
| `RequireCustomerForWrite()` | a customer-limited row needs a customer |

Instruction *selection* (`SiloAI.Agent/Chat/RagInstructionSelection.cs`): from the applicable rows, a
customer's own instructions **replace** the workspace-wide ones of the same kind (regular instructions and
the systematic message template are replaced separately). The result is cached in `ChatAgentCache` per
`(DocType, customer)`; any change to instructions of a DocType, or a customer moving workspace,
invalidates it.

Pure helpers: `WorkspaceRules` (name validation, delete-blocked reason, `ResolveWriteWorkspace`,
`PlanNewInstructionOwner`, `PlanInstructionOwner`), `RagInstructionRules` (text limits, normalization,
owner-change rule, systematic-uniqueness rule). Handlers load facts and apply these plans.

---

## 5. Authentication and authorization

| Caller | Scheme | How | Identity |
|---|---|---|---|
| **Admin** | JWT bearer | `POST admin/auth/login` → token (role claim `Admin`) | `CustomerId = null` → `IsAdmin = true` |
| **Customer** | API key | header `X-Api-Key: <secret>`; the server hashes it and looks up a non-revoked, non-expired key | `CustomerId` = the key's customer |

- Controllers choose schemes explicitly. Management endpoints under `admin/*` (customers, workspaces, API
  keys, models, financial) are **JWT only**. The `api/*` AI endpoints accept **JWT or API key**, except `api/image/ocr` (API key only) and `api/speech/*` (JWT only).
  `api/rag/documents` and `api/rag/instructions` accept both, with the scope rules of §4.
- UI: the policy `UiPolicies.AdminOnly` (`SiloAI.UI/Services/UiPolicies.cs`) is applied with
  `@attribute [Authorize(Policy = UiPolicies.AdminOnly)]`; sidebar links for admin-only pages sit inside
  `<AuthorizeView Policy="@UiPolicies.AdminOnly">`. New admin pages must do both.
- **`ICustomerContext`** (scoped, built from the resolved claims by `HttpCustomerContext`) exposes
  `CustomerId`, `DataCustomerId`, `RelatedAccountId`, `WorkspaceId`, `IsAdmin` and a default-implemented
  `DataScope`. Handlers inject it; they never read headers.

---

## 6. How a request is scoped (the resource filter)

`RelatedAccountResourceFilter` (`SiloAI.Api/Infrastructure`) runs for every authenticated controller action
before model binding and calls `RelatedAccountResolver`:

1. `X-Customer-Id` (admin only): the customer an admin works on behalf of (must exist, else 404). For an API
   key the customer always comes from the key.
2. The **workspace** of that customer is looked up in the database (`tbl_AiCustomers.fld_WorkspaceId`).
3. `X-Related-Account-Id` (needs a customer): the platform's end-user id (letters, digits, `_ . : @ -`,
   ≤200). The related account row is created on first sight.
4. The results are written as server-side claims (`ResolvedCustomerId`, `ResolvedRelatedAccountId`,
   `ResolvedWorkspaceId`); clients cannot set them. `CallerIdentity.FromClaims` reads them back.

Result: handlers receive a trustworthy `DataScope` and never trust ids from the body.

---

## 7. Knowledge base (RAG) in detail

**Indexing** (`RagIndexingService`): upload → SHA-256 hash → `RagDocument(Pending)` → extract text
(`.txt`, `.md`, dispatcher by type) → chunk (≈800 tokens, ≈100 overlap) → embed with the default RAG
`AiModel` (embedding dimension is global) → store chunks with the vector and the document's
`WorkspaceId` / `RelatedAccountId` → `Completed` or `Failed(error)`. **Rebuild** deletes old chunks and
re-runs the pipeline. **Editing** a document (descriptive fields, and for an admin its workspace) never
re-embeds; moving a document updates the document and all its chunks in one transaction and drops the
related account.

**Search** (`RagSearchService`): embed the question, cosine similarity (`VECTOR_DISTANCE`) over chunks
filtered by `DataScope.SearchableChunks()` and optionally `docType` / `key`, top-K (default 5, 1–20),
blended with a keyword score (hybrid). **Optional rerank stage:** when `RAG:RetrievalSufficiency:Enabled`
is true and a model of kind `Reranking` is
assigned to `UsageFeature.Reranking`, the best candidates go to the native rerank HTTP endpoint through
`IRagRerankService`. The returned scores are 0–1; successful reranking discards hits scoring below 0.3,
which can leave no hits, and retained hits carry `RerankScore`. Failure retains the hybrid order without
this filter. Token-reported calls are billed; missing token usage or search-unit billing requires manual
reconciliation. See `docs/Reranking.md`.

**Chat** (`ChatAgentService`, Microsoft Agents SDK `AIAgent`): system prompt = base text + applicable
instructions (`ApplicableInstructions` + selection) → retrieved chunks merged into an augmented user
message → model answer. The conversation is an `AiChatSession` persisted server-side; the client holds
only the `conversationId`, and only the account that started it can continue it. Variants: `send`,
`send-with-files` (attachments are model input, not indexed), `voice` (STT → chat → TTS), `useRag=false`
(instructions only).

**Instruction types:** one per `RagDocType`; `IsSystematic` marks the message template; `Key` partitions
instructions for image tasks (one key per analysis job).

---

## 8. Money: pricing, credit and the ledger

(Full detail in `docs/Financial-Ledger.md`.) A call can bill tokens, images, audio minutes, characters or **video seconds** (`TokenUsageInput.VideoSeconds` × the price of the job's resolution, from the model's `VideoPrices`, else its `PricePerVideoSecondUsd`).

- **Append-only ledger.** No field is the source of truth alone: every movement inserts an immutable
  `LedgerTransaction`; `LedgerAccount.BalanceToman` is a cached aggregate and must always equal the sum.
- **Pricing** (`PricingEngine`): `costUsd = (input−cached)×inPrice + cached×cachedPrice + output×outPrice`,
  `chargeToman = max(costUsd × fx × M, floorToman, fx × floorUsd)`; `M` is the feature multiplier and the
  customer's `Multiplier` scales the legacy USD path. Missing FX/pricing configuration fails fast (no silent
  fallback).
- **Charging** (`CreditLedgerService.ChargeAsync`): idempotency check → single-statement conditional debit
  (`WHERE Balance >= amount`) → insert `UsageRecord` + `LedgerTransaction` in one transaction. Outcomes:
  `Success`, `InsufficientBalance`, `DuplicateIgnored`. Callers pass an idempotency key
  (e.g. `imagegen:{requestId}`) so retries never double-charge. Top-ups use the payment reference as key.
- **Handler template:** pre-check credit (`CreditGuard`, honoring `StopOnInsufficientCredit`) → call the
  model → charge from the real token usage. Admin calls without a customer are never billed.
- **Workspaces do not touch money.** Billing, keys and usage stay per customer; workspace documents used by
  a customer's chat are billed to that customer's calls as usual.
- **Model selection** (`AiModelResolver`): the customer's assignment for the feature, else the global
  default assignment, else an error telling the admin to configure one. The embedding model is chosen via
  `IsDefaultRagModel`.

---

## 9. API surface (summary)

| Area | Routes | Auth |
|---|---|---|
| Admin auth | `POST admin/auth/login` | public |
| Workspaces | `GET/POST admin/workspaces`, `PUT/DELETE admin/workspaces/{id}` | JWT admin |
| Customers | `GET/POST admin/customers`, `GET/PUT/DELETE admin/customers/{id}`, `GET admin/customers/{id}/api-keys` | JWT admin |
| API keys | `GET/POST admin/api-keys`, `DELETE admin/api-keys/{id}` | JWT admin |
| AI models | `admin/ai-models` (+ `assignments`, `{id}/active`, `{id}/set-default-rag`) | JWT admin |
| Financial | `admin/financial/{accounts,negative-balances,transactions,usage,fx-rates,topup}` | JWT admin |
| RAG chat | `api/rag/chat/{new-session,send,send-with-files,voice}` | JWT or API key |
| Documents | `api/rag/documents` (`GET`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `POST {id}/rebuild`, `POST search`) | JWT or API key |
| Instructions | `api/rag/instructions` (`GET`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`) | JWT or API key |
| Image | `api/image/ocr` | API key only |
| Image generation / analysis | `api/image-generation`, `api/image-analysis` | JWT or API key |
| Video generation | `api/video-generation` (`options`, `POST`, `GET`, `GET {id}`, `GET {id}/content`, `DELETE {id}`) | JWT or API key |
| Decision making | `api/decisions` (see `docs/Decision-Making.md`) | JWT or API key |
| Speech | `api/speech/{transcribe,synthesize}` | admin JWT (customers use voice chat) |

Every response of a model-using endpoint carries `price` (`toman`, `usd`, exchange rate) when billed to a
customer. Request/response shapes: `docs/RAG-Chat-Guide.md`.

Pipeline (outermost first): swagger → authentication → authorization → endpoint (controllers with the
related-account filter) with middlewares for security headers, invalid-content check (rejects hostile
payloads), request logging and the exception handler that maps exceptions to HTTP codes.

---

## 10. The admin panel (`SiloAI.UI`)

Blazor Server, Persian RTL, Telerik UI for Blazor (grids, dropdowns, text boxes, dialogs, notifications,
loader) on a Bootstrap RTL base. **`DESIGN.md` is the style contract** (tokens in `abstracts/_tokens.scss`,
cards `.card-ai`, buttons, badges, flush grids `.grid-flush`, mono text `.mono`; compiled output
`wwwroot/styles/Site.css` is committed and must be kept in step with the SCSS).

Pages: `/` home, `/dashboard`, `/chat` (customer picker in a bar: `DataScopePicker`), `/knowledge`
(workspace field in the form, saved files in a modal, edit + move), `/rag-instructions` (admin only:
workspace + optional customer in the form, list in a modal), `/workspaces` (admin only: CRUD),
`/customers` (workspace field), `/api-keys`, `/ai-models`, `/financial`, `/image-generation`,
`/video-generation` (admin only: prompt, model-driven options, jobs, player, download),
`/image-analysis`, `/speech`, `/decision-making` (admin only: try decision models), account pages.

Reusable components: `DataScopePicker` (panel-wide customer/account choice, Chat page),
`WorkspaceSelect` (workspace field of a form; `AutoSelectFirst` for new records), `CustomerSelect`
(customer field of a form, optionally limited to one workspace), `Modal`.
`AiApiClient` is a scoped HTTP client that adds the JWT and the scope headers (`X-Customer-Id`,
`X-Related-Account-Id`) from its `CustomerId`/`RelatedAccountId` state; pages that work at workspace level
(Knowledge, Instructions) clear that state on load so a customer picked on the Chat page can never leak
into an upload.

Page checklist when adding an admin page: `@page`, `@attribute [Authorize(Policy = UiPolicies.AdminOnly)]`
if admin-only, Telerik components, `.card-ai` structure, notification + dialog cascades, errors shown with
`ApiErrorMessage.Extract(status, body)`, a sidebar link inside an admin `AuthorizeView`, tests.

---

## 11. Golden invariants (do not break)

1. **Ownership is resolved on the server** (§6). Never accept a customer, account or workspace id from a
   customer's request body to widen access; only an admin may choose a workspace.
2. **Documents live in workspaces; chunks copy the workspace and account of their document.** Anything that
   changes a document's workspace/account must update its chunks in the same transaction.
3. **An instruction's customer must belong to the instruction's workspace.** Moving a customer to another
   workspace moves its customer-limited instructions and its accounts' private documents with it.
4. **A workspace is deleted only when empty** (no customers, documents, instructions).
5. **Money only changes through `ICreditLedgerService`**, with an idempotency key; the ledger is append-only.
6. **No silent pricing fallbacks.** Missing configuration is a deployment error.
7. **Enums are stored**: add members at the end, never renumber.
8. **Migrations stay in the house style** (`.cs` + `.Designer.cs` + snapshot, `tbl_`/`fld_`, explicit index
   names), and the model snapshot must equal the Designer body (a test checks it).
9. **A chat without a customer gets no documents and no instructions.**
10. **Admin pages are admin-only twice:** the page attribute and the sidebar `AuthorizeView`.
11. **A video is billed once, when it is stored** (idempotency key `videogen:{jobId}`); a failed or expired
    job costs nothing, an admin's own jobs are never billed, and a customer can never see another
    customer's job or video.
12. **Run one API instance** while the video worker polls (the worker is in-process).

---

## 12. Tests and how to verify a change

`SiloAI.Tests` (xUnit). Two families:

- **Pure-logic tests** (no database): scope rules on in-memory arrays (`CustomerRelatedAccountTests`,
  `RagInstructionTests`), workspace rules (`WorkspaceTests`), pricing/credit/speech/image handlers with
  fakes, enum contracts, instruction cache, message substitution.
- **Source-contract tests** that read the repository files (they locate the root by `SiloAI.slnx` and do
  nothing when run away from the source tree): the migration exists with its Designer and the Designer
  body equals the snapshot; money entities carry no workspace; the workspaces API is JWT-only; admin pages
  have the policy attribute and their sidebar links sit inside an admin `AuthorizeView`; the forms contain
  the workspace/customer fields inside the form card before the list modal.

Run: `dotnet build` then `dotnet test`. When you change scope or ownership rules, change the pure rule
first, then the handler, then the UI, and add tests at each level. There is no database-backed test
project: handler logic that needs EF is kept thin and delegates decisions to pure rules.

---

## 13. Where to find things (quick reference)

| Need | File |
|---|---|
| Who sees which RAG data | `SiloAI.Application.Shared/Features/RelatedAccounts/RelatedAccountRules.cs` |
| Workspace rules | `SiloAI.Application.Shared/Features/Workspaces/WorkspaceRules.cs` |
| Instruction / metadata rules | `SiloAI.Application.Shared/Features/RagInstructions/RagInstructionRules.cs` |
| Caller identity and context | `SiloAI.Application.Shared/Contracts/Customers/ICustomerContext.cs`, `SiloAI.Api/Infrastructure/*` |
| Resolve customer/account/workspace | `SiloAI.Application.Api/Features/RelatedAccounts/RelatedAccountResolver.cs` |
| Workspace CRUD | `SiloAI.Application.Api/Features/Workspaces/WorkspaceHandlers.cs`, `SiloAI.Api/Controllers/WorkspacesController.cs`, `SiloAI.UI/Pages/Workspaces.razor` |
| Document handlers | `SiloAI.Application.Api/Features/RagDocuments/*` |
| Instruction handlers | `SiloAI.Application.Api/Features/RagInstructions/*` |
| Customer handlers | `SiloAI.Application.Api/Features/Customer/*` |
| Indexing / search / chat | `SiloAI.Agent/Rag/*`, `SiloAI.Agent/Chat/*` |
| Decision making | `docs/Decision-Making.md`; `SiloAI.Agent/DecisionMaking/*`, `SiloAI.Application.Api/Features/DecisionMaking/*` |
| Retrieval sufficiency | `docs/Retrieval-Sufficiency.md`; `SiloAI.Agent/Rag/Sufficiency/*` |
| Reranking of search results | `docs/Reranking.md`; `SiloAI.Agent/Rag/LlmRagRerankService.cs`, `RerankInvoker.cs`, `SiloAI.Application.Shared/Features/Rag/RerankRules.cs` |
| Pricing and ledger | `SiloAI.Application.Api/Services/*` |
| Video generation | `docs/Video-Generation.md`; `SiloAI.Application.Api/Services/Video*.cs`, `Features/VideoGeneration/*`, `SiloAI.Agent/VideoGeneration/*` |
| Entities, context, migrations | `SiloAI.Domains/*` |
| Design system | `DESIGN.md`, `SiloAI.UI/wwwroot/styles/*` |
| Tests | `SiloAI.Tests/*` |

## RAG retrieval sufficiency

`RAG:RetrievalSufficiency:Enabled` centrally controls reranking for shared searches and decision-model
evaluation of evidence in RAG chat. It defaults to off when absent; the API's checked-in configuration
enables it. Requests cannot override it. See [Retrieval sufficiency](docs/Retrieval-Sufficiency.md).

## RAG chat reranking

Both `api/rag/chat/send` and `api/rag/chat/send-with-files` use the same scoped RAG search and rerank
results when the central setting is enabled and a reranking model is assigned. Instructions-only chats
do not retrieve or rerank. See [Reranking](docs/Reranking.md) for configuration, fallback behavior and billing.
