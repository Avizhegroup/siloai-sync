using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SiloAI.Api.Controllers;

/// <summary>Workspace management: admin (JWT) only. API keys never manage workspaces.</summary>
[ApiController]
[Route("admin/workspaces")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class WorkspacesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetAllWorkspacesQuery(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateWorkspaceCommand command, CancellationToken cancellationToken)
        => Ok(await mediator.Send(command, cancellationToken));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateWorkspaceCommand command, CancellationToken cancellationToken)
    {
        command.Id = id;

        var result = await mediator.Send(command, cancellationToken);

        return result is null ? NotFound(new { message = "فضای کار یافت نشد." }) : Ok(result);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var found = await mediator.Send(new DeleteWorkspaceCommand { Id = id }, cancellationToken);

        return found ? NoContent() : NotFound(new { message = "فضای کار یافت نشد." });
    }
}
