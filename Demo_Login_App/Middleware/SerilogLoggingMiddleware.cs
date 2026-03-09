using Serilog.Context;
using Serilog;
using System;
using System.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace Demo_Login_App.Middleware
{
    public class SerilogLoggingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly Serilog.ILogger _logger;
        private readonly Demo_Login_App.Logging.RequestSqlLogger? _dbLogger;

        public SerilogLoggingMiddleware(RequestDelegate next, Demo_Login_App.Logging.RequestSqlLogger? dbLogger = null)
        {
            _next = next;
            _logger = Log.ForContext<SerilogLoggingMiddleware>();
            _dbLogger = dbLogger;
            try
            {
                var hasDb = _dbLogger?.Instance != null;
                _logger.Debug("SerilogLoggingMiddleware created. DB logger injected: {HasDb}", hasDb);
                if (!hasDb)
                    Serilog.Debugging.SelfLog.WriteLine("RequestSqlLogger instance not injected into SerilogLoggingMiddleware.");
            }
            catch { /* swallow - diagnostics only */ }
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var sw = Stopwatch.StartNew();

            // Determine if this is a login/logout request (handle Identity area paths too)
            var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;
            var isLoginPath = path.Contains("/account/login");
            var isLogoutPath = path.Contains("/account/logout");
            var isRegisterPath = path.Contains("/account/register");

            var isLoginLogout = isLoginPath || isLogoutPath || isRegisterPath;

            var usernameBefore = context.User?.Identity?.IsAuthenticated == true ? context.User.Identity?.Name : null;

            try
            {
                await _next(context);

                if (isLoginLogout)
                {
                    sw.Stop();

                    // the authentication cookie is not applied to the current request.
                    var itemUser = context.Items.ContainsKey("UserName") ? context.Items["UserName"] as string : null;

                    var user = !string.IsNullOrWhiteSpace(itemUser)
                        ? itemUser
                        : (context.User?.Identity?.IsAuthenticated == true ? context.User.Identity?.Name : usernameBefore);

                    if (string.IsNullOrWhiteSpace(user) || string.Equals(user, "anonymous", StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }

                    var message = "Handled HTTP {Method} {Path} responded {StatusCode} in {Elapsed} ms";
                    var method = context.Request.Method;
                    var statusCode = context.Response?.StatusCode ?? 0;
                    var durationMs = sw.Elapsed.TotalMilliseconds;

                    // Log to default sinks
                    _logger
                        .ForContext("RequestPath", path)
                        .ForContext("Method", method)
                        .ForContext("StatusCode", statusCode)
                        .ForContext("UserName", user)
                        .ForContext("DurationMs", durationMs)
                        .Information(message, context.Request.Method, context.Request.Path, statusCode, durationMs);

                    // Also write to dedicated DB logger if available and user is present
                    var runtimeDbLogger = _dbLogger ?? context.RequestServices.GetService(typeof(Demo_Login_App.Logging.RequestSqlLogger)) as Demo_Login_App.Logging.RequestSqlLogger;
                    if (runtimeDbLogger?.Instance != null)
                    {
                        try
                        {
                            runtimeDbLogger.Instance.ForContext("RequestPath", path)
                                .ForContext("Method", method)
                                .ForContext("StatusCode", statusCode)
                                .ForContext("UserName", user)
                                .ForContext("DurationMs", durationMs)
                                .Information(message, context.Request.Method, context.Request.Path, statusCode, durationMs);
                        }
                        catch (Exception dbEx)
                        {
                            // Log DB sink failures to the primary logger and Serilog SelfLog so you can inspect them
                            _logger.Error(dbEx, "Failed to write login/logout event to DB sink");
                            Serilog.Debugging.SelfLog.WriteLine(dbEx.ToString());
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Stop time and log exception for any path. Re-throw after logging so other middlewares can handle it.
                sw.Stop();

                var itemUser = context.Items.ContainsKey("UserName") ? context.Items["UserName"] as string : null;
                var user = !string.IsNullOrWhiteSpace(itemUser)
                    ? itemUser
                    : (context.User?.Identity?.IsAuthenticated == true ? context.User.Identity?.Name : usernameBefore ?? "anonymous");

                var method = context.Request.Method;
                var statusCode = context.Response?.StatusCode ?? 0;
                var durationMs = sw.Elapsed.TotalMilliseconds;

                _logger
                    .ForContext("RequestPath", path)
                    .ForContext("Method", method)
                    .ForContext("StatusCode", statusCode)
                    .ForContext("UserName", user)
                    .ForContext("DurationMs", durationMs)
                    .Error(ex, "Unhandled exception while processing HTTP {Method} {Path}");

                var runtimeDbLoggerEx = _dbLogger ?? context.RequestServices.GetService(typeof(Demo_Login_App.Logging.RequestSqlLogger)) as Demo_Login_App.Logging.RequestSqlLogger;
                if (runtimeDbLoggerEx?.Instance != null)
                {
                    try
                    {
                        runtimeDbLoggerEx.Instance.ForContext("RequestPath", path)
                            .ForContext("Method", method)
                            .ForContext("StatusCode", statusCode)
                            .ForContext("UserName", user)
                            .ForContext("DurationMs", durationMs)
                            .Error(ex, "Unhandled exception while processing HTTP {Method} {Path}");
                    }
                    catch (Exception dbEx)
                    {
                        _logger.Error(dbEx, "Failed to write exception event to DB sink");
                        Serilog.Debugging.SelfLog.WriteLine(dbEx.ToString());
                    }
                }

                throw;
            }


            //finally
            //{
            //    sw.Stop();

            //    var path = context.Request.Path.ToString();
            //    var method = context.Request.Method;
            //    var statusCode = context.Response?.StatusCode ?? 0;
            //    // keep real username or null (do not write 'anonymous' string into the DB)
            //    //var userName = context.User?.Identity?.Name;
            //    var userName = context.User?.Identity?.IsAuthenticated == true
            //        ? context.User.Identity?.Name
            //        : "anonymous";

            //    // in SerilogLoggingMiddleware.InvokeAsync
            //    var userName = context.User?.Identity?.IsAuthenticated == true
            //        ? context.User.Identity?.Name
            //            ?? context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            //            ?? context.User.FindFirst("name")?.Value
            //        : null;

            //    // push a stable property name that Program.cs expects
            //    using (LogContext.PushProperty("User", userName ?? "anonymous"))
            //    {
            //        // push RequestMethod etc. and write the log
            //        _logger.Information("HTTP Request Completed");
            //    }

            //    var durationMs = sw.Elapsed.TotalMilliseconds;

            //    // Always emit a structured log for the request; include UserName only when non-null/non-empty.
            //    var reqLogger = Demo_Login_App.Logging.RequestSqlLogger.Instance ?? _logger;

            //    var evt = reqLogger
            //        .ForContext("RequestPath", path)
            //        .ForContext("Method", method)
            //        .ForContext("StatusCode", statusCode)
            //        .ForContext("UserName", userName)
            //        .ForContext("DurationMs", durationMs);

            //    //if (!string.IsNullOrEmpty(userName))
            //    //{
            //    //    evt = evt.ForContext("UserName", userName);
            //    //}

            //    evt.Information("HTTP {Method} {RequestPath} responded {StatusCode} in {DurationMs} ms", method, path, statusCode, durationMs);
            //}

        }

    }

}



