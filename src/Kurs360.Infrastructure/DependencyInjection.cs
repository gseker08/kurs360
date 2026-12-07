using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kurs360.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("Default")
                 ?? throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil.");
        services.AddDbContext<Kurs360DbContext>(o => o.UseSqlServer(cs));
        services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        return services;
    }
}
