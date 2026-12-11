using Livumile.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Livumile.Data
{
    public class ApplicationDbContext : IdentityDbContext<IdentityUser>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // Application database tables
        public DbSet<Service> Services { get; set; }

        public DbSet<Appointment> Appointments { get; set; }

        public DbSet<Payment> Payments { get; set; }
        public DbSet<DateClosure> DateClosures { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.Entity<Appointment>()
    .HasIndex(a => a.AppointmentDate)
    .IsUnique()
    .HasFilter("\"Status\" <> 'Cancelled'");
            builder.Entity<DateClosure>()
    .HasIndex(d => d.ClosedDate)
    .IsUnique();
            builder.Entity<Payment>()
    .HasIndex(p => p.PaymentReference)
    .IsUnique();

            builder.Entity<Payment>()
                .HasIndex(p => p.AppointmentId)
                .IsUnique();
            builder.Entity<Payment>()
    .HasIndex(p => p.PayFastPaymentId)
    .IsUnique()
    .HasFilter("\"PayFastPaymentId\" IS NOT NULL");

            builder.Entity<Service>().HasData(
               
               new Service
               {
                   Id = 1,
                   Name = "One-on-One Consultation",
                   Description = "A private one-on-one consultation with Khehla Manjoro. R500 per person.",
                   Price = 500,
                   DurationMinutes = 60,
                   IsActive = true
               },
                
                new Service
                {
                    Id = 2,
                    Name = "Online Consultation",
                    Description = "A private online consultation with Khehla Manjoro. R550 per person.",
                    Price = 550,
                    DurationMinutes = 60,
                    IsActive = true
                },
               new Service
               {
                   Id = 3,
                   Name = "Family Consultation",
                   Description = "A private family consultation with Khehla Manjoro. R400 per person.",
                   Price = 400,
                   DurationMinutes = 60,
                   IsActive = true
               }
            );

        }
    }
}