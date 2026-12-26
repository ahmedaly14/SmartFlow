using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace SmartFlow.API.Infrastructure;

/// <summary>[HasPermission("products.write")] — checked on the server for every request, whatever the UI shows.</summary>
public sealed class HasPermissionAttribute(string permission) : AuthorizeAttribute(permission);

public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.HasClaim("permission", requirement.Permission) || context.User.HasClaim("permission", "*"))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>Turns any policy name that is not registered explicitly into a permission check.</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        var existing = await base.GetPolicyAsync(policyName);
        if (existing is not null) return existing;
        return new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(policyName)).Build();
    }
}
