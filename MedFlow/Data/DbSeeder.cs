using MedFlow.Models;
using MedFlow.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MedFlow.Data;

/// <summary>Creates the database, roles, blood types, sample facility directory and the admin account.</summary>
public static class DbSeeder
{
    public static readonly string[] Roles = ["Admin", "Individual", "Organization"];

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
        foreach (var role in Roles)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole<int>(role));

        if (!await db.BloodTypes.AnyAsync())
        {
            foreach (var name in new[] { "A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-" })
                db.BloodTypes.Add(new BloodType { BloodTypeName = name });
            await db.SaveChangesAsync();
        }

        if (!await db.MedicalFacilities.AnyAsync())
        {
            db.MedicalFacilities.AddRange(
                Facility("Assiut University Hospital", FacilityType.Hospital, "El Gamaa St, Assiut", "Assiut"),
                Facility("Al Azhar University Hospital", FacilityType.Hospital, "Assiut Al Gadida", "Assiut"),
                Facility("Assiut Central Blood Bank", FacilityType.BloodBank, "Al Mahatta Sq, Assiut", "Assiut"),
                Facility("Kasr Al Ainy Hospital", FacilityType.Hospital, "Kasr Al Ainy St, Cairo", "Cairo"),
                Facility("Cairo Central Blood Bank", FacilityType.BloodBank, "Agouza, Cairo", "Cairo"),
                Facility("Alexandria Main University Hospital", FacilityType.Hospital, "El Khartoum Sq, Alexandria", "Alexandria"));
            await db.SaveChangesAsync();
        }

        // Admin account comes from configuration so no password is hard-coded in production.
        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password))
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            if (await users.FindByEmailAsync(email) == null)
            {
                var admin = new ApplicationUser
                {
                    FullName = "MedFlow Admin", Email = email, UserName = email, EmailConfirmed = true,
                    CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
                };
                if ((await users.CreateAsync(admin, password)).Succeeded)
                    await users.AddToRoleAsync(admin, "Admin");
            }
        }
    }

    private static MedicalFacility Facility(string name, FacilityType type, string address, string city) => new()
    {
        FacilityName = name, FacilityType = type, Address = address, Location = city,
        IsRegisteredOnPlatform = false, FacilityStatus = FacilityStatus.Active
    };
}
