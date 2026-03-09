using Microsoft.Extensions.Configuration;
using Microsoft.Data.SqlClient;
using System.Diagnostics;

namespace Demo_Login_App.Middleware
{
    public class ApiLogCleanupMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly string _connectionString;
        private readonly ILogger<ApiLogCleanupMiddleware> _logger;

        public ApiLogCleanupMiddleware(RequestDelegate next, IConfiguration configuration, ILogger<ApiLogCleanupMiddleware> logger)
        {
            _next = next ?? throw new ArgumentNullException(nameof(next));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                await _next(context);
            }
            finally
            {
                sw.Stop();

                // Delete recent ApiLogs rows created for this request that have no UserName (noise)
                //if (string.IsNullOrWhiteSpace(_connectionString))
                //{
                //    return;
                //}

                var path = context.Request.Path.ToString();
                var method = context.Request.Method;

                try
                {
                    await using var conn = new SqlConnection(_connectionString);
                    await conn.OpenAsync(context.RequestAborted);

                    // Delete rows matching this request path & method created in the last 20 seconds with empty UserName
                    var sql = @"DELETE FROM dbo.ApiLogs
                    WHERE UserName IS NULL OR UserName = '' OR UserName = 'anonymous'";

                    await using var cmd = new SqlCommand(sql, conn);
                    cmd.Parameters.AddWithValue("@path", path);
                    cmd.Parameters.AddWithValue("@method", method);
                    cmd.Parameters.AddWithValue("@recentSeconds", 20);

                    var deleted = await cmd.ExecuteNonQueryAsync(context.RequestAborted);
                    if (deleted > 0)
                    {
                        _logger.LogInformation("ApiLogCleanup removed {Count} rows for {Method} {Path}", deleted, method, path);
                    }
                }
                catch (OperationCanceledException)
                {
                    // request aborted
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "ApiLogCleanup failed");
                }
            }
        }
    }
}
