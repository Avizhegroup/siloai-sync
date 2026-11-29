using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SiloAI.Api.Auth;
using SiloAI.Api.Infrastructure;
using SiloAI.Application.Shared.Contracts.Customers;

namespace SiloAI.Api.Controllers;

/// <summary>
/// The platform API: what a platform backend (for example SiloAI.Platform) calls with its
/// MANAGEMENT key to create workspaces (its end users) and issue runtime keys. The customer is
/// always the owner of the calling key — it is never a request parameter, so a platform cannot
/// reach another customer's workspaces or keys.
/// </summary>
[ApiController]
[Route("api/platform")]
[Authorize(AuthenticationSchemes = ApiKeyAuthenticationHandler.SchemeName)]
[RequireManagementKey]
public class PlatformController(IMediator mediator, ICustomerContext caller) : ControllerBase
{
    // The resource filter guarantees a management key with a customer before any action runs.
    private int CustomerId => caller.CustomerId!.Value;

    // ---- Workspaces ----

    [HttpGet("workspaces")]
    public async Task<IActionResult> GetWorkspaces([FromQuery] string? status, [FromQuery] string? search, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetWorkspacesQuery { CustomerId = CustomerId, Status = status, Search = search }, cancellationToken));

    [HttpGet("workspaces/{externalId}")]
    public async Task<IActionResult> GetWorkspace(string externalId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetWorkspaceQuery { CustomerId = CustomerId, ExternalId = externalId }, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("workspaces")]
    public async Task<IActionResult> CreateWorkspace([FromBody] CreateWorkspaceRequest request, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new CreateWorkspaceCommand { CustomerId = CustomerId, Body = request }, cancellationToken));

    [HttpPut("workspaces/{externalId}")]
    public async Task<IActionResult> UpdateWorkspace(string externalId, [FromBody] UpdateWorkspaceRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateWorkspaceCommand { CustomerId = CustomerId, ExternalId = externalId, Body = request }, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("workspaces/{externalId}/suspend")]
    public async Task<IActionResult> Suspend(string externalId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetWorkspaceStatusCommand { CustomerId = CustomerId, ExternalId = externalId, Suspend = true }, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("workspaces/{externalId}/resume")]
    public async Task<IActionResult> Resume(string externalId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetWorkspaceStatusCommand { CustomerId = CustomerId, ExternalId = externalId, Suspend = false }, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpDelete("workspaces/{externalId}")]
    public async Task<IActionResult> DeleteWorkspace(string externalId, CancellationToken cancellationToken)
    {
        var found = await mediator.Send(new DeleteWorkspaceCommand { CustomerId = CustomerId, ExternalId = externalId }, cancellationToken);
        return found ? NoContent() : NotFound();
    }

    // ---- Keys (a management key can only issue RUNTIME keys) ----

    [HttpGet("keys")]
    public async Task<IActionResult> GetKeys(CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetPlatformKeysQuery { CustomerId = CustomerId }, cancellationToken));

    [HttpPost("keys")]
    public async Task<IActionResult> IssueKey([FromBody] IssueRuntimeKeyRequest request, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new IssuePlatformKeyCommand { CustomerId = CustomerId, Kind = ApiKeyKind.Runtime, Body = request }, cancellationToken));

    [HttpDelete("keys/{id:int}")]
    public async Task<IActionResult> RevokeKey(int id, CancellationToken cancellationToken)
    {
        var found = await mediator.Send(new RevokePlatformKeyCommand { CustomerId = CustomerId, KeyId = id }, cancellationToken);
        return found ? NoContent() : NotFound();
    }
}

/// <summary>
/// Usage per workspace. A management key sees every workspace of its customer (optionally one of
/// them); a runtime key sees only its own workspace.
/// </summary>
[ApiController]
[Route("api/platform/usage")]
[Authorize(AuthenticationSchemes = ApiKeyAuthenticationHandler.SchemeName)]
[AllowManagementKey]
public class PlatformUsageController(IMediator mediator, ICustomerContext caller) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] string? groupBy,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? workspace,
        CancellationToken cancellationToken)
    {
        if (caller.CustomerId is not { } customerId)
            return Forbid();

        var query = new GetWorkspaceUsageQuery
        {
            CustomerId = customerId,
            From = from,
            To = to,
            GroupBy = groupBy ?? "workspace"
        };

        var key = CallerKey.FromClaims(User);

        if (PlatformAccessRules.IsManagementKey(key))
        {
            // Optional filter by the platform's own workspace id.
            query.WorkspaceExternalId = workspace;
        }
        else
        {
            // A runtime key sees only its own workspace (legacy keys have none).
            if (!caller.IsTenantWorkspace)
                return Forbid();

            query.WorkspaceId = caller.WorkspaceId;
        }

        return Ok(await mediator.Send(query, cancellationToken));
    }
}
