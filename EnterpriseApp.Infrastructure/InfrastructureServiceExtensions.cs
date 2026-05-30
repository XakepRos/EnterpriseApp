using EnterpriseApp.Application.Services;
using EnterpriseApp.Core.Interfaces;
using EnterpriseApp.Infrastructure.Data;
using EnterpriseApp.Infrastructure.Identity;
using EnterpriseApp.Infrastructure.Repositories;
using EnterpriseApp.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnterpriseApp.Infrastructure;

// Infrastructure layer DI registration — keeps Program.cs clean (SRP).
public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        // ── EF Core SQL Server ────────────────────────────────────────────────
        services.AddDbContext<ApplicationDbContext>(options =>
        {
            //options.UseSqlServer(config.GetConnectionString("DefaultConnection"), sqlOptions =>
            //{
            //    sqlOptions.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);
            //    sqlOptions.CommandTimeout(30);
            //    sqlOptions.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
            //});

            // ── EF Core Npgsql Server ────────────────────────────────────────────────
            options.UseNpgsql(config.GetConnectionString("DefaultConnection"),npgsqlOptions =>
            {
                npgsqlOptions.MigrationsAssembly(
                    typeof(ApplicationDbContext).Assembly.FullName);

                npgsqlOptions.CommandTimeout(30);
            });
        });

        // ── Repositories & Unit of Work ───────────────────────────────────────
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();

        // ── Security ──────────────────────────────────────────────────────────
        services.AddScoped<ITokenService, TokenService>();

        // ── Current User ──────────────────────────────────────────────────────
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        // ── Caching ───────────────────────────────────────────────────────────
        services.AddMemoryCache();
        services.AddSingleton<ICacheService, InMemoryCacheService>();

        // ── Application Services (inner first, then decorator) ────────────────
        // Register concrete ProductService as the inner implementation
        services.AddScoped<ProductService>();
        // Register CachedProductService as the IProductService consumer sees
        services.AddScoped<IProductService>(sp =>
            new CachedProductService(
                sp.GetRequiredService<ProductService>(),
                sp.GetRequiredService<ICacheService>(),
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<CachedProductService>>()
            ));

        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IAuthService, AuthService>();

        // ── Seeder ────────────────────────────────────────────────────────────
        services.AddScoped<DatabaseSeeder>();

        return services;
    }
}
