using System.Security.Claims;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Common;

namespace SmartFlow.API.Infrastructure;

/// <summary>Maps exceptions to RFC 7807 problem responses. The Angular client reads `errors`, `detail` and `title`.</summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { context.Response.StatusCode = 499; }
        catch (Exception ex) { await WriteAsync(context, ex); }
    }

    private async Task WriteAsync(HttpContext context, Exception ex)
    {
        if (context.Response.HasStarted) throw ex;

        ProblemDetails problem;
        switch (ex)
        {
            case ValidationException v:
                var errors = v.Errors.GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
                problem = new ValidationProblemDetails(errors) { Status = 400, Title = "One or more validation errors occurred." };
                break;
            case NotFoundException:
                problem = Problem(404, "Not found", ex.Message); break;
            case DomainException or ConflictException:
                problem = Problem(409, "Conflict", ex.Message); break;
            case UnauthorizedException:
                problem = Problem(401, "Unauthorized", ex.Message); break;
            case DbUpdateConcurrencyException:
                problem = Problem(409, "Conflict", "The record was changed by someone else. Reload and try again."); break;
            case DbUpdateException:
                logger.LogWarning(ex, "Database update failed");
                problem = Problem(409, "Conflict", "The change conflicts with existing data (for example a duplicate number)."); break;
            default:
                logger.LogError(ex, "Unhandled exception");
                problem = Problem(500, "Server error", "Something went wrong. Please try again."); break;
        }

        problem.Instance = context.Request.Path;
        context.Response.StatusCode = problem.Status ?? 500;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, problem.GetType(), new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    private static ProblemDetails Problem(int status, string title, string detail) => new() { Status = status, Title = title, Detail = detail };
}

/// <summary>
/// Replays the stored response when the same Idempotency-Key is POSTed again, so a double click or a retry
/// cannot create a second order or payment. Authentication calls are excluded (their responses contain tokens).
/// </summary>
public sealed class IdempotencyMiddleware(RequestDelegate next, IDistributedCache cache)
{
    private sealed record Stored(int Status, string? ContentType, byte[] Body);
    private static readonly TimeSpan Retention = TimeSpan.FromHours(24);

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (!HttpMethods.IsPost(request.Method) || request.Path.Value!.Contains("/auth/", StringComparison.OrdinalIgnoreCase)
            || !request.Headers.TryGetValue("Idempotency-Key", out var header) || string.IsNullOrWhiteSpace(header.ToString()))
        {
            await next(context);
            return;
        }

        var user = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
        var key = $"idem:{user}:{request.Path}:{header}";

        var existing = await cache.GetAsync(key, context.RequestAborted);
        if (existing is not null)
        {
            if (existing.Length == 0)
            {
                context.Response.StatusCode = StatusCodes.Status409Conflict;
                await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = 409, Title = "Conflict", Detail = "This request is already being processed." });
                return;
            }
            var stored = JsonSerializer.Deserialize<Stored>(existing)!;
            context.Response.StatusCode = stored.Status;
            if (stored.ContentType is not null) context.Response.ContentType = stored.ContentType;
            context.Response.Headers["Idempotent-Replay"] = "true";
            await context.Response.Body.WriteAsync(stored.Body);
            return;
        }

        await cache.SetAsync(key, [], new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2) });   // in-flight marker

        var original = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context);
            buffer.Position = 0;
            await buffer.CopyToAsync(original);

            if (context.Response.StatusCode is >= 200 and < 300)
                await cache.SetAsync(key, JsonSerializer.SerializeToUtf8Bytes(new Stored(context.Response.StatusCode, context.Response.ContentType, buffer.ToArray())),
                    new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = Retention });
            else
                await cache.RemoveAsync(key);
        }
        catch
        {
            await cache.RemoveAsync(key);
            throw;
        }
        finally { context.Response.Body = original; }
    }
}
