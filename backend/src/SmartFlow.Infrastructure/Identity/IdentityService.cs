using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;
using SmartFlow.Infrastructure.Persistence;

namespace SmartFlow.Infrastructure.Identity;

public sealed class IdentityService(ApplicationDbContext db, UserManager<ApplicationUser> users, TokenService tokens) : IIdentityService
{
    private const string InvalidCredentials = "Invalid email or password.";

    public async Task<AuthResult> LoginAsync(string email, string password, string? ipAddress, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null || !user.IsActive) throw new UnauthorizedException(InvalidCredentials);
        if (await users.IsLockedOutAsync(user)) throw new UnauthorizedException("Too many failed attempts. Try again in a few minutes.");

        if (!await users.CheckPasswordAsync(user, password))
        {
            await users.AccessFailedAsync(user);
            throw new UnauthorizedException(InvalidCredentials);
        }

        await users.ResetAccessFailedCountAsync(user);
        var result = await IssueAsync(user, ipAddress, ct);
        await db.SaveChangesAsync(ct);
        return result.Auth;
    }

    /// <summary>Rotates the refresh token. Presenting an already-used token revokes every session of that user.</summary>
    public async Task<AuthResult> RefreshAsync(string refreshToken, string? ipAddress, CancellationToken ct)
    {
        var hash = TokenService.Hash(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct) ?? throw new UnauthorizedException("Invalid refresh token.");

        if (stored.RevokedAt is not null)
        {
            await RevokeAllAsync(stored.UserId, ct);
            throw new UnauthorizedException("Refresh token reuse detected. Please sign in again.");
        }
        if (stored.ExpiresAt <= DateTime.UtcNow) throw new UnauthorizedException("Refresh token expired.");

        var user = await users.FindByIdAsync(stored.UserId.ToString());
        if (user is null || !user.IsActive) throw new UnauthorizedException("Account is not active.");

        var issued = await IssueAsync(user, ipAddress, ct);
        stored.RevokedAt = DateTime.UtcNow;
        stored.ReplacedByTokenHash = issued.NewHash;
        await db.SaveChangesAsync(ct);
        return issued.Auth;
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return;
        var hash = TokenService.Hash(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash && t.RevokedAt == null, ct);
        if (stored is null) return;
        stored.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<UserDto>> GetUsersAsync(PageQuery page, CancellationToken ct)
    {
        var q = users.Users.AsNoTracking();
        if (page.Term() is { } t) q = q.Where(u => u.FullName.Contains(t) || (u.Email != null && u.Email.Contains(t)));

        var sort = new Dictionary<string, System.Linq.Expressions.Expression<Func<ApplicationUser, object?>>>(StringComparer.OrdinalIgnoreCase)
        { ["fullName"] = u => u.FullName, ["email"] = u => u.Email, ["isActive"] = u => u.IsActive };
        q = q.ApplySort(page, sort, "fullName");

        var size = Math.Clamp(page.PageSize, 1, 500);
        var number = Math.Max(1, page.PageNumber);
        var total = await q.CountAsync(ct);
        var rows = await q.Skip((number - 1) * size).Take(size).Select(u => new { u.Id, u.FullName, u.Email, u.IsActive }).ToListAsync(ct);

        var ids = rows.Select(r => r.Id).ToList();
        var roleRows = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ids.Contains(ur.UserId) select new { ur.UserId, Name = r.Name! }).ToListAsync(ct);
        var items = rows.Select(r => new UserDto(r.Id, r.FullName, r.Email ?? string.Empty,
            roleRows.Where(x => x.UserId == r.Id).Select(x => x.Name).ToList(), r.IsActive)).ToList();
        return new PagedResult<UserDto>(items, number, size, total);
    }

    public async Task<IReadOnlyList<Guid>> GetUserIdsWithPermissionAsync(string permission, CancellationToken ct)
    {
        var roleIds = db.RolePermissions.Where(rp => rp.Permission!.Name == permission).Select(rp => rp.RoleId);
        var userIds = db.UserRoles.Where(ur => roleIds.Contains(ur.RoleId)).Select(ur => ur.UserId);
        return await db.Users.Where(u => u.IsActive && userIds.Contains(u.Id)).Select(u => u.Id).ToListAsync(ct);
    }

    private async Task<(AuthResult Auth, string NewHash)> IssueAsync(ApplicationUser user, string? ip, CancellationToken ct)
    {
        var roles = (await users.GetRolesAsync(user)).ToList();
        var roleIds = await db.Roles.Where(r => roles.Contains(r.Name!)).Select(r => r.Id).ToListAsync(ct);
        var permissions = await db.RolePermissions.Where(rp => roleIds.Contains(rp.RoleId)).Select(rp => rp.Permission!.Name).Distinct().OrderBy(n => n).ToListAsync(ct);

        var (accessToken, expires) = tokens.CreateAccessToken(user, roles, permissions);
        var raw = TokenService.GenerateRefreshToken();
        var hash = TokenService.Hash(raw);
        db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = hash, ExpiresAt = tokens.RefreshTokenExpiry(), CreatedByIp = ip });

        var info = new UserInfo(user.Id, user.FullName, user.Email ?? string.Empty, roles, permissions);
        return (new AuthResult(accessToken, raw, expires, info), hash);
    }

    private async Task RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        foreach (var token in await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(ct)) token.RevokedAt = now;
        await db.SaveChangesAsync(ct);
    }
}
