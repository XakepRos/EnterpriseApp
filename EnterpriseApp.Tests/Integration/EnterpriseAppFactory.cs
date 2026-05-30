using EnterpriseApp.Core.Entities;
using EnterpriseApp.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.VisualStudio.TestPlatform.TestHost;

namespace EnterpriseApp.Tests.Integration;

// In-process test server using EF In-Memory database.
// Isolates integration tests from real SQL Server.
public class EnterpriseAppFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            // Remove real DB context
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<ApplicationDbContext>();

            // Use In-Memory DB
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseInMemoryDatabase($"TestDb_{Guid.NewGuid()}"));

            // Seed a test user
            var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            ctx.Database.EnsureCreated();

            var userMgr = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleMgr = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            foreach (var role in new[] { "Admin", "Manager", "User" })
                if (!roleMgr.RoleExistsAsync(role).Result)
                    roleMgr.CreateAsync(new IdentityRole(role)).Wait();

            var adminUser = new ApplicationUser
            {
                FirstName = "Test", LastName = "Admin",
                Email = "testadmin@test.com", UserName = "testadmin@test.com",
                EmailConfirmed = true, IsActive = true
            };
            if (userMgr.FindByEmailAsync(adminUser.Email).Result == null)
            {
                userMgr.CreateAsync(adminUser, "TestAdmin@123!").Wait();
                userMgr.AddToRoleAsync(adminUser, "Admin").Wait();
            }

            // Seed a category
            if (!ctx.Categories.Any())
            {
                ctx.Categories.Add(new Category { Id = 1, Name = "Test Category", CreatedBy = "seed" });
                ctx.SaveChanges();
            }
        });
    }
}
