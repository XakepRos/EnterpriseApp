using System.Threading.RateLimiting;
using EnterpriseApp.API.Extensions;
using EnterpriseApp.API.Middleware;
using EnterpriseApp.Application.Validators;
using EnterpriseApp.Infrastructure;
using EnterpriseApp.Infrastructure.Data;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.RateLimiting;
using Serilog;
using Serilog.Events;


// SERILOG BOOTSTRAP — captures startup errors before host is built
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .Enrich.WithEnvironmentName()          // requires Serilog.Enrichers.Environment
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] [{CorrelationId}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File("logs/enterprise-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        outputTemplate:
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] [{CorrelationId}] {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

try
{
    Log.Information("Starting Enterprise API...");

    var builder = WebApplication.CreateBuilder(args);

    // Serilog 
    builder.Host.UseSerilog();

    // Infrastructure (DB, Repos, Services, Identity, Cache) 
    builder.Services.AddInfrastructure(builder.Configuration);

    // ── ASP.NET Identity 
    builder.Services.AddIdentityServices();

    // ── JWT Authentication 
    builder.Services.AddJwtAuthentication(builder.Configuration);

    // ── CORS
    builder.Services.AddCorsPolicy(builder.Configuration);

    // ── AutoMapper 
    // AddAutoMapper lives in AutoMapper.Extensions.Microsoft.DependencyInjection (API.csproj).
    // Must be registered here, NOT in ApplicationServiceExtensions (Application has no ref to it).
    builder.Services.AddAutoMapper(typeof(EnterpriseApp.Application.Mappings.MappingProfile));

    // ── FluentValidation 
    builder.Services.AddFluentValidationAutoValidation();
    builder.Services.AddValidatorsFromAssemblyContaining<RegisterValidator>();

    // ── Controllers 
    builder.Services.AddControllers()
        .AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.PropertyNamingPolicy =
                System.Text.Json.JsonNamingPolicy.CamelCase;
            options.JsonSerializerOptions.DefaultIgnoreCondition =
                System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
        });

    // ── Rate Limiting 
    // Built into Microsoft.AspNetCore.App (Web SDK) for .NET 7+.
    // No extra NuGet package needed — just use the built-in namespace.
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        // Auth endpoints: 5 req / min
        options.AddFixedWindowLimiter("auth", opt =>
        {
            opt.PermitLimit = 5;
            opt.Window = TimeSpan.FromMinutes(1);
            opt.QueueLimit = 0;
        });

        // General API: 60 req / min
        options.AddFixedWindowLimiter("api", opt =>
        {
            opt.PermitLimit = 60;
            opt.Window = TimeSpan.FromMinutes(1);
            opt.QueueLimit = 5;
            opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        });
    });

    // ── Swagger + JWT UI 
    builder.Services.AddSwaggerWithJwt();
    builder.Services.AddEndpointsApiExplorer();

    // ── Response Caching & Compression 
    builder.Services.AddResponseCaching();
    builder.Services.AddResponseCompression();

    // ── Health Checks
    // AddDbContextCheck requires: AspNetCore.HealthChecks.EntityFrameworkCore
    builder.Services.AddHealthChecks()
        .AddDbContextCheck<ApplicationDbContext>("database");

   
    var app = builder.Build();


    // ── Auto-migrate & seed on startup 
    //using (var scope = app.Services.CreateScope())
    //{
    //    var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
    //    await seeder.SeedAsync();
    //}

    //try
    //{
    //    using var scope = app.Services.CreateScope();

    //    var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();

    //    await seeder.SeedAsync();
    //}
    //catch (Exception ex)
    //{
    //    Console.WriteLine(ex.ToString());
    //    throw;
    //}

    try
    {
        using var scope = app.Services.CreateScope();

        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();

        await seeder.SeedAsync();
    }
    catch (Exception ex)
    {
        Console.WriteLine("===== SEED ERROR =====");
        Console.WriteLine(ex.Message);
        Console.WriteLine(ex.InnerException?.Message);
        Console.WriteLine(ex.ToString());

        throw;
    }


    // here is MIDDLEWARE PIPELINE — ORDER IS CRITICAL

    // 1. Global exception handler — must be outermost
    app.UseMiddleware<GlobalExceptionMiddleware>();

    // 2. Security headers
    app.UseMiddleware<SecurityHeadersMiddleware>();

    // 3. Correlation ID (before logging so it appears in all log entries)
    app.UseMiddleware<CorrelationIdMiddleware>();

    // 4. Structured request/response logging
    app.UseMiddleware<RequestLoggingMiddleware>();

    // 5. HTTPS + HSTS
    if (!app.Environment.IsDevelopment())
        app.UseHsts();
    app.UseHttpsRedirection();

    // 6. Response compression
    app.UseResponseCompression();

    // 7. Swagger
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Enterprise API v1");
        c.RoutePrefix = "swagger";
        c.DisplayRequestDuration();
        c.EnableDeepLinking();
        c.EnablePersistAuthorization();
    });

    // 8. CORS — before authentication
    app.UseCors("DefaultPolicy");

    // 9. Rate limiting
    app.UseRateLimiter();

    // 10. Authentication & Authorization
    app.UseAuthentication();
    app.UseAuthorization();

    // 11. Response caching
    app.UseResponseCaching();

    // 12. Health checks
    app.MapHealthChecks("/health");

    // 13. Controllers
    app.MapControllers();

    Log.Information("Enterprise API ready. Swagger: /swagger | Health: /health");
    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Application startup failed.");
}
finally
{
    Log.CloseAndFlush();
}
