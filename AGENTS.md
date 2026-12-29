# AGENTS.md

## Scope

These instructions apply to the entire repository. Use the nearest nested `AGENTS.md` if one is added later; it takes precedence for its subtree.

## Repository overview

SiloAI is a multi-tenant AI platform built with C#, ASP.NET Core, Entity Framework Core, Blazor Server, and Microsoft Agents/RAG libraries.

- `SiloAI.Domains`: EF Core entities, `AiApiContext`, migrations, and the model snapshot.
- `SiloAI.Application.Shared`: public DTOs, MediatR messages, contracts, exceptions, and pure domain rules.
- `SiloAI.Application.Api`: MediatR handlers and application services.
- `SiloAI.Agent`: chat, RAG, OCR, image, video, speech, embeddings, reranking, and decision-making implementations.
- `SiloAI.Api`: ASP.NET Core controllers, authentication, middleware, filtering, and dependency injection.
- `SiloAI.UI`: RTL/Persian Blazor Server administration UI using Telerik and Bootstrap.
- `SiloAI.Identity.Server` and `SiloAI.Identity.Client`: admin JWT server and client.
- `SiloAI.Mcp`: HTTP MCP knowledge-base tools.
- `SiloAI.Tests`: xUnit pure-logic and source-contract tests.

The main solution is `SiloAI.slnx`. Most projects target .NET 9; `SiloAI.Mcp` targets .NET 10. Keep package versions in `Directory.Packages.props`; do not add versions to individual project files.

## Setup and verification

- Restore and build: `dotnet build SiloAI.slnx`
- Run tests: `dotnet test SiloAI.slnx`
- Run the API: `dotnet run --project SiloAI.Api`
- Run the UI: `dotnet run --project SiloAI.UI`
- Run the MCP server locally: `dotnet run --project SiloAI.Mcp --launch-profile http`
- Run the smallest relevant project build or test set while iterating, then run the solution-level command before completion.

Do not commit API keys, customer secrets, database passwords, or generated credential values. Use configuration or user secrets for local secrets.

## Change workflow

1. Read the directly related implementation and tests before editing.
2. Follow existing CQRS and layering boundaries:
   - UI calls HTTP APIs; it does not reference `SiloAI.Application.Api` handlers.
   - MediatR message types live in `SiloAI.Application.Shared`.
   - Handlers live in `SiloAI.Application.Api/Features`.
   - Controllers must stay thin: resolve route/user values, send the MediatR message, and map missing results to `404`.
3. Put rules shared by the UI and API in `SiloAI.Application.Shared` and test them as pure logic.
4. Make ownership and scope decisions on the server. Never accept a customer, workspace, or related-account ID from a customer request to widen access.
5. Preserve database names and migration conventions. Tables use `tbl_<Name>`, columns use `fld_<Name>`, and indexes use explicit names such as `IX_tbl_X_fld_Y` or `UX_...`.
6. Add or update xUnit coverage for behavior and ownership changes. Use source-contract tests for repository invariants that cannot require a database.
7. Build and test the affected project, then the solution.

## C# conventions

- Nullable reference types and implicit usings are enabled.
- Prefer the existing `GlobalUsings.cs` declarations and project patterns.
- Handlers throw `BadRequestException`, `NotFoundException`, or `SiloValidationException`; let `AppExceptionHandlerMiddleware` map exceptions.
- A handler may return `null` or `false` for a missing result; the controller then returns `404 { message }`.
- Preserve existing type safety and async patterns. Do not introduce unnecessary casts or silent fallbacks.
- Keep migrations as a `.cs`, `.Designer.cs`, and updated `AiApiContextModelSnapshot.cs` set. The Designer body must match the snapshot body.

## Domain invariants

- A customer belongs to exactly one workspace.
- RAG documents belong to workspaces, optionally to one related account within a workspace.
- RAG instruction limitations must refer to a customer in the same workspace.
- API keys and financial accounts belong to customers, not workspaces.
- A chat or lookup with no authenticated customer has no documents and no instructions.
- Never accept ownership identifiers from customer input to bypass server-side resolution.
- Money changes only through `ICreditLedgerService`, using an idempotency key. The ledger is append-only.
- Missing pricing configuration is a deployment error, never a silent fallback.
- Enums stored in the database are append-only; never renumber existing values.
- A workspace may be deleted only when it has no customers, documents, or instructions.
- Admin pages require both authorization in the page and the admin-only sidebar `AuthorizeView`.

## UI conventions

- The UI is Persian, right-to-left, and uses Telerik UI for Blazor plus Bootstrap.
- For all visual work, follow `DESIGN.md` and the existing styles under `SiloAI.UI/wwwroot/styles`.
- Use CSS custom properties for UI tokens; do not add unrelated hex values in Razor or C# page files.
- Preserve RTL behavior with logical CSS properties where possible.

## RAG and AI conventions

- Treat document workspace/account ownership and chunk copies as one transactional unit.
- Keep server-side resolution for workspace, customer, and related account on every RAG request.
- Instructions-only chats must not perform RAG retrieval or reranking.
- Reranking configuration and fallback behavior are documented in `docs/Reranking.md`.
- Retrieval sufficiency (optional) is documented in `docs/Retrieval-Sufficiency.md`; keep the tool's results identical to what gets evaluated, and keep its prompt in `SiloAI.Agent/Contents/Instructions/Decision`.
- Decision making is documented in `docs/Decision-Making.md`. Customer-facing callers send `DecisionCommand` (it bills); `IDecisionService` alone does not. A decision model serves only the `DecisionMaking` feature.
- Agent prompt instructions live in `SiloAI.Agent/Contents/Instructions`; knowledge and prompt-loading behavior must remain isolated from customer code or ownership data.
- Use `docs/RAG-mechanism.md` for the repository architecture guide and `docs/RAG-Chat-Guide.md` for external RAG integration.

## Testing

`SiloAI.Tests` uses xUnit.

- Pure-logic tests cover scope rules, workspaces, instructions, pricing, credits, and message substitution.
- Source-contract tests verify migrations, authorization, UI structure, and repository invariants without a database.
- For scope or ownership changes, update the pure rule first, then the handler, UI, and tests.
- Run `dotnet test` after ownership, migration, or source-contract changes even if no database is available.

## Key locations

- Domain ownership and entities: `SiloAI.Domains/Entities`
- Scope rules: `SiloAI.Application.Shared/Features/RelatedAccounts/RelatedAccountRules.cs`
- Workspace rules: `SiloAI.Application.Shared/Features/Workspaces/WorkspaceRules.cs`
- Instruction rules: `SiloAI.Application.Shared/Features/RagInstructions/RagInstructionRules.cs`
- Request identity: `SiloAI.Application.Shared/Contracts/Customers/ICustomerContext.cs`
- RAG search and chat: `SiloAI.Agent/Rag`, `SiloAI.Agent/Chat`
- Reranking: `SiloAI.Agent/Rag/LlmRagRerankService.cs`, `SiloAI.Agent/Rag/RerankInvoker.cs`
- Decision making: `SiloAI.Agent/DecisionMaking`, `SiloAI.Application.Api/Features/DecisionMaking`, `SiloAI.Application.Shared/Features/DecisionMaking`
- Retrieval sufficiency: `SiloAI.Agent/Rag/Sufficiency`
- Pricing and ledger: `SiloAI.Application.Api/Services`, `docs/Financial-Ledger.md`
- UI design system: `DESIGN.md`, `SiloAI.UI/wwwroot/styles`
- Tests: `SiloAI.Tests`
