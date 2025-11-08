using Microsoft.EntityFrameworkCore;
using Scheduling.API.Data.Entities;

namespace Scheduling.API.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Client> Clients { get; set; }
    public DbSet<Caregiver> Caregivers { get; set; }
    public DbSet<Schedule> Schedules { get; set; }
    public DbSet<SchedulePattern> SchedulePatterns { get; set; }
    public DbSet<CaregiverConstraints> CaregiverConstraints { get; set; }
    public DbSet<CaregiverUnavailability> CaregiverUnavailabilities { get; set; }
    public DbSet<ClientAuthorization> ClientAuthorizations { get; set; }
    public DbSet<CaregiverClientPreference> CaregiverClientPreferences { get; set; }
    public DbSet<CaregiverAvailability> CaregiverAvailabilities { get; set; }
    public DbSet<CaregiverCompliance> CaregiverCompliances { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Client configuration
        modelBuilder.Entity<Client>(entity =>
        {
            entity.HasKey(e => e.ClientId);
            entity.Property(e => e.FirstName).IsRequired().HasMaxLength(50);
            entity.Property(e => e.LastName).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.ZipCode).HasMaxLength(10);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.ModifiedAt).HasColumnType("datetime2(0)");
            entity.HasIndex(e => new { e.LastName, e.FirstName });
        });

        // Caregiver configuration
        modelBuilder.Entity<Caregiver>(entity =>
        {
            entity.HasKey(e => e.CaregiverId);
            entity.Property(e => e.FirstName).IsRequired().HasMaxLength(50);
            entity.Property(e => e.LastName).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.ZipCode).HasMaxLength(10);
            entity.Property(e => e.CertificationLevel).HasMaxLength(50);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.ModifiedAt).HasColumnType("datetime2(0)");
            entity.HasIndex(e => new { e.LastName, e.FirstName });
        });

        // Schedule configuration
        modelBuilder.Entity<Schedule>(entity =>
        {
            entity.HasKey(e => e.ScheduleId);
            entity.HasOne(e => e.Client)
                  .WithMany(c => c.Schedules)
                  .HasForeignKey(e => e.ClientId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.StartDate).HasColumnType("date");
            entity.Property(e => e.EndDate).HasColumnType("date");
            entity.Property(e => e.RecurrenceRule).IsRequired().HasMaxLength(50).HasDefaultValue("1 1");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.ModifiedAt).HasColumnType("datetime2(0)");
            entity.HasIndex(e => e.ClientId);
            entity.HasIndex(e => new { e.StartDate, e.EndDate });
            entity.ToTable(t => t.HasCheckConstraint("CK_Schedule_ValidPeriod", "[StartDate] <= ISNULL([EndDate], '9999-12-31')"));
        });

        // SchedulePattern configuration
        modelBuilder.Entity<SchedulePattern>(entity =>
        {
            entity.HasKey(e => e.PatternId);
            entity.HasOne(e => e.Schedule)
                  .WithMany(s => s.Patterns)
                  .HasForeignKey(e => e.ScheduleId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Caregiver)
                  .WithMany(c => c.SchedulePatterns)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.StartDate).HasColumnType("date");
            entity.Property(e => e.EndDate).HasColumnType("date");
            entity.Property(e => e.ServiceType).HasMaxLength(100);
            entity.Property(e => e.RecurrenceRule).IsRequired().HasMaxLength(50).HasDefaultValue("1 1");
            entity.Property(e => e.HourlyRate).HasColumnType("decimal(10,2)");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.ModifiedAt).HasColumnType("datetime2(0)");
            entity.HasIndex(e => e.ScheduleId);
            entity.HasIndex(e => e.CaregiverId);
            entity.HasIndex(e => new { e.StartDate, e.EndDate });
            entity.ToTable(t => t.HasCheckConstraint("CK_SchedulePattern_ValidPeriod", "[StartDate] <= [EndDate]"));
        });

        // CaregiverConstraints configuration
        modelBuilder.Entity<CaregiverConstraints>(entity =>
        {
            entity.HasKey(e => e.ConstraintId);
            entity.HasOne(e => e.Caregiver)
                  .WithMany(c => c.Constraints)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.MaxDailyHours).HasDefaultValue(16);
            entity.Property(e => e.MaxWeeklyHours).HasDefaultValue(60);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.ModifiedAt).HasColumnType("datetime2(0)");
            entity.HasIndex(e => e.CaregiverId);
        });

        // CaregiverUnavailability configuration
        modelBuilder.Entity<CaregiverUnavailability>(entity =>
        {
            entity.HasKey(e => e.UnavailabilityId);
            entity.HasOne(e => e.Caregiver)
                  .WithMany(c => c.Unavailabilities)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.StartDate).HasColumnType("date");
            entity.Property(e => e.EndDate).HasColumnType("date");
            entity.Property(e => e.Reason).HasMaxLength(200);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.ModifiedAt).HasColumnType("datetime2(0)");
            entity.HasIndex(e => e.CaregiverId);
            entity.HasIndex(e => new { e.StartDate, e.EndDate });
        });

        // ClientAuthorization configuration
        modelBuilder.Entity<ClientAuthorization>(entity =>
        {
            entity.HasKey(e => e.AuthorizationId);
            entity.HasOne(e => e.Client)
                  .WithMany(c => c.Authorizations)
                  .HasForeignKey(e => e.ClientId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.StartDate).HasColumnType("date");
            entity.Property(e => e.EndDate).HasColumnType("date");
            entity.Property(e => e.AuthorizedHours).HasColumnType("decimal(10,2)");
            entity.Property(e => e.AuthorizationNumber).HasMaxLength(50);
            entity.Property(e => e.InsuranceProvider).HasMaxLength(100);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.ModifiedAt).HasColumnType("datetime2(0)");
            entity.HasIndex(e => e.ClientId);
            entity.HasIndex(e => new { e.StartDate, e.EndDate });
        });

        // CaregiverClientPreference configuration
        modelBuilder.Entity<CaregiverClientPreference>(entity =>
        {
            entity.HasKey(e => e.PreferenceId);
            entity.HasOne(e => e.Caregiver)
                  .WithMany(cg => cg.Preferences)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Client)
                  .WithMany(c => c.Preferences)
                  .HasForeignKey(e => e.ClientId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.PreferenceType).IsRequired().HasMaxLength(20).HasDefaultValue("Neutral");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("GETUTCDATE()");
            entity.HasIndex(e => new { e.CaregiverId, e.ClientId }).IsUnique();
        });

        // CaregiverAvailability configuration
        modelBuilder.Entity<CaregiverAvailability>(entity =>
        {
            entity.HasKey(e => e.AvailabilityId);
            entity.HasOne(e => e.Caregiver)
                  .WithMany(c => c.Availabilities)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.IsAvailable).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("GETUTCDATE()");
            entity.HasIndex(e => e.CaregiverId);
            entity.HasIndex(e => new { e.CaregiverId, e.DayOfWeek, e.StartTime, e.EndTime }).IsUnique();
        });

        // CaregiverCompliance configuration
        modelBuilder.Entity<CaregiverCompliance>(entity =>
        {
            entity.HasKey(e => e.ComplianceId);
            entity.HasOne(e => e.Caregiver)
                  .WithMany(c => c.Compliances)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.RequirementType).HasMaxLength(100);
            entity.Property(e => e.IsCompliant).HasDefaultValue(true);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.ModifiedAt).HasColumnType("datetime2(0)");
            entity.HasIndex(e => e.CaregiverId);
        });
    }
}
