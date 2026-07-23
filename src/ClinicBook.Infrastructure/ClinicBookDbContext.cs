using ClinicBook.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Infrastructure;

public class ClinicBookDbContext(DbContextOptions<ClinicBookDbContext> options) : DbContext(options)
{
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Doctor>(b =>
        {
            b.Property(d => d.Name).HasMaxLength(100);
            b.Property(d => d.Specialty).HasMaxLength(100);
            // Cascade: deleting a doctor deletes their working hours
            b.HasMany(d => d.WorkingHours).WithOne().HasForeignKey(w => w.DoctorId);
        });

        modelBuilder.Entity<Patient>(b =>
        {
            b.Property(p => p.Name).HasMaxLength(100);
            b.Property(p => p.Email).HasMaxLength(320);
            b.HasIndex(p => p.Email).IsUnique();
        });

        modelBuilder.Entity<Appointment>(b =>
        {
            // Clinic-local times: no time zone, no UTC conversion
            b.Property(a => a.StartTime).HasColumnType("timestamp without time zone");
            b.Property(a => a.EndTime).HasColumnType("timestamp without time zone");
            b.Property(a => a.CreatedAt).HasColumnType("timestamp without time zone");
            b.Property(a => a.Reason).HasMaxLength(500);
            b.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            b.HasIndex(a => new { a.DoctorId, a.StartTime });
            b.HasOne<Doctor>().WithMany().HasForeignKey(a => a.DoctorId);
            b.HasOne<Patient>().WithMany().HasForeignKey(a => a.PatientId);
        });
    }
}
