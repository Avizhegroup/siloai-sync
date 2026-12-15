using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SiloAI.Api.Auth;
using SiloAI.Application.Api.Features;

namespace SiloAI.Api.Controllers;

/// <summary>
/// Video generation: a text prompt (+ optionally a reference image, a source video or an earlier video
/// to remix, as far as the assigned model accepts them) in, a video out. Rendering takes minutes, so a
/// request becomes a job: submit it, poll it, then play or download the finished video. JWT (admin
/// panel) or API key (customers, billed through the ledger when the video is stored).
/// </summary>
[ApiController]
[Route("api/video-generation")]
[Authorize(AuthenticationSchemes =
    $"{JwtBearerDefaults.AuthenticationScheme},{ApiKeyAuthenticationHandler.SchemeName}")]
public class VideoGenerationController(IMediator mediator) : ControllerBase
{
    private const long MaxRequestBytes = SiloAI.Application.Shared.Features.VideoGenerationRules.MaxVideoBytes
        + SiloAI.Application.Shared.Features.VideoGenerationRules.MaxImageBytes + 1024 * 1024;

    private static readonly object JobNotFound = new { message = "ویدئو یافت نشد." };

    /// <summary>What the model assigned to video generation accepts and offers.</summary>
    [HttpGet("options")]
    public async Task<IActionResult> Options(CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetVideoOptionsQuery(), cancellationToken));

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetVideoJobsQuery(), cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var job = await mediator.Send(new GetVideoJobQuery { Id = id }, cancellationToken);

        return job is null ? NotFound(JobNotFound) : Ok(job);
    }

    /// <summary>Queues a video job. Returns 202 with the job; poll <c>GET {id}</c> until it is completed.</summary>
    [HttpPost]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<IActionResult> Submit([FromForm] SubmitVideoJobFormCommand command, CancellationToken cancellationToken)
        => Accepted(await mediator.Send(command, cancellationToken));

    /// <summary>The finished video (supports range requests, so it can be played and seeked).</summary>
    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> Content(Guid id, [FromQuery] bool download = true, CancellationToken cancellationToken = default)
    {
        var content = await mediator.Send(new GetVideoJobContentQuery { Id = id }, cancellationToken);

        if (content is null)
            return NotFound(JobNotFound);

        return download
            ? File(content.Stream, content.ContentType, content.DownloadName, enableRangeProcessing: true)
            : File(content.Stream, content.ContentType, enableRangeProcessing: true);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var found = await mediator.Send(new DeleteVideoJobCommand { Id = id }, cancellationToken);

        return found ? NoContent() : NotFound(JobNotFound);
    }
}
