using FluentValidation;
using MediatR;
using SmartFlow.Application.Common;

namespace SmartFlow.Application.Features.Auth;

public sealed record LoginCommand(string Email, string Password) : IRequest<AuthResult>;
public sealed record RefreshTokenCommand(string RefreshToken) : IRequest<AuthResult>;
public sealed record LogoutCommand(string? RefreshToken) : IRequest;

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator() { RuleFor(x => x.Email).NotEmpty().EmailAddress(); RuleFor(x => x.Password).NotEmpty(); }
}
public sealed class RefreshTokenValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenValidator() { RuleFor(x => x.RefreshToken).NotEmpty(); }
}

public sealed class LoginHandler(IIdentityService identity, ICurrentUser user) : IRequestHandler<LoginCommand, AuthResult>
{
    public Task<AuthResult> Handle(LoginCommand r, CancellationToken ct) => identity.LoginAsync(r.Email.Trim(), r.Password, user.IpAddress, ct);
}

public sealed class RefreshTokenHandler(IIdentityService identity, ICurrentUser user) : IRequestHandler<RefreshTokenCommand, AuthResult>
{
    public Task<AuthResult> Handle(RefreshTokenCommand r, CancellationToken ct) => identity.RefreshAsync(r.RefreshToken, user.IpAddress, ct);
}

public sealed class LogoutHandler(IIdentityService identity) : IRequestHandler<LogoutCommand>
{
    public Task Handle(LogoutCommand r, CancellationToken ct) => identity.LogoutAsync(r.RefreshToken, ct);
}
