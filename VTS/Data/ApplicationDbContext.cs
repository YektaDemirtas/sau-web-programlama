using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VTS.Models;

namespace VTS.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Clinic> Clinics => Set<Clinic>();
    public DbSet<VetService> VetServices => Set<VetService>();
    public DbSet<Veterinarian> Veterinarians => Set<Veterinarian>();
    public DbSet<VeterinarianService> VeterinarianServices => Set<VeterinarianService>();
    public DbSet<VeterinarianAvailability> VeterinarianAvailabilities => Set<VeterinarianAvailability>();
    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<VaccinationRecord> VaccinationRecords => Set<VaccinationRecord>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<VetService>(entity =>
        {
            entity.HasOne(s => s.Clinic)
                .WithMany(c => c.Services)
                .HasForeignKey(s => s.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Veterinarian>(entity =>
        {
            entity.HasOne(v => v.Clinic)
                .WithMany(c => c.Veterinarians)
                .HasForeignKey(v => v.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(v => v.User)
                .WithOne(u => u.VeterinarianProfile)
                .HasForeignKey<Veterinarian>(v => v.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(v => v.UserId)
                .IsUnique();
        });

        builder.Entity<VeterinarianService>(entity =>
        {
            entity.HasKey(vs => new { vs.VeterinarianId, vs.VetServiceId });

            entity.HasOne(vs => vs.Veterinarian)
                .WithMany(v => v.VeterinarianServices)
                .HasForeignKey(vs => vs.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(vs => vs.VetService)
                .WithMany(s => s.VeterinarianServices)
                .HasForeignKey(vs => vs.VetServiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<VeterinarianAvailability>(entity =>
        {
            entity.HasOne(a => a.Veterinarian)
                .WithMany(v => v.Availabilities)
                .HasForeignKey(a => a.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(a => new { a.VeterinarianId, a.DayOfWeek });
        });

        builder.Entity<Pet>(entity =>
        {
            entity.HasOne(p => p.Owner)
                .WithMany(u => u.Pets)
                .HasForeignKey(p => p.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(p => p.OwnerId);
        });

        builder.Entity<VaccinationRecord>(entity =>
        {
            entity.HasOne(vr => vr.Pet)
                .WithMany(p => p.Vaccinations)
                .HasForeignKey(vr => vr.PetId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(vr => vr.Veterinarian)
                .WithMany()
                .HasForeignKey(vr => vr.VeterinarianId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(vr => new { vr.PetId, vr.NextDueDate });
        });

        builder.Entity<Appointment>(entity =>
        {
            entity.HasOne(a => a.Pet)
                .WithMany(p => p.Appointments)
                .HasForeignKey(a => a.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Veterinarian)
                .WithMany(v => v.Appointments)
                .HasForeignKey(a => a.VeterinarianId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.VetService)
                .WithMany(s => s.Appointments)
                .HasForeignKey(a => a.VetServiceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(a => new { a.VeterinarianId, a.AppointmentDate, a.StartTime });
        });
    }
}
