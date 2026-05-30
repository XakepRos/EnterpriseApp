using EnterpriseApp.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnterpriseApp.Infrastructure.Data;

//Seeds roles, admin user, and sample data on first run.
public class DatabaseSeeder
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(ApplicationDbContext context, UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager, ILogger<DatabaseSeeder> logger)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
        _logger = logger;
    }

    //public async Task SeedAsync()
    //{
    //    await _context.Database.MigrateAsync();
    //    await SeedRolesAsync();
    //    await SeedAdminUserAsync();
    //    await SeedCategoriesAsync();
    //    _logger.LogInformation("Database seeding completed.");
    //}

    public async Task SeedAsync()
    {
        try
        {
            await SeedRolesAsync();
            Console.WriteLine("Roles OK");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Roles FAILED");
            throw;
        }

        try
        {
            await SeedAdminUserAsync();
            Console.WriteLine("Admin OK");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Admin FAILED");
            throw;
        }

        try
        {
            await SeedCategoriesAsync();
            Console.WriteLine("Categories OK");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Categories FAILED");
            throw;
        }
    }

    private async Task SeedRolesAsync()
    {
        string[] roles = { "Admin", "Manager", "User" };
        foreach (var role in roles)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                await _roleManager.CreateAsync(new IdentityRole(role));
                _logger.LogInformation("Role '{Role}' created.", role);
            }
        }
    }

    private async Task SeedAdminUserAsync()
    {
        const string adminEmail = "admin@enterprise.com";
        if (await _userManager.FindByEmailAsync(adminEmail) != null) return;

        var admin = new ApplicationUser
        {
            FirstName = "System",
            LastName = "Administrator",
            Email = adminEmail,
            UserName = adminEmail,
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(admin, "Admin@123456!");
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(admin, "Admin");
            _logger.LogInformation("Admin user seeded: {Email}", adminEmail);
        }
    }

    private async Task SeedCategoriesAsync()
    {
        if (await _context.Categories.AnyAsync()) return;

        var categories = new[]
        {
            new Category { Name = "Electronics", Description = "Electronic devices and accessories", CreatedBy = "seeder" },
            new Category { Name = "Clothing", Description = "Apparel and fashion items", CreatedBy = "seeder" },
            new Category { Name = "Books", Description = "Physical and digital books", CreatedBy = "seeder" },
            new Category { Name = "Home & Garden", Description = "Home decor and garden supplies", CreatedBy = "seeder" },
        };

        await _context.Categories.AddRangeAsync(categories);
        await _context.SaveChangesAsync();
        _logger.LogInformation("Seed categories created.");
    }
}
