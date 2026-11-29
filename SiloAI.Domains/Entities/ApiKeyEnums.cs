namespace SiloAI.Domains;

/// <summary>What an API key may be used for.</summary>
public enum ApiKeyKind
{
    /// <summary>Day-to-day calls: chat, documents, instructions of its own workspace, usage of its own workspace.</summary>
    Runtime = 0,

    /// <summary>Held by the platform backend only: create/suspend/delete workspaces, issue and revoke keys, read usage.</summary>
    Management = 1
}

/// <summary>Which workspace(s) a key may act on.</summary>
public enum ApiKeyScope
{
    /// <summary>Behaves as before workspaces existed: works on the built-in global workspace. Default for existing keys.</summary>
    Legacy = 0,

    /// <summary>May act on any workspace of its customer; the workspace is named per call in the X-Workspace-Id header.</summary>
    CustomerWide = 1,

    /// <summary>Fixed to one workspace; the header is ignored or must match.</summary>
    WorkspaceBound = 2
}
