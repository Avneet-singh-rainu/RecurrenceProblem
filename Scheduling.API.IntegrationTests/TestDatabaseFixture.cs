using Microsoft.EntityFrameworkCore;
using Scheduling.API.Data;
using Scheduling.API.Data.Entities;

namespace Scheduling.API.IntegrationTests;

/// <summary>
/// Shared test database fixture for integration tests.
/// Creates a real SQL Server test database that's an exact replica of the production schema.
/// Database is recreated for each test run to ensure clean state.
/// </summary>
public class TestDatabaseFixture : IDisposable
{
    public ApplicationDbContext Context { get; private set; }
    
    private const string ConnectionString = "Server=CYRAS\\MSSQLSERVER02;Database=HealthcareSchedulingDB_Test;Trusted_Connection=true;MultipleActiveResultSets=true;TrustServerCertificate=true";
    
    public TestDatabaseFixture()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;

        Context = new ApplicationDbContext(options);
        
        // Delete and recreate database for clean slate (applies all migrations)
        Context.Database.EnsureDeleted();
        Context.Database.EnsureCreated();
        
        SeedTestData();
    }

    private void SeedTestData()
    {
        // Seed Clients
        var client1 = new Client
        {
            FirstName = "John",
            LastName = "Doe",
            Email = "john.doe@example.com",
            Phone = "555-0101",
            Address = "123 Main St",
            City = "Springfield",
            State = "IL",
            ZipCode = "62701",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var client2 = new Client
        {
            FirstName = "Jane",
            LastName = "Smith",
            Email = "jane.smith@example.com",
            Phone = "555-0102",
            Address = "456 Oak Ave",
            City = "Springfield",
            State = "IL",
            ZipCode = "62702",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var client3 = new Client
        {
            FirstName = "Robert",
            LastName = "Johnson",
            Email = "robert.j@example.com",
            Phone = "555-0103",
            Address = "789 Elm St",
            City = "Springfield",
            State = "IL",
            ZipCode = "62703",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        Context.Clients.AddRange(client1, client2, client3);
        Context.SaveChanges();

        // Seed Caregivers
        var caregiver1 = new Caregiver
        {
            FirstName = "Alice",
            LastName = "Williams",
            Email = "alice.w@caregivers.com",
            Phone = "555-1001",
            Address = "100 Care St",
            City = "Springfield",
            State = "IL",
            ZipCode = "62701",
            CertificationLevel = "Advanced",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var caregiver2 = new Caregiver
        {
            FirstName = "Bob",
            LastName = "Martinez",
            Email = "bob.m@caregivers.com",
            Phone = "555-1002",
            Address = "200 Care St",
            City = "Springfield",
            State = "IL",
            ZipCode = "62701",
            CertificationLevel = "Intermediate",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var caregiver3 = new Caregiver
        {
            FirstName = "Carol",
            LastName = "Davis",
            Email = "carol.d@caregivers.com",
            Phone = "555-1003",
            Address = "300 Care St",
            City = "Springfield",
            State = "IL",
            ZipCode = "62701",
            CertificationLevel = "Expert",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        Context.Caregivers.AddRange(caregiver1, caregiver2, caregiver3);
        Context.SaveChanges();

        // Seed Caregiver Constraints
        var constraint1 = new CaregiverConstraints
        {
            CaregiverId = caregiver1.CaregiverId,
            MaxDailyHours = 12,
            MaxWeeklyHours = 50,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var constraint2 = new CaregiverConstraints
        {
            CaregiverId = caregiver2.CaregiverId,
            MaxDailyHours = 10,
            MaxWeeklyHours = 40,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var constraint3 = new CaregiverConstraints
        {
            CaregiverId = caregiver3.CaregiverId,
            MaxDailyHours = 16,
            MaxWeeklyHours = 60,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        Context.CaregiverConstraints.AddRange(constraint1, constraint2, constraint3);
        Context.SaveChanges();

        // Seed Caregiver Compliance (License, Insurance, Certification)
        // Caregiver 1 - All valid
        var compliance1a = new CaregiverCompliance
        {
            CaregiverId = caregiver1.CaregiverId,
            RequirementType = "License",
            ExpirationDate = DateTime.Today.AddMonths(6),
            IsCompliant = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var compliance1b = new CaregiverCompliance
        {
            CaregiverId = caregiver1.CaregiverId,
            RequirementType = "Insurance",
            ExpirationDate = DateTime.Today.AddYears(1),
            IsCompliant = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        
        // Caregiver 2 - EXPIRED License!
        var compliance2a = new CaregiverCompliance
        {
            CaregiverId = caregiver2.CaregiverId,
            RequirementType = "License",
            ExpirationDate = DateTime.Today.AddDays(-30), // EXPIRED
            IsCompliant = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var compliance2b = new CaregiverCompliance
        {
            CaregiverId = caregiver2.CaregiverId,
            RequirementType = "Insurance",
            ExpirationDate = DateTime.Today.AddYears(1),
            IsCompliant = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        
        // Caregiver 3 - All valid
        var compliance3a = new CaregiverCompliance
        {
            CaregiverId = caregiver3.CaregiverId,
            RequirementType = "License",
            ExpirationDate = DateTime.Today.AddYears(3),
            IsCompliant = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var compliance3b = new CaregiverCompliance
        {
            CaregiverId = caregiver3.CaregiverId,
            RequirementType = "Insurance",
            ExpirationDate = DateTime.Today.AddYears(3),
            IsCompliant = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        Context.CaregiverCompliances.AddRange(compliance1a, compliance1b, compliance2a, compliance2b, compliance3a, compliance3b);
        Context.SaveChanges();

        // Seed Caregiver Unavailability
        var unavail1 = new CaregiverUnavailability
        {
            CaregiverId = caregiver1.CaregiverId,
            StartDate = DateTime.Today.AddDays(10),
            EndDate = DateTime.Today.AddDays(15),
            Reason = "Vacation",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var unavail2 = new CaregiverUnavailability
        {
            CaregiverId = caregiver2.CaregiverId,
            StartDate = DateTime.Today.AddDays(20),
            EndDate = DateTime.Today.AddDays(22),
            Reason = "Training",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        Context.CaregiverUnavailabilities.AddRange(unavail1, unavail2);
        Context.SaveChanges();

        // Seed Caregiver-Client Preferences
        var pref1 = new CaregiverClientPreference
        {
            CaregiverId = caregiver1.CaregiverId,
            ClientId = client3.ClientId,
            PreferenceType = "NotPreferred",
            Notes = "Scheduling conflicts in the past",
            CreatedAt = DateTime.UtcNow
        };
        Context.CaregiverClientPreferences.Add(pref1);
        Context.SaveChanges();
    }

    public void Dispose()
    {
        Context.Dispose();
    }
    
    /// <summary>
    /// Creates a fresh context for each test (shares the same test database)
    /// </summary>
    public ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;

        return new ApplicationDbContext(options);
    }
}

[CollectionDefinition("Database collection")]
public class DatabaseCollection : ICollectionFixture<TestDatabaseFixture>
{
    // This class has no code, and is never created. Its purpose is simply
    // to be the place to apply [CollectionDefinition] and all the
    // ICollectionFixture<> interfaces.
}
