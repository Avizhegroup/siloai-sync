using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SiloAI.Api.Auth;

namespace SiloAI.Api.Controllers;

/// <summary>
/// A state and typed questions in, typed answers out. JWT (admin panel) or API key (customers);
/// the customer, when present, is billed through the ledger.
/// </summary>
[ApiController]
[Route("api/decisions")]
[Authorize(AuthenticationSchemes =
    $"{JwtBearerDefaults.AuthenticationScheme},{ApiKeyAuthenticationHandler.SchemeName}")]
public class DecisionsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(1024 * 1024)]
    public async Task<IActionResult> Decide([FromBody] DecisionCommand command, CancellationToken cancellationToken)
        => Ok(await mediator.Send(command, cancellationToken));
}
