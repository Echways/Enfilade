using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Enfilade;

internal static class SectionAccess
{
    internal static readonly IAuthorizeData PanelAuthorization = new AuthorizeAttribute();

    private static readonly ConcurrentDictionary<Type, AccessMetadata> MetadataByPage = new();

    public static async Task<bool> AllowsAsync(
        Type page, ClaimsPrincipal user, EnfiladeOptions options, IAuthorizationPolicyProvider policies, IAuthorizationService authorization)
    {
        var metadata = MetadataByPage.GetOrAdd(page, static page => new AccessMetadata(page.GetCustomAttributes(inherit: true)));
        if (metadata.Anonymous)
            return true;

        var data = options.LoginPath is null ? metadata.AuthorizeData : [.. metadata.AuthorizeData, PanelAuthorization];
        var policy = await AuthorizationPolicy.CombineAsync(policies, data);
        if (metadata.Requirements.Length > 0)
        {
            var requirements = new AuthorizationPolicy(metadata.Requirements, []);
            policy = policy is null ? requirements : AuthorizationPolicy.Combine(policy, requirements);
        }

        // A circuit principal cannot authenticate using the HTTP schemes selected by a policy.
        return policy is null || (policy.AuthenticationSchemes.Count == 0 && (await authorization.AuthorizeAsync(user, policy)).Succeeded);
    }

    private sealed class AccessMetadata(object[] attributes)
    {
        public bool Anonymous { get; } = attributes.OfType<IAllowAnonymous>().Any();

        public IAuthorizeData[] AuthorizeData { get; } = [.. attributes.OfType<IAuthorizeData>()];

        public IAuthorizationRequirement[] Requirements { get; } =
            [.. attributes.OfType<IAuthorizationRequirementData>().SelectMany(data => data.GetRequirements())];
    }
}
