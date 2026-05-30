namespace EnterpriseApp.API.Middleware;


// Adds enterprise-grade HTTP security headers to every response.
// Defends against XSS, clickjacking, MIME sniffing, and content injection.
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;

        // Prevent MIME type sniffing
        headers["X-Content-Type-Options"] = "nosniff";

        // Prevent clickjacking
        headers["X-Frame-Options"] = "DENY";

        // Enable browser XSS filter (legacy browsers)
        headers["X-XSS-Protection"] = "1; mode=block";

        // HTTP Strict Transport Security (1 year, include subdomains)
        headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";

        // Referrer policy
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

        // Content Security Policy — adjust per your frontend needs
        headers["Content-Security-Policy"] =
            "default-src 'self'; " +
            "script-src 'self' 'unsafe-inline'; " +   // Swagger needs unsafe-inline
            "style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data:; " +
            "font-src 'self'; " +
            "connect-src 'self'; " +
            "frame-ancestors 'none';";

        // Permissions policy
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

        // Remove server identification headers
        context.Response.Headers.Remove("Server");
        context.Response.Headers.Remove("X-Powered-By");

        await _next(context);
    }
}
