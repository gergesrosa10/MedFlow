using MedFlow.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Drawing;

namespace MedFlow.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<int>, int>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
         : base(options)
        {
        }
        // Users
        public DbSet<ApplicationUser> ApplicationUsers { get; set; }

        // Organizations
        public DbSet<Organization> Organizations { get; set; }
        public DbSet<OrganizationUser> OrganizationUsers { get; set; }

        // Medical Facilities
        public DbSet<MedicalFacility> MedicalFacilities { get; set; }

        // Blood
        public DbSet<BloodType> BloodTypes { get; set; }
        public DbSet<BloodInventory> BloodInventories { get; set; }

        // Donors
        public DbSet<DonorProfile> DonorProfiles { get; set; }
        public DbSet<DonorResponse> DonorResponses { get; set; }

        // Individual Blood Requests
        public DbSet<IndividualBloodRequest> IndividualBloodRequests { get; set; }

        // Organization Blood Requests
        public DbSet<OrganizationBloodRequest> OrganizationBloodRequests { get; set; }
        public DbSet<OrganizationResponse> OrganizationResponses { get; set; }

        // Appointments
        public DbSet<Appointment> Appointments { get; set; }
        public DbSet<AppointmentSlot> AppointmentSlots { get; set; }

        // Notifications
        public DbSet<Notification> Notifications { get; set; }

        // Reports
        public DbSet<Report> Reports { get; set; }

        // Admin audit trail
        public DbSet<AdminActionLog> AdminActionLogs { get; set; }

        // Hospital Settings
        public DbSet<HospitalPublicSettings> HospitalPublicSettings { get; set; }
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<OrganizationUser>()
                .HasIndex(ou => new { ou.OrganizationID, ou.UserID })
                .IsUnique();

            builder.Entity<DonorProfile>().HasIndex(d => d.UserID).IsUnique();
            builder.Entity<DonorResponse>().HasIndex(d => new { d.RequestID, d.DonorProfileID }).IsUnique();
            builder.Entity<BloodInventory>().HasIndex(i => new { i.OrganizationID, i.BloodTypeID }).IsUnique();
            builder.Entity<HospitalPublicSettings>().HasIndex(s => s.OrganizationID).IsUnique();

            builder.Entity<DonorResponse>()
                .HasOne(dr => dr.Request)
                .WithMany(ibr => ibr.DonorResponses)
                .HasForeignKey(dr => dr.RequestID)
                .OnDelete(DeleteBehavior.NoAction);

            // Prevent multiple cascade paths between User, DonorProfile and Appointment
            builder.Entity<Appointment>()
                .HasOne(a => a.DonorProfile)
                .WithMany()
                .HasForeignKey(a => a.DonorProfileID)
                .OnDelete(DeleteBehavior.NoAction);
            builder.Entity<OrganizationResponse>()
                .HasOne(r => r.RespondingOrganization)
                .WithMany()
                .HasForeignKey(r => r.RespondingOrganizationID)
                .OnDelete(DeleteBehavior.NoAction);
        }

    }
}
