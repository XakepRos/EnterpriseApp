using EnterpriseApp.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EnterpriseApp.Application;


// Application layer DI registration.
// AutoMapper and FluentValidation registrations are intentionally omitted here —
// their extension methods (AddAutoMapper, AddValidatorsFromAssemblyContaining) live in
// AutoMapper.Extensions.Microsoft.DependencyInjection and FluentValidation.AspNetCore,
// both of which are referenced only in the API project.
// Those two lines are called directly in Program.cs where the packages are available.
public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IAuthService, AuthService>();

        return services;
    }
}
