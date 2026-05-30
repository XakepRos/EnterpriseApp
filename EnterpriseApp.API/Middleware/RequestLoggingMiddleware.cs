using System.Diagnostics;

namespace EnterpriseApp.API.Middleware;


// Structured request/response logging middleware.
// Records method, path, status code, and duration for observability.
public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var sw = Stopwatch.StartNew();
        var requestId = context.TraceIdentifier;

        _logger.LogInformation(
            "HTTP {Method} {Path} started | RequestId: {RequestId} | IP: {IP}",
            context.Request.Method,
            context.Request.Path,
            requestId,
            context.Connection.RemoteIpAddress);

        await _next(context);

        sw.Stop();
        _logger.LogInformation(
            "HTTP {Method} {Path} {StatusCode} completed in {Elapsed}ms | RequestId: {RequestId}",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            sw.ElapsedMilliseconds,
            requestId);
    }
}
