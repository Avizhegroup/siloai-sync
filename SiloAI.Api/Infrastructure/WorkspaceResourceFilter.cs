using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Filters;
using SiloAI.Application.Api.Features;
using SiloAI.Application.Shared;

namespace SiloAI.Api.Infrastructure;

/// <summary>
/// Runs for every controller action after authentication and before model binding, so by the time
/// any handler asks "which workspace?" the answer is already in the principal:
///  1. a Management key may only call endpoints that allow it; management endpoints need one;
///  2. document / instruction endpoints refuse legacy keys;
///  3. the per-key rate limit;
///  4. the workspace is resolved from the key (and, for CustomerWide keys, the X-Workspace-Id header)
///     and stored as a claim — the only place the client's header is ever read;
///  5. the workspace's requests-per-day limit for calls that cost money.
/// Rejections are thrown as the usual typed exceptions, which the exception middleware maps to 400/403/404/429.
/// </summary>
public sealed class WorkspaceResourceFilter(
    IWorkspaceResolver resolver,
    IWorkspaceLimitService limits,
    KeyRateLimiter rateLimiter) : IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var http = context.HttpContext;
        var user = http.User;

        // Anonymous endpoints (login, health) have nothing to resolve.
        if (user.Identity?.IsAuthenticated != true)
        {
            await next();
            return;
        }

        var metadata = context.ActionDescriptor.EndpointMetadata;
        var allowsManagement = metadata.OfType<AllowManagementKeyAttribute>().Any();
        var requiresManagement = metadata.OfType<RequireManagementKeyAttribute>().Any();
        var needsWorkspaceData = metadata.OfType<RequireWorkspaceDataAccessAttribute>().Any();
        var countsAsRequest = metadata.OfType<CountsAsWorkspaceRequestAttribute>().Any();

        var key = CallerKey.FromClaims(user);

        if (!PlatformAccessRules.MayCall(key, allowsManagement || requiresManagement))
            throw new ForbiddenException("A management key cannot be used for this endpoint. Use a runtime key.");

        if (requiresManagement && !PlatformAccessRules.IsManagementKey(key))
            throw new ForbiddenException("This endpoint requires a management key.");

        if (needsWorkspaceData && !PlatformAccessRules.MayUseWorkspaceData(key))
            throw new ForbiddenException("This API key cannot manage documents or instructions. Use a runtime key issued for a workspace.");

        if (key is not null && !rateLimiter.TryAcquire(key.KeyId, key.RateLimitPerMinute, DateTime.UtcNow))
            throw new TooManyRequestsException("key_rate_limit", "This API key exceeded its rate limit. Try again in a minute.");

        // Management endpoints act on a customer, not on a workspace.
        if (!requiresManagement)
        {
            var header = http.Request.Headers[PlatformHeaders.WorkspaceId].FirstOrDefault();
            var workspaceId = await resolver.ResolveAsync(key, header, http.RequestAborted);

            if (workspaceId != WorkspaceDefaults.GlobalId)
            {
                user.AddIdentity(new ClaimsIdentity(
                [
                    new Claim(PlatformClaims.ResolvedWorkspaceId, workspaceId.ToString())
                ]));

                if (countsAsRequest && HttpMethods.IsPost(http.Request.Method))
                    await limits.EnsureRequestAllowedAsync(workspaceId, http.RequestAborted);
            }
        }

        await next();
    }
}
