# MCP Integration Guide — use the SiloAI knowledge base from Claude, ChatGPT and Copilot

`SiloAI.Mcp` is a [Model Context Protocol](https://modelcontextprotocol.io/) server. Add it to an LLM client and the
model can search your RAG documents (the ones uploaded through `POST /api/rag/documents`, see
[RAG-Chat-Guide.md](RAG-Chat-Guide.md)) by itself, then answer from them.

## 1. How it works

```
LLM client (Claude / ChatGPT / Copilot)
        │  MCP over HTTPS   (OAuth sign-in, or X-Api-Key / Authorization: Bearer <key>)
        ▼
SiloAI.Mcp  ── forwards the caller's SiloAI API key ──►  SiloAI.Api
                                                          POST api/rag/documents/search
                                                          GET  api/rag/documents/{id}
```

* The MCP server has **no database and no rules of its own**. Retrieval, API-key validation, workspace and
  related-account isolation are the API's (RAG-Chat-Guide, sections 4 and 7). A key can only ever reach its own
  workspace's documents (plus the related account's own, when `X-Related-Account-Id` is sent).
* **Claude and ChatGPT connectors cannot send custom headers** — they only support OAuth (or no auth). So the server
  contains a small OAuth 2.1 authorization server: the user is sent to a sign-in page on the MCP host, pastes a
  SiloAI API key, and the connector receives an encrypted access/refresh token that carries that key. Clients that
  can send headers (VS Code / Copilot, Claude Code, scripts) keep using the key directly. Both paths end in the same
  tools and the same API calls.

## 2. Tools

| Tool | Parameters | Returns |
|------|------------|---------|
| `search_knowledge_base` | `query` (required), `resultCount` 1–20 (default 5), `docType` (`GeneralChat`, `Report`, `PageAgent`, `Support`), `key` | `results[]`: `fileName`, `category`, `chunkIndex`, `similarity`, `content`, `documentId` |
| `read_knowledge_document` | `documentId`, `startChunk` (default 0), `chunkCount` 1–50 (default 20) | the document's chunks in order, `totalChunks`, `hasMore` |

For ChatGPT (deep research / company knowledge expects exactly these two names) the server also exposes:

| Tool | Parameters | Returns |
|------|------------|---------|
| `search` | `query` | JSON text `{"results":[{"id","title","url","text"}]}`, one entry per document (best passage as `text`) |
| `fetch` | `id` (an `id` from `search`) | JSON text `{"id","title","text","url","metadata"}` with the whole document |

Turn them off with `Mcp:EnableChatGptTools=false` if you only want the first two tools. All four tools are read-only.

Errors reach the model as readable messages: missing/invalid key (401), exhausted credit (402), bad input (400),
unknown document (404), API unreachable / timeout.

## 3. Run it

Configuration (`SiloAI.Mcp/appsettings.json`, section `SiloApi`):

| Setting | Default | Meaning |
|---------|---------|---------|
| `BaseUrl` | `http://localhost:5300/` | Address of `SiloAI.Api`. |
| `TimeoutSeconds` | `30` | Timeout of one API call. |
| `DefaultApiKey` | empty | Fallback key when a client sends none. **Every caller then reads that key's customer data** — use only for a private single-customer server, and set it with user-secrets or the environment variable `SiloApi__DefaultApiKey`, never in a committed file. |
| `DefaultRelatedAccountId` | empty | Fallback `X-Related-Account-Id`, used only together with `DefaultApiKey`. |

Sign-in (OAuth) settings, section `OAuth`:

| Setting | Default | Meaning |
|---------|---------|---------|
| `PublicBaseUrl` | derived from the request | Public HTTPS address without trailing slash, e.g. `https://mcp-av.pineai.ir`. It is the OAuth issuer; set it in production. |
| `KeysPath` | default Data Protection store | Folder that keeps the encryption keys of the tokens. **Set it in production** and give the app-pool identity write access, otherwise every restart / recycle signs everybody out. |
| `AccessTokenMinutes` / `RefreshTokenDays` | `60` / `30` | Token lifetimes. After the refresh token expires the user signs in again. |
| `AllowedRedirectHosts` / `AllowedRedirectSchemes` | empty (= any) | Where a connector may send the user back to. Clients register themselves, so keep these lists tight (production file allows claude.ai, claude.com, chatgpt.com, vscode.dev, localhost and the vscode / cursor / windsurf schemes). |

`Mcp:EnableChatGptTools` (default `true`) switches the `search` / `fetch` tools.

```bash
dotnet run --project SiloAI.Mcp --launch-profile http   # http://localhost:6198
```

### Production deployment on IIS

The production MCP endpoint is `https://mcp-av.pineai.ir/mcp` (the root `https://mcp-av.pineai.ir/` answers too).
`https://mcp-av.pineai.ir/health` returns `{"status":"ok"}` and is the quickest reachability check. Production configuration allows this host and forwards
knowledge-base requests to `https://ai-api.pineai.ir/`. Override the API URL with the `SiloApi__BaseUrl` environment
variable if necessary. Keep `DefaultApiKey` unset on this public server.

1. Point the DNS record for `mcp-av.pineai.ir` to the IIS server and allow HTTPS traffic on port 443.
2. Install IIS and the .NET 10 Hosting Bundle on the server. The ASP.NET Core Module is required even for the
   self-contained executable. Set the site's application pool to **No Managed Code**.
3. Publish the project for Windows x64, for example:

   ```powershell
   dotnet publish .\SiloAI.Mcp\SiloAI.Mcp.csproj -c Release -r win-x64
   ```

   Copy the contents of `SiloAI.Mcp\bin\Release\net10.0\win-x64\publish` to a dedicated IIS site directory,
   including the generated `web.config` and `appsettings.Production.json`. Grant the application-pool identity read
   and execute access. The generated `web.config` uses out-of-process hosting for the single-file executable.
4. Create an IIS site pointing to that directory. Add an HTTPS binding for `mcp-av.pineai.ir` on port 443 with a
   valid certificate for that hostname (use SNI if sharing the IP and port). Configure HTTP-to-HTTPS redirection at
   IIS or the edge if HTTP access is enabled. Make sure the application runs in the Production environment.
5. Create the folder from `OAuth:KeysPath` (production file: `C:\inetpub\silo-mcp-keys`) and grant the application-pool
   identity (`IIS AppPool\<pool name>`) **modify** rights. Back it up with the site: it holds the key ring that
   decrypts issued tokens.
6. Confirm the server can reach `https://ai-api.pineai.ir/`, then connect an MCP client to the production endpoint
   with its own API key. DNS, certificate installation, firewall rules and the IIS binding are server-side steps;
   publishing the files alone does not configure them.

## 4. Credentials

Create a SiloAI API key for the customer (same key as for `/api/rag/chat`). A client can authenticate in three ways:

1. **OAuth sign-in (Claude, ChatGPT, any connector UI)** — the client discovers the sign-in itself; the user pastes the
   API key (and optionally a related account id) once on the page `https://mcp-av.pineai.ir/oauth/authorize`.
2. `X-Api-Key: <key>` header.
3. `Authorization: Bearer <key>` header.

With 2 or 3 the optional `X-Related-Account-Id: <your end-user id>` header adds that user's private documents.
A request with none of these is answered `401` with a `WWW-Authenticate` header that starts the OAuth flow.

## 5. Add it to a client

**Claude (claude.ai / Claude Desktop / mobile):** Settings → Connectors → *Add custom connector* → URL
`https://mcp-av.pineai.ir/mcp`. Leave the OAuth client fields empty (the client registers itself). Press *Connect*,
paste your SiloAI API key on the SiloAI page, *Allow access*. Enable the connector in the conversation.

**ChatGPT:** enable *Developer mode* (Settings → Security / Apps & Connectors; on Business, Enterprise and Edu plans
an admin enables it for the workspace), then create an app / connector from a remote MCP server: URL
`https://mcp-av.pineai.ir/mcp`, authentication **OAuth**. Complete the SiloAI sign-in when asked. Plus/Pro accounts
get read-only custom connectors — all tools here are read-only, so they work. Select the connector under the *Developer
mode* tool in a conversation, or use it from deep research.

**VS Code / GitHub Copilot** (`.vscode/mcp.json`) — with the key:

```json
{
  "inputs": [{ "type": "promptString", "id": "silo-key", "description": "SiloAI API key", "password": true }],
  "servers": {
    "siloai": {
      "type": "http",
      "url": "https://mcp-av.pineai.ir/mcp",
      "headers": { "X-Api-Key": "${input:silo-key}" }
    }
  }
}
```

Without the `headers` block VS Code starts the OAuth sign-in instead.

**Claude Code:**

```bash
claude mcp add --transport http siloai https://mcp-av.pineai.ir/mcp --header "X-Api-Key: <key>"
# or, to sign in through the browser instead of passing the key:
claude mcp add --transport http siloai https://mcp-av.pineai.ir/mcp
```

A private, single-customer server can still use `SiloApi:DefaultApiKey` (section 3) so clients need no sign-in; keep
such a server off the public internet.

## 6. Security notes

* Tokens are encrypted and authenticated with ASP.NET Core Data Protection; the server stores nothing. The API key
  inside is only readable with the key ring in `OAuth:KeysPath`. **Revoking the API key in SiloAI immediately cuts a
  connector's access** (the next call is answered `401`), whatever the token's remaining lifetime.
* Authorization codes are single-use (memory of one process — run one instance, or add a shared cache first), valid
  5 minutes and need PKCE (S256). The sign-in page cannot be framed and shows which address the user will be sent back to.
* Only the redirect hosts / schemes in `OAuth:AllowedRedirect*` can register, so a stranger's app cannot ask your
  users for their key.
* Do not log the `Authorization` or `X-Api-Key` headers at the proxy (the application itself never logs them, see section 7).

## 7. Logging (Serilog + Seq)

The server writes structured logs with Serilog to the console, to [Seq](https://datalust.co/seq) and (optionally) to a
rolling file. Every received request is logged at two levels:

| Event | What it contains |
|-------|------------------|
| **HTTP summary** (one per request) | `RequestMethod`, `RequestPath`, `StatusCode`, `Elapsed`, `ClientIp`, `UserAgent`, `RequestHost`, and for MCP calls `McpMethod`, `ToolName`, `AuthMethod`, `KeyFingerprint`. The query string is never logged. |
| **`MCP <method> received`** (one per JSON-RPC message) | `McpMethod` (`initialize`, `tools/list`, `tools/call`, ...), `McpRequestId`, `ToolName`, `McpClient` (name/version from `initialize`, which tells Claude, ChatGPT and VS Code apart) and `Arguments` (e.g. the search query, truncated). `notifications/*` and `ping` are Debug. |
| **Tool results** | `search_knowledge_base returned N passages ... in X ms`, `read_knowledge_document ...`, `search` / `fetch` equivalents. |
| **Calls to SiloAI.Api** | Debug on success; Warning with status code, elapsed time and the API's error message on failure or timeout. |
| **OAuth sign-in** | client registered, sign-in page shown, key accepted / rejected / API unreachable, tokens issued, rejected codes and refresh tokens. |

`AuthMethod` is `api-key-header`, `bearer-api-key`, `oauth-token`, `default-key`, `invalid-token` or `none`.
A `401` on a request with `AuthMethod=none` is normal: it is how a client learns it must sign in.

**What is never logged:** API keys, OAuth access / refresh tokens, authorization codes, header values, the sign-in form.
A caller is identified by `KeyFingerprint` — the first 8 hex characters of SHA-256 of the key — so you can follow one
customer across events or spot a rejected key without storing the key. Tool arguments (search queries) *are* logged,
truncated; set `McpLogging:LogToolArguments=false` to log only argument names.

Settings:

| Setting | Default | Meaning |
|---------|---------|---------|
| `Serilog:MinimumLevel` | `Information` (Development: `Debug`) | Levels and per-namespace overrides, standard Serilog configuration. |
| `Seq:ServerUrl` | `http://localhost:5341` | Seq ingestion URL. Empty = no Seq. Production: set `Seq__ServerUrl` in the environment. |
| `Seq:ApiKey` | empty | Seq API key (optional). Use user-secrets or `Seq__ApiKey`, never a committed file. |
| `McpLogging:FilePath` | empty (Production: `logs/silo-mcp-.log`) | Rolling daily file, 14 files kept. The app-pool identity needs write access to the folder. |
| `McpLogging:LogToolArguments` / `MaxValueLength` | `true` / `200` | Whether and how much of a tool call's arguments is logged. |

Every event carries `Application=SiloAI.Mcp` and `Environment`. If Seq is down the server keeps running; events for
that period are dropped from Seq (the console and file still have them).

Run Seq locally with `docker run -d --name seq -e ACCEPT_EULA=Y -p 5341:80 datalust/seq`, then open
`http://localhost:5341`. Useful Seq queries:

```
McpMethod = 'tools/call'                                   -- every tool call
select count(*) from stream where ToolName is not null group by ToolName
select count(*) from stream where @Message like 'search_knowledge_base returned%' group by KeyFingerprint
StatusCode >= 400 and AuthMethod <> 'none'                 -- real failures, not first-contact 401s
@Message like 'OAuth sign-in%rejected%'                    -- wrong keys typed on the sign-in page
```

Behind IIS the client address is the real one only if the forwarded headers are processed (the ASP.NET Core Module
does this for out-of-process hosting). Behind a CDN or proxy, check `ClientIp`; if it shows the proxy, enable
forwarded headers for that proxy.

## 8. Try it

Ask the model: *"Search the knowledge base for how serial numbers are registered and summarise it, citing the file
names."* It should call `search_knowledge_base` (or `search` in ChatGPT) and answer from the returned passages.

Checks without an AI client:

* `https://mcp-av.pineai.ir/health` → `{"status":"ok"}`
* `https://mcp-av.pineai.ir/.well-known/oauth-protected-resource/mcp` and `/.well-known/oauth-authorization-server`
  → JSON documents with your public address
* `SiloAI.Mcp/SiloAI.Mcp.http` — raw MCP calls, plus a call without a key that must answer `401`.
* `npx @modelcontextprotocol/inspector` → Streamable HTTP → `https://mcp-av.pineai.ir/mcp` → *Open Auth Settings* walks
  through the whole sign-in.
