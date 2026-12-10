using Microsoft.AspNetCore.Identity;

namespace MedFlow.Extensions;

public static class Person1Features
{
    public static IServiceCollection AddPerson1Features(this IServiceCollection services)
    {
        services.ConfigureApplicationCookie(o =>
        {
            o.LoginPath = "/Account/Login";
            o.AccessDeniedPath = "/Account/Login";
        });
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));
        return services;
    }
}
