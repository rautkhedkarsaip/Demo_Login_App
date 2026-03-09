using Serilog;
using Serilog.Core;
using Serilog.Sinks.MSSqlServer;

namespace Demo_Login_App.Logging
{
    // Simple holder for a dedicated SQL logger instance used by request middleware.
    public class RequestSqlLogger
    {
        public Serilog.ILogger? Instance { get; set; }


        public RequestSqlLogger(string connectionString, ColumnOptions columnOptions)
        {
            Instance = new LoggerConfiguration()
                .Enrich.FromLogContext()
                .WriteTo.MSSqlServer(
                    connectionString: connectionString,
                    sinkOptions: new MSSqlServerSinkOptions { TableName = "ApiLogs", AutoCreateSqlTable = true },
                    columnOptions: columnOptions,
                    restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Information)
                .CreateLogger();
        }

    }
}
