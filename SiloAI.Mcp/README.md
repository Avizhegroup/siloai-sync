# MCP Server

This README was created using the C# MCP server project template.
It demonstrates how you can easily create an MCP server using C# and run it as an ASP.NET Core web application.

The MCP server is built as a self-contained application and does not require the .NET runtime to be installed on the target machine.
However, since it is self-contained, it must be built for each target platform separately.
By default, the template is configured to build for:
* `win-x64`
* `win-arm64`
* `osx-arm64`
* `linux-x64`
* `linux-arm64`
* `linux-musl-x64`

If you require more platforms to be supported, update the list of runtime identifiers in the project's `<RuntimeIdentifiers />` element.

## SiloAI knowledge-base tools

This server exposes the SiloAI RAG knowledge base to any MCP client
(Claude, ChatGPT, GitHub Copilot, ...):

| Tool | What it does |
|------|--------------|
| `search_knowledge_base` | Semantic search over the caller's documents. Returns passages with file name, similarity and `documentId`. |
| `read_knowledge_document` | Reads one document chunk by chunk (paged) for more context around a search hit. |

The tools do not touch the database: they forward to `SiloAI.Api` (`POST api/rag/documents/search`,
`GET api/rag/documents/{id}`) with the caller's own API key, so workspace / related-account isolation, API-key
validation and billing rules are exactly those of the API.

**Configuration** (`appsettings.json`, section `SiloApi`): `BaseUrl` (default `http://localhost:5300/`), `TimeoutSeconds`,
and optionally `DefaultApiKey` / `DefaultRelatedAccountId` (use user-secrets or environment variables, see the guide).
Production uses `https://mcp-av.pineai.ir/` and forwards to `https://ai-api.pineai.ir/`.

**Credentials** are read from each MCP request: `X-Api-Key: <key>` or `Authorization: Bearer <key>`, plus the optional
`X-Related-Account-Id`.

Full client setup (Claude, ChatGPT, Copilot) is in [`docs/MCP-Integration-Guide.md`](../docs/MCP-Integration-Guide.md).

## Developing locally

To test this MCP server from source code (locally), you can configure your IDE to connect to the server using localhost.

```json
{
  "servers": {
    "SiloAI.Mcp": {
      "type": "http",
      "url": "https://localhost:5277"
    }
  }
}
```

Refer to the VS Code or Visual Studio documentation for more information on configuring and using MCP servers:

- [Use MCP servers in VS Code](https://code.visualstudio.com/docs/copilot/chat/mcp-servers)
- [Use MCP servers in Visual Studio](https://learn.microsoft.com/visualstudio/ide/mcp-servers)

## Testing the MCP Server

Once configured with a valid SiloAI API key, you can ask Copilot Chat to search the knowledge base and use the `search_knowledge_base` tool on the `SiloAI.Mcp` MCP server.

## Known issues

1. When using VS Code, connecting to `https://localhost:5277` fails.
  * This is related to using a self-signed developer certificate, even when the certificate is trusted by the system.
  * Connecting with `http://localhost:6198` succeeds.
  * See [Cannot connect to MCP server via SSE using trusted developer certificate (microsoft/vscode#248170)](https://github.com/microsoft/vscode/issues/248170) for more information.

## More information

ASP.NET Core MCP servers use the [ModelContextProtocol.AspNetCore](https://www.nuget.org/packages/ModelContextProtocol.AspNetCore) package from the MCP C# SDK. For more information about MCP:

- [Official Documentation](https://modelcontextprotocol.io/)
- [Protocol Specification](https://spec.modelcontextprotocol.io/)
- [GitHub Organization](https://github.com/modelcontextprotocol)
- [MCP C# SDK](https://csharp.sdk.modelcontextprotocol.io/)

## Connecting Claude and ChatGPT

Claude and ChatGPT connectors cannot send headers, so this server includes a small OAuth 2.1 sign-in
(`/.well-known/oauth-*`, `/oauth/register`, `/oauth/authorize`, `/oauth/token`): the user pastes a SiloAI API key
once, and the connector gets an encrypted token. Header-based clients (`X-Api-Key`, `Authorization: Bearer <key>`)
keep working. Endpoint: `https://<host>/mcp`. ChatGPT additionally gets the `search` / `fetch` tool pair it expects.
Setup, configuration (`OAuth` section, `KeysPath`) and security notes: [`docs/MCP-Integration-Guide.md`](../docs/MCP-Integration-Guide.md).

## Logging

Serilog writes to the console, to Seq (`Seq:ServerUrl`, default `http://localhost:5341`) and optionally to a rolling file
(`McpLogging:FilePath`). Each request produces an HTTP summary line plus one event per MCP message (method, tool,
arguments, client name), tagged with the authentication method and a one-way key fingerprint. API keys and tokens are
never logged. Details, settings and sample Seq queries: [`docs/MCP-Integration-Guide.md`](../docs/MCP-Integration-Guide.md), section 7.

