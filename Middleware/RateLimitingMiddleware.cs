using System.Collections.Concurrent;
using System.Text.Json;

namespace Lab5.Middleware;

public class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitingMiddleware> _logger;
    private readonly ConcurrentDictionary<string, RateLimitInfo> _rateLimitStore = new();

    private const int PublicLimit = 200;
    private const int PremiumLimit = 1000;
    private const int UsersListLimit = 30;
    private static readonly TimeSpan PublicWindow = TimeSpan.FromHours(1);
    private static readonly TimeSpan PremiumWindow = TimeSpan.FromHours(1);
    private static readonly TimeSpan UsersListWindow = TimeSpan.FromMinutes(1);

    public RateLimitingMiddleware(RequestDelegate next, ILogger<RateLimitingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLower() ?? "";
        var clientId = GetClientId(context);
        var rateLimitInfo = GetRateLimitInfo(path, clientId);

        if (DateTime.UtcNow.Minute % 5 == 0)
        {
            CleanupExpiredEntries();
        }

        var (isAllowed, limit, window, remaining) = CheckRateLimit(path, clientId, rateLimitInfo, context);

        context.Response.Headers.Append("X-RateLimit-Limit", limit.ToString());
        context.Response.Headers.Append("X-RateLimit-Remaining", remaining.ToString());
        context.Response.Headers.Append("X-RateLimit-Reset", 
            rateLimitInfo.LastReset.Add(window).ToString("R"));

        if (!isAllowed)
        {
            _logger.LogWarning(
                "Rate limit exceeded. Client: {ClientId}, Path: {Path}, Limit: {Limit}/{Window}",
                clientId, path, limit, window);

            context.Response.StatusCode = 429;
            context.Response.ContentType = "application/json";

            string windowDescription;
            if (window.TotalHours >= 1)
            {
                windowDescription = $"{window.TotalHours:F0} hour(s)";
            }
            else
            {
                windowDescription = $"{window.TotalMinutes:F0} minute(s)";
            }

            var errorResponse = new
            {
                error = "Rate limit exceeded",
                message = $"Too many requests. Limit: {limit} per {windowDescription}",
                retryAfter = CalculateRetryAfter(rateLimitInfo, window)
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(errorResponse));
            return;
        }

        await _next(context);
    }

    private string GetClientId(HttpContext context)
    {
        var userId = context.User?.FindFirst("Id")?.Value;
        if (!string.IsNullOrEmpty(userId))
        {
            return $"user:{userId}";
        }

        var ipAddress = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return $"ip:{ipAddress}";
    }

    private RateLimitInfo GetRateLimitInfo(string path, string clientId)
    {
        var key = $"{path}:{clientId}";
        return _rateLimitStore.GetOrAdd(key, _ => new RateLimitInfo());
    }

    private (bool IsAllowed, int Limit, TimeSpan Window, int Remaining) CheckRateLimit(
        string path, string clientId, RateLimitInfo rateLimitInfo, HttpContext context)
    {
        var (limit, window) = GetRateLimitForPath(path, clientId, context);
        var now = DateTime.UtcNow;

        if (now - rateLimitInfo.LastReset >= window)
        {
            rateLimitInfo.Count = 0;
            rateLimitInfo.LastReset = now;
        }

        rateLimitInfo.Count++;
        var remaining = Math.Max(0, limit - rateLimitInfo.Count);

        return (rateLimitInfo.Count <= limit, limit, window, remaining);
    }

    private (int Limit, TimeSpan Window) GetRateLimitForPath(string path, string clientId, HttpContext context)
    {
        if (path.Equals("/users", StringComparison.OrdinalIgnoreCase) || 
            (path.StartsWith("/users?", StringComparison.OrdinalIgnoreCase)))
        {
            return (UsersListLimit, UsersListWindow);
        }

        if (path.StartsWith("/premium"))
        {
            var userRole = context.Request.Headers["X-User-Role"].ToString();
            var hasPremiumRole = userRole.Equals("Premium", StringComparison.OrdinalIgnoreCase);
            
            if (hasPremiumRole)
            {
                return (PremiumLimit, PremiumWindow);
            }
        }

        if (path.StartsWith("/public"))
        {
            return (PublicLimit, PublicWindow);
        }

        return (PublicLimit, PublicWindow);
    }

    private int CalculateRetryAfter(RateLimitInfo rateLimitInfo, TimeSpan window)
    {
        var resetTime = rateLimitInfo.LastReset.Add(window);
        var retryAfter = (int)(resetTime - DateTime.UtcNow).TotalSeconds;
        return Math.Max(0, retryAfter);
    }

    private void CleanupExpiredEntries()
    {
        var now = DateTime.UtcNow;
        var keysToRemove = new List<string>();

        foreach (var kvp in _rateLimitStore)
        {
            var maxAge = TimeSpan.FromHours(2);
            if (now - kvp.Value.LastReset > maxAge)
            {
                keysToRemove.Add(kvp.Key);
            }
        }

        foreach (var key in keysToRemove)
        {
            _rateLimitStore.TryRemove(key, out _);
        }
    }
}

internal class RateLimitInfo
{
    public int Count { get; set; }
    public DateTime LastReset { get; set; } = DateTime.UtcNow;
}

