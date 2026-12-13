# MCP Integration Guide — use the SiloAI knowledge base from Claude, ChatGPT and Copilot

`SiloAI.Mcp` is a [Model Context Protocol](https://modelcontextprotocol.io/) server. Add it to an LLM client and the
model can search your RAG documents (the ones uploaded through `POST /api/rag/documents`, see
[RAG-Chat-Guide.md](RAG-Chat-Guide.md)) by itself, then answer from them.

## 1. How it works

```
LLM client (Claude / ChatGPT / Copilot)
        │  MCP over HTTP  (X-Api-Key or Authorization: Bearer <key>)
        ▼
SiloAI.Mcp  ── forwards the same credentials ──►  SiloAI.Api
                                                   POST api/rag/documents/search
                                                   GET  api/rag/documents/{id}
```

* The MCP server has **no database and no rules of its own**. Retrieval, API-key validation, workspace and
  related-account isolation are the API's (RAG-Chat-Guide, sections 4 and 7). A key can only ever reach its own
  workspace's documents (plus the related account's own, when `X-Related-Account-Id` is sent).

## 2. Tools

| Tool | Parameters | Returns |
|------|------------|---------|
| `search_knowledge_base` | `query` (required), `resultCount` 1–20 (default 5), `docType` (`GeneralChat`, `Report`, `PageAgent`, `Support`), `key` | `results[]`: `fileName`, `category`, `chunkIndex`, `similarity`, `content`, `documentId` |
| `read_knowledge_document` | `documentId`, `startChunk` (default 0), `chunkCount` 1–50 (default 20) | the document's chunks in order, `totalChunks`, `hasMore` |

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

```bash
dotnet run --project SiloAI.Mcp --launch-profile http   # http://localhost:6198
```

### Production deployment on IIS

The production MCP endpoint is `https://mcp-av.pineai.ir/`. Production configuration allows this host and forwards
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
5. Confirm the server can reach `https://ai-api.pineai.ir/`, then connect an MCP client to the production endpoint
   with its own API key. DNS, certificate installation, firewall rules and the IIS binding are server-side steps;
   publishing the files alone does not configure them.

## 4. Credentials the client must send

Create a SiloAI API key for the customer (same key as for `/api/rag/chat`). The MCP client sends either:

* `X-Api-Key: <key>`, or
* `Authorization: Bearer <key>` (what most connector UIs can send), and optionally
* `X-Related-Account-Id: <your end-user id>` to include that user's private documents.

## 5. Add it to a client

Client UIs change often; the values to enter are always the same: **URL** = your MCP address, **header / bearer
token** = the API key.

**VS Code / GitHub Copilot** (`.vscode/mcp.json`):

```json
{
  "inputs": [{ "type": "promptString", "id": "silo-key", "description": "SiloAI API key", "password": true }],
  "servers": {
    "siloai": {
      "type": "http",
      "url": "https://mcp-av.pineai.ir/",
      "headers": { "X-Api-Key": "${input:silo-key}" }
    }
  }
}
```

**Claude Code:**

```bash
claude mcp add --transport http siloai https://mcp-av.pineai.ir/ --header "X-Api-Key: <key>"
```

**Claude Desktop / claude.ai (custom connector), ChatGPT (developer-mode connector):** add a remote MCP server with the
URL above. If the client lets you set a custom header or a bearer token, enter the API key there. If a client can
send **neither** (some connectors only support OAuth or no auth), use a private deployment with `DefaultApiKey`
set (section 3) and restrict access to it at the network level (VPN / IP allow-list / reverse-proxy auth) — do not
expose a `DefaultApiKey` server publicly.

## 6. Try it

Ask the model: *"Search the knowledge base for how serial numbers are registered and summarise it, citing the file
names."* It should call `search_knowledge_base` and answer from the returned passages. For a raw check use
`SiloAI.Mcp/SiloAI.Mcp.http`.
