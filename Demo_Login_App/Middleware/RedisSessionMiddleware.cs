using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using System.Security.Claims;

namespace Demo_Login_App.Middleware
{
    public class RedisSessionMiddleware
    {
        private readonly RequestDelegate _next;
        //private readonly IDistributedCache _cache;

        private readonly IConnectionMultiplexer _redis;
        private readonly ILogger<RedisSessionMiddleware> _logger;

        public RedisSessionMiddleware(RequestDelegate next, IConnectionMultiplexer redis, ILogger<RedisSessionMiddleware> logger)
        {
            _next = next;
            _redis = redis ?? throw new ArgumentNullException(nameof(redis));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task Invoke(HttpContext context)
        {
            if (context?.User?.Identity?.IsAuthenticated == true)
            {
                try
                {
                    // Avoid redirect loop: if the request is already for the login page, don't sign-out/redirect here.
                    var path = context.Request.Path.HasValue ? context.Request.Path.Value : string.Empty;
                    if (!string.IsNullOrWhiteSpace(path) && (path.Contains("/identity/account/login", StringComparison.OrdinalIgnoreCase) || path.Contains("/identity/account/login", StringComparison.OrdinalIgnoreCase)))
                    {
                        await _next(context);
                        return;
                    }

                    var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.User.FindFirst(ClaimTypes.Name)?.Value;
                    var sessionId = context.User.FindFirst("SessionId")?.Value ?? context.User.FindFirst("sessionid")?.Value;

                    if (string.IsNullOrWhiteSpace(userId))
                    {
                        _logger.LogWarning("Authenticated request with no user id claim — signing out.");
                        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        context.Response.Redirect("/identity/Account/Login");
                        return;
                    }

                    if (string.IsNullOrWhiteSpace(sessionId))
                    {
                        _logger.LogInformation("No SessionId claim for user {UserId} — signing out.", userId);
                        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        context.Response.Redirect("/identity/Account/Login");
                        return;
                    }

                    var db = _redis.GetDatabase();
                    RedisValue redisSession;
                    try
                    {
                        redisSession = await db.StringGetAsync($"session:{userId}");
                    }
                    catch (Exception rex)
                    {
                        // Redis unavailable: log and allow the request rather than forcibly signing out all users.
                        _logger.LogError(rex, "Error fetching session for user {UserId} from Redis. Allowing request.", userId);
                        await _next(context);
                        return;
                    }

                    if (redisSession.IsNullOrEmpty)
                    {
                        _logger.LogInformation("No session in Redis for user {UserId} — signing out.", userId);
                        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        context.Response.Redirect("/identity/Account/Login");
                        return;
                    }

                    if (!string.Equals(redisSession.ToString(), sessionId, StringComparison.Ordinal))
                    {
                        _logger.LogInformation("Session mismatch for user {UserId} (redis={RedisSession} != claim={ClaimSession}) — signing out.", userId, redisSession.ToString(), sessionId);
                        // notify connected clients via SignalR before signing out
                        try
                        {
                            var notifier = context.RequestServices.GetService(typeof(Demo_Login_App.Services.SessionNotifier)) as Demo_Login_App.Services.SessionNotifier;
                            if (notifier != null)
                            {
                                await notifier.NotifySignOutAsync(userId);
                            }
                        }
                        catch (Exception notifyEx)
                        {
                            _logger.LogError(notifyEx, "Failed to notify clients of sign-out for user {UserId}", userId);
                        }

                        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        context.Response.Redirect("/Identity/Account/Login");
                        return;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Unexpected error in RedisSessionMiddleware; allowing request to continue.");
                    // don't block access on middleware error
                    await _next(context);
                    return;
                }
            }

            await _next(context);
        }
    }
}
