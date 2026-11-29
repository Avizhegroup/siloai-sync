using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SiloAI.Api.Controllers;

/// <summary>Admin UI: workspaces, platform keys and workspace limits of a customer (admin JWT only).</summary>
[ApiController]
[Route("admin/customers/{customerId:int}")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class AdminWorkspacesController(IMediator mediator) : ControllerBase
{
    [HttpGet("workspaces")]
    public async Task<IActionResult> GetWorkspaces(int customerId, [FromQuery] string? status, [FromQuery] string? search, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetWorkspacesQuery { CustomerId = customerId, Status = status, Search = search }, cancellationToken));

    [HttpGet("workspaces/{externalId}")]
    public async Task<IActionResult> GetWorkspace(int customerId, string externalId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetWorkspaceQuery { CustomerId = customerId, ExternalId = externalId }, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("workspaces")]
    public async Task<IActionResult> CreateWorkspace(int customerId, [FromBody] CreateWorkspaceRequest request, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new CreateWorkspaceCommand { CustomerId = customerId, Body = request }, cancellationToken));

    [HttpPut("workspaces/{externalId}")]
    public async Task<IActionResult> UpdateWorkspace(int customerId, string externalId, [FromBody] UpdateWorkspaceRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateWorkspaceCommand { CustomerId = customerId, ExternalId = externalId, Body = request }, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("workspaces/{externalId}/suspend")]
    public async Task<IActionResult> Suspend(int customerId, string externalId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetWorkspaceStatusCommand { CustomerId = customerId, ExternalId = externalId, Suspend = true }, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("workspaces/{externalId}/resume")]
    public async Task<IActionResult> Resume(int customerId, string externalId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetWorkspaceStatusCommand { CustomerId = customerId, ExternalId = externalId, Suspend = false }, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpDelete("workspaces/{externalId}")]
    public async Task<IActionResult> DeleteWorkspace(int customerId, string externalId, CancellationToken cancellationToken)
    {
        var found = await mediator.Send(new DeleteWorkspaceCommand { CustomerId = customerId, ExternalId = externalId }, cancellationToken);
        return found ? NoContent() : NotFound();
    }

    [HttpGet("workspace-usage")]
    public async Task<IActionResult> GetUsage(
        int customerId,
        [FromQuery] string? groupBy,
        [FromQuery] Guid? workspaceId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetWorkspaceUsageQuery
        {
            CustomerId = customerId,
            WorkspaceId = workspaceId,
            From = from,
            To = to,
            GroupBy = groupBy ?? "workspace"
        }, cancellationToken));

    [HttpGet("platform-keys")]
    public async Task<IActionResult> GetKeys(int customerId, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetPlatformKeysQuery { CustomerId = customerId }, cancellationToken));

    /// <summary>Admin may issue any kind of key (Management included); revoke with DELETE admin/api-keys/{id}.</summary>
    [HttpPost("platform-keys")]
    public async Task<IActionResult> IssueKey(int customerId, [FromBody] CreatePlatformKeyRequest request, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new IssuePlatformKeyCommand { CustomerId = customerId, Kind = request.Kind, Body = request }, cancellationToken));

    [HttpPut("workspace-defaults")]
    public async Task<IActionResult> UpdateDefaults(int customerId, [FromBody] UpdateCustomerWorkspaceDefaultsCommand command, CancellationToken cancellationToken)
    {
        command.CustomerId = customerId;
        var found = await mediator.Send(command, cancellationToken);
        return found ? NoContent() : NotFound();
    }
}

/// <summary>Admin UI: every workspace of every customer (for the workspace picker).</summary>
[ApiController]
[Route("admin/workspaces")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class AdminAllWorkspacesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetWorkspacesQuery(), cancellationToken));
}
