using Demo_Login_App.Models;
using Serilog;
using System.Diagnostics;
using System.Text.Json;

namespace Demo_Login_App.Middleware
{
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly IWebHostEnvironment _env;
        private readonly Serilog.ILogger _logger;
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public GlobalExceptionMiddleware(RequestDelegate next, IWebHostEnvironment env)
        {
            _next = next ?? throw new ArgumentNullException(nameof(next));
            _env = env ?? throw new ArgumentNullException(nameof(env));
            _logger = Log.ForContext<GlobalExceptionMiddleware>();
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            var sw = Stopwatch.StartNew();

            try
            {
                await _next(context);

                // If downstream produced a server error status without throwing, log it as an error.
                if (context.Response?.StatusCode >= 500)
                {
                    sw.Stop();

                    var path = context.Request?.Path.ToString() ?? string.Empty;
                    var method = context.Request?.Method ?? string.Empty;
                    var statusCode = context.Response.StatusCode;
                    var userName = context.User?.Identity?.IsAuthenticated == true
                     ? context.User.Identity?.Name
                     : "anonymous";
                    var durationMs = sw.Elapsed.TotalMilliseconds;
                    if (userName != "anonymous" && userName != null)
                    {
                        _logger
                            .ForContext("RequestPath", path)
                        .ForContext("Method", method)
                        .ForContext("StatusCode", statusCode)
                        .ForContext("UserName", userName)
                        .ForContext("DurationMs", durationMs)
                        .Error("Request completed with server error {Method} {RequestPath} for user {User}", method, path, userName);
                    }
                    }
                }
            catch (Exception ex)
            {
                sw.Stop();

                var path = context.Request?.Path.ToString() ?? string.Empty;
                var method = context.Request?.Method ?? string.Empty;
                var statusCode = StatusCodes.Status500InternalServerError;
                var userName = context.User?.Identity?.Name ?? "anonymous";
                var durationMs = sw.Elapsed.TotalMilliseconds;

                // Structured logging so Serilog MSSqlServer sink maps properties to the ApiLogs table.
                _logger
                    .ForContext("RequestPath", path)
                    .ForContext("Method", method)
                    .ForContext("StatusCode", statusCode)
                    .ForContext("UserName", userName)
                    .ForContext("DurationMs", durationMs)
                    .Error(ex, "Unhandled exception processing request {Method} {RequestPath} for user {User}", method, path, userName);

                if (!context.Response.HasStarted)
                {
                    // If this looks like an API request (path starts with /api or client accepts JSON), return JSON error payload.
                    var acceptHeader = context.Request.Headers["Accept"].ToString();
                    var isApiRequest = context.Request.Path.StartsWithSegments("/api")
                        || (!string.IsNullOrWhiteSpace(acceptHeader) && acceptHeader.Contains("application/json"));

                    if (isApiRequest)
                    {
                        context.Response.Clear();
                        context.Response.ContentType = "application/json";
                        context.Response.StatusCode = statusCode;

                        var payload = _env.IsDevelopment()
                            ? new ApiErrorResponse
                            {
                                IsSuccess = false,
                                Message = ex.Message,
                                Detail = ex.StackTrace
                            }
                            : new ApiErrorResponse
                            {
                                IsSuccess = false,
                                Message = "An unexpected error occurred."
                            };

                        var json = JsonSerializer.Serialize(payload, JsonOptions);

                        // honor request cancellation token
                        await context.Response.WriteAsync(json, context.RequestAborted);
                        return;
                    }

                    // For non-API requests, redirect the user to a friendly error page.
                    // Clear the response and issue a client redirect to the Error page.
                    context.Response.Clear();
                    context.Response.Redirect("/Home/Error");
                    return;
                }
                else
                {
                    // If response already started we can't modify it; rethrow to let the host handle it.
                    throw;
                }
            }
        }
    }
}
