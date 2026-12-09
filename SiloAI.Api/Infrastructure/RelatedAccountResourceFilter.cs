using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Filters;
using SiloAI.Application.Api.Features;
using SiloAI.Application.Shared;

namespace SiloAI.Api.Infrastructure;

/// <summary>
/// Runs for every controller action after authentication and before model binding, so by the time
/// any handler asks "whose data is this?" the answer is already in the principal. It is the only
/// place the client's headers are read:
///  - <c>X-Related-Account-Id</c> (API keys and admin): the platform's own id for its end user; the
///    related account is created the first time an id is seen;
///  - <c>X-Customer-Id</c> (admin only): the customer an admin works on behalf of. For an API key the
///    customer always comes from the key;
///  - the workspace of that customer is looked up here too (never sent by the client): it decides which
///    documents and instructions the request can see.
/// The result is stored as claims that <see cref="CallerIdentity"/> reads. Rejections are thrown as
/// the usual typed exceptions, which the exception middleware maps to 400/404.
/// </summary>
public sealed class RelatedAccountResourceFilter(IRelatedAccountResolver resolver) : IAsyncResourceFilter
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

        var key = CallerKey.FromClaims(user);

        var resolved = await resolver.ResolveAsync(
            key,
            http.Request.Headers[RelatedAccountHeaders.CustomerId].FirstOrDefault(),
            http.Request.Headers[RelatedAccountHeaders.RelatedAccountId].FirstOrDefault(),
            http.RequestAborted);

        var claims = new List<Claim>();

        if (resolved.SelectedCustomerId is { } customerId)
            claims.Add(new Claim(RelatedAccountClaims.SelectedCustomerId, customerId.ToString()));

        if (resolved.WorkspaceId is { } workspaceId)
            claims.Add(new Claim(RelatedAccountClaims.ResolvedWorkspaceId, workspaceId.ToString()));

        if (resolved.RelatedAccountId is { } accountId)
            claims.Add(new Claim(RelatedAccountClaims.ResolvedRelatedAccountId, accountId.ToString()));

        if (claims.Count > 0)
            user.AddIdentity(new ClaimsIdentity(claims));

        await next();
    }
}
