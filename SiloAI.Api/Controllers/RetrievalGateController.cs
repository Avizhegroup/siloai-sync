using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SiloAI.Api.Controllers;

/// <summary>Pre-retrieval gate settings and report: admin (JWT with the Admin role) only.</summary>
[ApiController]
[Route("admin/retrieval-gate")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = AdminRolePolicy)]
public class RetrievalGateController(IMediator mediator) : ControllerBase
{
    /// <summary>Accepts both role claim types, like the UI's AdminOnly policy.</summary>
    public const string AdminRolePolicy = "AdminRole";

    [HttpGet("settings")]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetRetrievalGateSettingsQuery(), cancellationToken));

    [HttpPut("settings")]
    public async Task<IActionResult> Save([FromBody] SaveRetrievalGateSettingCommand command, CancellationToken cancellationToken)
        => Ok(await mediator.Send(command, cancellationToken));

    [HttpDelete("settings/{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        => await mediator.Send(new DeleteRetrievalGateSettingCommand { Id = id }, cancellationToken)
            ? NoContent()
            : NotFound(new { message = "تنظیم یافت نشد." });

    [HttpGet("report")]
    public async Task<IActionResult> Report([FromQuery] int? workspaceId, [FromQuery] int days = 30, CancellationToken cancellationToken = default)
        => Ok(await mediator.Send(new GetRetrievalGateReportQuery { WorkspaceId = workspaceId, Days = days }, cancellationToken));
}
