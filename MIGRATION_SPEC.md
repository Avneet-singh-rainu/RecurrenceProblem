# Healthcare Scheduling System - Migration Specification
## PostgreSQL Console App → ASP.NET Core Web API + EF Core + MS SQL Server

---

## 📋 Executive Summary

**Current System:**
- Console application (.NET 8)
- PostgreSQL database with Npgsql
- Raw SQL queries via ScheduleRepository
- Manual transaction management
- Interactive command-line interface

**Target System:**
- ASP.NET Core 8.0 Web API
- MS SQL Server database
- Entity Framework Core 8.0
- RESTful API endpoints
- JSON-based request/response
- Swagger/OpenAPI documentation

---

## 🏗️ System Architecture Overview

### Current Architecture
```
┌─────────────────────────┐
│   Console Application   │
│    (Program.cs)         │
└───────────┬─────────────┘
            │
┌───────────▼─────────────┐
│   Service Layer         │
│ - InsertService         │
│ - UpdateService         │
│ - DeleteService         │
│ - ConflictDetection     │
└───────────┬─────────────┘
            │
┌───────────▼─────────────┐
│  Repository Layer       │
│ - ScheduleRepository    │
│   (Raw SQL + Npgsql)    │
└───────────┬─────────────┘
            │
┌───────────▼─────────────┐
│   PostgreSQL Database   │
│ - 14 tables             │
│ - FK relationships      │
└─────────────────────────┘
```

### Target Architecture
```
┌─────────────────────────────────────┐
│      ASP.NET Core Web API           │
│    - Controllers                    │
│    - Middleware (Auth, Logging)     │
│    - Swagger UI                     │
└────────────┬────────────────────────┘
             │
┌────────────▼────────────────────────┐
│   Application Layer (Services)      │
│ - IScheduleService                  │
│ - IConflictDetectionService         │
│ - ICaregiverService                 │
│ - IClientService                    │
└────────────┬────────────────────────┘
             │
┌────────────▼────────────────────────┐
│   Data Access Layer (EF Core)       │
│ - ApplicationDbContext              │
│ - Entity Models                     │
│ - Repositories (optional)           │
└────────────┬────────────────────────┘
             │
┌────────────▼────────────────────────┐
│     MS SQL Server Database          │
│ - 14 tables (migrated schema)       │
│ - Indexes, FK constraints           │
└─────────────────────────────────────┘
```

---

## 🗄️ Database Schema Migration

### Tables to Migrate (14 total)

#### 1. **Core Entity Tables**

**client**
```sql
-- PostgreSQL (Current)
CREATE TABLE client (
    client_id SERIAL PRIMARY KEY,
    client_name VARCHAR(100) NOT NULL UNIQUE,
    email VARCHAR(150),
    phone VARCHAR(20),
    address TEXT,
    city VARCHAR(50),
    state VARCHAR(50),
    zip_code VARCHAR(10),
    emergency_contact VARCHAR(100),
    emergency_phone VARCHAR(20),
    medical_notes TEXT,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW()
);

-- MS SQL Server (Target)
CREATE TABLE Client (
    ClientId INT IDENTITY(1,1) PRIMARY KEY,
    ClientName NVARCHAR(100) NOT NULL UNIQUE,
    Email NVARCHAR(150),
    Phone NVARCHAR(20),
    Address NVARCHAR(MAX),
    City NVARCHAR(50),
    State NVARCHAR(50),
    ZipCode NVARCHAR(10),
    EmergencyContact NVARCHAR(100),
    EmergencyPhone NVARCHAR(20),
    MedicalNotes NVARCHAR(MAX),
    CreatedOn DATETIME2 DEFAULT GETDATE(),
    ModifiedOn DATETIME2 DEFAULT GETDATE()
);
```

**caregiver**
```sql
-- PostgreSQL (Current)
CREATE TABLE caregiver (
    caregiver_id SERIAL PRIMARY KEY,
    caregiver_name VARCHAR(100) NOT NULL UNIQUE,
    email VARCHAR(150),
    phone VARCHAR(20),
    address TEXT,
    city VARCHAR(50),
    state VARCHAR(50),
    zip_code VARCHAR(10),
    skill_level VARCHAR(50),
    hourly_rate DECIMAL(10,2),
    hire_date DATE,
    is_active BOOLEAN DEFAULT TRUE,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW()
);

-- MS SQL Server (Target)
CREATE TABLE Caregiver (
    CaregiverId INT IDENTITY(1,1) PRIMARY KEY,
    CaregiverName NVARCHAR(100) NOT NULL UNIQUE,
    Email NVARCHAR(150),
    Phone NVARCHAR(20),
    Address NVARCHAR(MAX),
    City NVARCHAR(50),
    State NVARCHAR(50),
    ZipCode NVARCHAR(10),
    SkillLevel NVARCHAR(50),
    HourlyRate DECIMAL(10,2),
    HireDate DATE,
    IsActive BIT DEFAULT 1,
    CreatedOn DATETIME2 DEFAULT GETDATE(),
    ModifiedOn DATETIME2 DEFAULT GETDATE()
);
```

#### 2. **Schedule Tables**

**schedule**
```sql
-- PostgreSQL (Current)
CREATE TABLE schedule (
    schedule_id SERIAL PRIMARY KEY,
    client_id INTEGER NOT NULL REFERENCES client(client_id) ON DELETE CASCADE,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    recurrence_rule VARCHAR(50) NOT NULL,
    is_active BOOLEAN DEFAULT TRUE,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW(),
    CONSTRAINT valid_schedule_period CHECK (start_date <= end_date)
);

-- MS SQL Server (Target)
CREATE TABLE Schedule (
    ScheduleId INT IDENTITY(1,1) PRIMARY KEY,
    ClientId INT NOT NULL FOREIGN KEY REFERENCES Client(ClientId) ON DELETE CASCADE,
    StartDate DATE NOT NULL,
    EndDate DATE NOT NULL,
    RecurrenceRule NVARCHAR(50) NOT NULL,
    IsActive BIT DEFAULT 1,
    CreatedOn DATETIME2 DEFAULT GETDATE(),
    ModifiedOn DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT CHK_Schedule_ValidPeriod CHECK (StartDate <= EndDate)
);
```

**schedule_pattern**
```sql
-- PostgreSQL (Current)
CREATE TABLE schedule_pattern (
    pattern_id SERIAL PRIMARY KEY,
    schedule_id INTEGER NOT NULL REFERENCES schedule(schedule_id) ON DELETE CASCADE,
    caregiver_id INTEGER NOT NULL REFERENCES caregiver(caregiver_id) ON DELETE CASCADE,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    start_time TIME NOT NULL,
    end_time TIME NOT NULL,
    service_type VARCHAR(100),
    recurrence_rule VARCHAR(50) NOT NULL,
    hourly_rate DECIMAL(10,2),
    is_active BOOLEAN DEFAULT TRUE,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW(),
    CONSTRAINT valid_pattern_period CHECK (start_date <= end_date),
    CONSTRAINT valid_time_period CHECK (start_time < end_time)
);

-- MS SQL Server (Target)
CREATE TABLE SchedulePattern (
    PatternId INT IDENTITY(1,1) PRIMARY KEY,
    ScheduleId INT NOT NULL FOREIGN KEY REFERENCES Schedule(ScheduleId) ON DELETE CASCADE,
    CaregiverId INT NOT NULL FOREIGN KEY REFERENCES Caregiver(CaregiverId),
    StartDate DATE NOT NULL,
    EndDate DATE NOT NULL,
    StartTime TIME NOT NULL,
    EndTime TIME NOT NULL,
    ServiceType NVARCHAR(100),
    RecurrenceRule NVARCHAR(50) NOT NULL,
    HourlyRate DECIMAL(10,2),
    IsActive BIT DEFAULT 1,
    CreatedOn DATETIME2 DEFAULT GETDATE(),
    ModifiedOn DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT CHK_SchedulePattern_ValidPeriod CHECK (StartDate <= EndDate),
    CONSTRAINT CHK_SchedulePattern_ValidTime CHECK (StartTime < EndTime)
);
```

#### 3. **Caregiver Constraint Tables**

**caregiver_constraints**
```sql
-- PostgreSQL → MS SQL Server
CREATE TABLE CaregiverConstraints (
    ConstraintId INT IDENTITY(1,1) PRIMARY KEY,
    CaregiverId INT NOT NULL FOREIGN KEY REFERENCES Caregiver(CaregiverId) ON DELETE CASCADE,
    MaxDailyHours INT DEFAULT 16,
    MaxWeeklyHours INT DEFAULT 60,
    LicenseNumber NVARCHAR(50),
    LicenseExpiry DATE,
    InsuranceNumber NVARCHAR(50),
    InsuranceExpiry DATE,
    CertificationType NVARCHAR(100),
    CertificationExpiry DATE,
    IsActive BIT DEFAULT 1,
    CreatedOn DATETIME2 DEFAULT GETDATE(),
    ModifiedOn DATETIME2 DEFAULT GETDATE()
);
```

**caregiver_unavailability**
```sql
-- PostgreSQL → MS SQL Server
CREATE TABLE CaregiverUnavailability (
    UnavailabilityId INT IDENTITY(1,1) PRIMARY KEY,
    CaregiverId INT NOT NULL FOREIGN KEY REFERENCES Caregiver(CaregiverId) ON DELETE CASCADE,
    StartDate DATE NOT NULL,
    EndDate DATE NOT NULL,
    StartTime TIME,
    EndTime TIME,
    Reason NVARCHAR(200),
    IsApproved BIT DEFAULT 0,
    CreatedOn DATETIME2 DEFAULT GETDATE(),
    ModifiedOn DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT CHK_Unavailability_ValidDate CHECK (StartDate <= EndDate),
    CONSTRAINT CHK_Unavailability_ValidTime CHECK (StartTime IS NULL OR EndTime IS NULL OR StartTime <= EndTime)
);
```

#### 4. **Client Authorization**

**client_authorization**
```sql
-- PostgreSQL → MS SQL Server
CREATE TABLE ClientAuthorization (
    AuthorizationId INT IDENTITY(1,1) PRIMARY KEY,
    ClientId INT NOT NULL FOREIGN KEY REFERENCES Client(ClientId) ON DELETE CASCADE,
    AuthorizationStart DATE NOT NULL,
    AuthorizationEnd DATE NOT NULL,
    MaxWeeklyHours INT DEFAULT 40,
    MaxDailyHours INT DEFAULT 8,
    TotalAuthorizedHours INT,
    ServiceType NVARCHAR(100),
    InsuranceProvider NVARCHAR(100),
    AuthorizationNumber NVARCHAR(50),
    IsActive BIT DEFAULT 1,
    CreatedOn DATETIME2 DEFAULT GETDATE(),
    ModifiedOn DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT CHK_Authorization_ValidPeriod CHECK (AuthorizationStart <= AuthorizationEnd)
);
```

#### 5. **Caregiver-Client Preferences**

**caregiver_client_preferences**
```sql
-- PostgreSQL → MS SQL Server
CREATE TABLE CaregiverClientPreferences (
    PreferenceId INT IDENTITY(1,1) PRIMARY KEY,
    CaregiverId INT NOT NULL FOREIGN KEY REFERENCES Caregiver(CaregiverId) ON DELETE CASCADE,
    ClientId INT NOT NULL FOREIGN KEY REFERENCES Client(ClientId) ON DELETE CASCADE,
    PreferenceType NVARCHAR(20) CHECK (PreferenceType IN ('PREFERRED', 'NOT_PREFERRED', 'NEUTRAL')),
    Reason NVARCHAR(MAX),
    CreatedOn DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT UQ_CaregiverClient UNIQUE(CaregiverId, ClientId)
);
```

#### 6. **Master Data Tables**

**m_caregiver_availability**
```sql
-- PostgreSQL → MS SQL Server
CREATE TABLE CaregiverAvailability (
    AvailabilityId INT IDENTITY(1,1) PRIMARY KEY,
    CaregiverId INT NOT NULL FOREIGN KEY REFERENCES Caregiver(CaregiverId) ON DELETE CASCADE,
    DayOfWeek INT CHECK (DayOfWeek >= 0 AND DayOfWeek <= 6),
    StartTime TIME NOT NULL,
    EndTime TIME NOT NULL,
    IsAvailable BIT DEFAULT 1,
    EffectiveDate DATE DEFAULT CAST(GETDATE() AS DATE),
    CreatedOn DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT CHK_Availability_ValidTime CHECK (StartTime < EndTime),
    CONSTRAINT UQ_CaregiverAvailability UNIQUE(CaregiverId, DayOfWeek, StartTime, EndTime)
);
```

**m_caregiver_compliance**
```sql
-- PostgreSQL → MS SQL Server
CREATE TABLE CaregiverCompliance (
    ComplianceId INT IDENTITY(1,1) PRIMARY KEY,
    CaregiverId INT NOT NULL FOREIGN KEY REFERENCES Caregiver(CaregiverId) ON DELETE CASCADE,
    ComplianceType NVARCHAR(50) NOT NULL,
    Status NVARCHAR(20) DEFAULT 'VALID' CHECK (Status IN ('VALID', 'EXPIRED', 'EXPIRING_SOON', 'PENDING')),
    IssueDate DATE,
    ExpiryDate DATE,
    DocumentNumber NVARCHAR(100),
    IssuingAuthority NVARCHAR(100),
    Notes NVARCHAR(MAX),
    IsActive BIT DEFAULT 1,
    CreatedOn DATETIME2 DEFAULT GETDATE(),
    ModifiedOn DATETIME2 DEFAULT GETDATE()
);
```

### Data Type Mapping

| PostgreSQL Type | MS SQL Server Type | Notes |
|-----------------|-------------------|-------|
| SERIAL | INT IDENTITY(1,1) | Auto-increment |
| VARCHAR(n) | NVARCHAR(n) | Unicode support |
| TEXT | NVARCHAR(MAX) | Large text |
| BOOLEAN | BIT | 0/1 values |
| TIMESTAMP | DATETIME2 | High precision |
| TIME | TIME | Same |
| DATE | DATE | Same |
| DECIMAL(p,s) | DECIMAL(p,s) | Same |
| NOW() | GETDATE() | Current timestamp |
| INTEGER | INT | Same |

### Indexes to Migrate

```sql
-- PostgreSQL → MS SQL Server syntax
CREATE INDEX IX_Schedule_Client ON Schedule(ClientId);
CREATE INDEX IX_Schedule_Dates ON Schedule(StartDate, EndDate);
CREATE INDEX IX_SchedulePattern_Schedule ON SchedulePattern(ScheduleId);
CREATE INDEX IX_SchedulePattern_Caregiver ON SchedulePattern(CaregiverId);
CREATE INDEX IX_SchedulePattern_Dates ON SchedulePattern(StartDate, EndDate);
CREATE INDEX IX_CaregiverUnavailability_Caregiver ON CaregiverUnavailability(CaregiverId);
CREATE INDEX IX_CaregiverUnavailability_Dates ON CaregiverUnavailability(StartDate, EndDate);
CREATE INDEX IX_CaregiverConstraints_Caregiver ON CaregiverConstraints(CaregiverId);
CREATE INDEX IX_ClientAuthorization_Client ON ClientAuthorization(ClientId);
CREATE INDEX IX_ClientAuthorization_Dates ON ClientAuthorization(AuthorizationStart, AuthorizationEnd);
CREATE INDEX IX_CaregiverAvailability_Caregiver ON CaregiverAvailability(CaregiverId);
CREATE INDEX IX_CaregiverCompliance_Caregiver ON CaregiverCompliance(CaregiverId);
```

---

## 📦 Entity Framework Core Models

### EF Core Entity Classes

```csharp
// Data/Entities/Client.cs
public class Client
{
    public int ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? ZipCode { get; set; }
    public string? EmergencyContact { get; set; }
    public string? EmergencyPhone { get; set; }
    public string? MedicalNotes { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedOn { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual ICollection<Schedule> Schedules { get; set; } = new List<Schedule>();
    public virtual ICollection<ClientAuthorization> Authorizations { get; set; } = new List<ClientAuthorization>();
    public virtual ICollection<CaregiverClientPreference> Preferences { get; set; } = new List<CaregiverClientPreference>();
}

// Data/Entities/Caregiver.cs
public class Caregiver
{
    public int CaregiverId { get; set; }
    public string CaregiverName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? ZipCode { get; set; }
    public string? SkillLevel { get; set; }
    public decimal? HourlyRate { get; set; }
    public DateTime? HireDate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedOn { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual ICollection<SchedulePattern> SchedulePatterns { get; set; } = new List<SchedulePattern>();
    public virtual ICollection<CaregiverConstraints> Constraints { get; set; } = new List<CaregiverConstraints>();
    public virtual ICollection<CaregiverUnavailability> Unavailabilities { get; set; } = new List<CaregiverUnavailability>();
    public virtual ICollection<CaregiverAvailability> Availabilities { get; set; } = new List<CaregiverAvailability>();
    public virtual ICollection<CaregiverCompliance> Compliances { get; set; } = new List<CaregiverCompliance>();
    public virtual ICollection<CaregiverClientPreference> Preferences { get; set; } = new List<CaregiverClientPreference>();
}

// Data/Entities/Schedule.cs
public class Schedule
{
    public int ScheduleId { get; set; }
    public int ClientId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string RecurrenceRule { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedOn { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual Client Client { get; set; } = null!;
    public virtual ICollection<SchedulePattern> Patterns { get; set; } = new List<SchedulePattern>();
}

// Data/Entities/SchedulePattern.cs
public class SchedulePattern
{
    public int PatternId { get; set; }
    public int ScheduleId { get; set; }
    public int CaregiverId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? ServiceType { get; set; }
    public string RecurrenceRule { get; set; } = string.Empty;
    public decimal? HourlyRate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedOn { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual Schedule Schedule { get; set; } = null!;
    public virtual Caregiver Caregiver { get; set; } = null!;
}

// Additional entities: CaregiverConstraints, CaregiverUnavailability, 
// ClientAuthorization, CaregiverClientPreference, CaregiverAvailability, CaregiverCompliance
// (Follow same pattern with proper navigation properties)
```

### DbContext Configuration

```csharp
// Data/ApplicationDbContext.cs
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
            entity.Property(e => e.ClientName).IsRequired().HasMaxLength(100);
            entity.HasIndex(e => e.ClientName).IsUnique();
            entity.Property(e => e.CreatedOn).HasDefaultValueSql("GETDATE()");
            entity.Property(e => e.ModifiedOn).HasDefaultValueSql("GETDATE()");
        });

        // Caregiver configuration
        modelBuilder.Entity<Caregiver>(entity =>
        {
            entity.HasKey(e => e.CaregiverId);
            entity.Property(e => e.CaregiverName).IsRequired().HasMaxLength(100);
            entity.HasIndex(e => e.CaregiverName).IsUnique();
            entity.Property(e => e.HourlyRate).HasColumnType("decimal(10,2)");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedOn).HasDefaultValueSql("GETDATE()");
            entity.Property(e => e.ModifiedOn).HasDefaultValueSql("GETDATE()");
        });

        // Schedule configuration
        modelBuilder.Entity<Schedule>(entity =>
        {
            entity.HasKey(e => e.ScheduleId);
            entity.HasOne(e => e.Client)
                  .WithMany(c => c.Schedules)
                  .HasForeignKey(e => e.ClientId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasCheckConstraint("CHK_Schedule_ValidPeriod", "[StartDate] <= [EndDate]");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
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
            entity.Property(e => e.HourlyRate).HasColumnType("decimal(10,2)");
            entity.HasCheckConstraint("CHK_SchedulePattern_ValidPeriod", "[StartDate] <= [EndDate]");
        });

        // CaregiverConstraints configuration
        modelBuilder.Entity<CaregiverConstraints>(entity =>
        {
            entity.HasKey(e => e.ConstraintId);
            entity.HasOne<Caregiver>()
                  .WithMany(c => c.Constraints)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.MaxDailyHours).HasDefaultValue(16);
            entity.Property(e => e.MaxWeeklyHours).HasDefaultValue(60);
        });

        // CaregiverUnavailability configuration
        modelBuilder.Entity<CaregiverUnavailability>(entity =>
        {
            entity.HasKey(e => e.UnavailabilityId);
            entity.HasOne<Caregiver>()
                  .WithMany(c => c.Unavailabilities)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasCheckConstraint("CHK_Unavailability_ValidDate", "[StartDate] <= [EndDate]");
        });

        // ClientAuthorization configuration
        modelBuilder.Entity<ClientAuthorization>(entity =>
        {
            entity.HasKey(e => e.AuthorizationId);
            entity.HasOne<Client>()
                  .WithMany(c => c.Authorizations)
                  .HasForeignKey(e => e.ClientId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasCheckConstraint("CHK_Authorization_ValidPeriod", "[AuthorizationStart] <= [AuthorizationEnd]");
        });

        // CaregiverClientPreference configuration
        modelBuilder.Entity<CaregiverClientPreference>(entity =>
        {
            entity.HasKey(e => e.PreferenceId);
            entity.HasOne<Caregiver>()
                  .WithMany(cg => cg.Preferences)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Client>()
                  .WithMany(c => c.Preferences)
                  .HasForeignKey(e => e.ClientId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.CaregiverId, e.ClientId }).IsUnique();
        });

        // CaregiverAvailability configuration
        modelBuilder.Entity<CaregiverAvailability>(entity =>
        {
            entity.HasKey(e => e.AvailabilityId);
            entity.HasOne<Caregiver>()
                  .WithMany(c => c.Availabilities)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.CaregiverId, e.DayOfWeek, e.StartTime, e.EndTime }).IsUnique();
        });

        // CaregiverCompliance configuration
        modelBuilder.Entity<CaregiverCompliance>(entity =>
        {
            entity.HasKey(e => e.ComplianceId);
            entity.HasOne<Caregiver>()
                  .WithMany(c => c.Compliances)
                  .HasForeignKey(e => e.CaregiverId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
```

---

## 🌐 Web API Structure

### Project Structure
```
HealthcareSchedulingAPI/
├── Controllers/
│   ├── ClientsController.cs
│   ├── CaregiversController.cs
│   ├── SchedulesController.cs
│   ├── SchedulePatternsController.cs
│   └── ConflictDetectionController.cs
├── Services/
│   ├── Interfaces/
│   │   ├── IClientService.cs
│   │   ├── ICaregiverService.cs
│   │   ├── IScheduleService.cs
│   │   └── IConflictDetectionService.cs
│   └── Implementations/
│       ├── ClientService.cs
│       ├── CaregiverService.cs
│       ├── ScheduleService.cs
│       └── ConflictDetectionService.cs
├── Data/
│   ├── ApplicationDbContext.cs
│   ├── Entities/
│   │   ├── Client.cs
│   │   ├── Caregiver.cs
│   │   ├── Schedule.cs
│   │   ├── SchedulePattern.cs
│   │   └── [other entities]
│   └── Migrations/
├── DTOs/
│   ├── Requests/
│   │   ├── CreateScheduleRequest.cs
│   │   ├── UpdateScheduleRequest.cs
│   │   └── ConflictCheckRequest.cs
│   └── Responses/
│       ├── ScheduleResponse.cs
│       ├── ConflictResultResponse.cs
│       └── MaterializedShiftResponse.cs
├── Utilities/
│   ├── RecurrenceMaterializer.cs
│   ├── TimeCalculations.cs
│   └── ConflictRules.cs
├── Middleware/
│   ├── ExceptionHandlingMiddleware.cs
│   └── LoggingMiddleware.cs
├── Program.cs
└── appsettings.json
```

### API Endpoints to Implement

#### **Clients API**
```
GET    /api/clients                    - Get all clients
GET    /api/clients/{id}               - Get client by ID
POST   /api/clients                    - Create new client
PUT    /api/clients/{id}               - Update client
DELETE /api/clients/{id}               - Delete client
GET    /api/clients/{id}/schedules     - Get client's schedules
```

#### **Caregivers API**
```
GET    /api/caregivers                 - Get all caregivers
GET    /api/caregivers/{id}            - Get caregiver by ID
POST   /api/caregivers                 - Create new caregiver
PUT    /api/caregivers/{id}            - Update caregiver
DELETE /api/caregivers/{id}            - Delete caregiver
GET    /api/caregivers/{id}/schedules  - Get caregiver's schedules
GET    /api/caregivers/{id}/unavailability - Get unavailability periods
POST   /api/caregivers/{id}/unavailability - Add unavailability
```

#### **Schedules API**
```
GET    /api/schedules                  - Get all schedules (with filters)
GET    /api/schedules/{id}             - Get schedule by ID
POST   /api/schedules                  - Create new schedule (with conflict check)
PUT    /api/schedules/{id}             - Update schedule
DELETE /api/schedules/{id}             - Delete schedule
GET    /api/schedules/{id}/patterns    - Get schedule patterns
GET    /api/schedules/{id}/materialize - Get materialized occurrences
```

#### **Schedule Patterns API**
```
GET    /api/schedules/{scheduleId}/patterns/{patternId}     - Get pattern
POST   /api/schedules/{scheduleId}/patterns                 - Create pattern
PUT    /api/schedules/{scheduleId}/patterns/{patternId}     - Update pattern
DELETE /api/schedules/{scheduleId}/patterns/{patternId}     - Delete pattern
PUT    /api/schedules/{scheduleId}/patterns/{patternId}/update-this-only       - Split pattern (update one occurrence)
PUT    /api/schedules/{scheduleId}/patterns/{patternId}/update-this-forward    - Split pattern (update from occurrence)
PUT    /api/schedules/{scheduleId}/patterns/{patternId}/update-all             - Update all occurrences
```

#### **Conflict Detection API**
```
POST   /api/conflicts/detect           - Detect conflicts for a schedule
POST   /api/conflicts/check-caregiver  - Check caregiver availability
GET    /api/conflicts/types            - Get all conflict types
```

### Sample DTOs

```csharp
// DTOs/Requests/CreateScheduleRequest.cs
public class CreateScheduleRequest
{
    public string ClientName { get; set; } = string.Empty;
    public string CaregiverName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string RecurrenceRule { get; set; } = string.Empty;
    public string? ServiceType { get; set; }
    public bool IgnoreConflicts { get; set; } = false;
}

// DTOs/Requests/UpdateSchedulePatternRequest.cs
public class UpdateSchedulePatternRequest
{
    public DateTime OccurrenceDate { get; set; }
    public UpdateScope Scope { get; set; } // ThisOnly, ThisAndForward, AllOccurrences
    public TimeSpan? NewStartTime { get; set; }
    public TimeSpan? NewEndTime { get; set; }
    public string? NewCaregiverName { get; set; }
    public string? NewServiceType { get; set; }
}

public enum UpdateScope
{
    ThisOnly,
    ThisAndForward,
    AllOccurrences
}

// DTOs/Responses/ScheduleResponse.cs
public class ScheduleResponse
{
    public int ScheduleId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string RecurrenceRule { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public List<SchedulePatternResponse> Patterns { get; set; } = new();
    public DateTime CreatedOn { get; set; }
    public DateTime ModifiedOn { get; set; }
}

public class SchedulePatternResponse
{
    public int PatternId { get; set; }
    public string CaregiverName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? ServiceType { get; set; }
    public string RecurrenceRule { get; set; } = string.Empty;
}

// DTOs/Responses/ConflictResultResponse.cs
public class ConflictResultResponse
{
    public bool HasConflicts { get; set; }
    public int ConflictCount { get; set; }
    public List<ConflictDetailResponse> Conflicts { get; set; } = new();
}

public class ConflictDetailResponse
{
    public string Type { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime? AffectedDate { get; set; }
    public string? CaregiverName { get; set; }
    public string? ClientName { get; set; }
    public string Severity { get; set; } = "Medium"; // Low, Medium, High, Critical
}

// DTOs/Responses/MaterializedShiftResponse.cs
public class MaterializedShiftResponse
{
    public int ScheduleId { get; set; }
    public int PatternId { get; set; }
    public DateTime Date { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string CaregiverName { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public double DurationHours { get; set; }
}
```

### Sample Controller

```csharp
// Controllers/SchedulesController.cs
[ApiController]
[Route("api/[controller]")]
public class SchedulesController : ControllerBase
{
    private readonly IScheduleService _scheduleService;
    private readonly IConflictDetectionService _conflictService;
    private readonly ILogger<SchedulesController> _logger;

    public SchedulesController(
        IScheduleService scheduleService,
        IConflictDetectionService conflictService,
        ILogger<SchedulesController> logger)
    {
        _scheduleService = scheduleService;
        _conflictService = conflictService;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<ScheduleResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ScheduleResponse>>> GetAllSchedules(
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] string? clientName = null,
        [FromQuery] string? caregiverName = null)
    {
        var schedules = await _scheduleService.GetSchedulesAsync(startDate, endDate, clientName, caregiverName);
        return Ok(schedules);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ScheduleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ScheduleResponse>> GetScheduleById(int id)
    {
        var schedule = await _scheduleService.GetScheduleByIdAsync(id);
        if (schedule == null)
            return NotFound($"Schedule with ID {id} not found");

        return Ok(schedule);
    }

    [HttpPost]
    [ProducesResponseType(typeof(ScheduleResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ConflictResultResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ScheduleResponse>> CreateSchedule([FromBody] CreateScheduleRequest request)
    {
        // Validate request
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        // Check for conflicts
        var conflicts = await _conflictService.DetectConflictsAsync(request);
        
        if (conflicts.HasConflicts && !request.IgnoreConflicts)
        {
            return Conflict(conflicts);
        }

        // Create schedule
        var schedule = await _scheduleService.CreateScheduleAsync(request);
        
        return CreatedAtAction(
            nameof(GetScheduleById),
            new { id = schedule.ScheduleId },
            schedule);
    }

    [HttpPut("{id}")]
    [ProducesResponseType(typeof(ScheduleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ScheduleResponse>> UpdateSchedule(
        int id,
        [FromBody] UpdateScheduleRequest request)
    {
        var schedule = await _scheduleService.UpdateScheduleAsync(id, request);
        if (schedule == null)
            return NotFound($"Schedule with ID {id} not found");

        return Ok(schedule);
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteSchedule(int id)
    {
        var deleted = await _scheduleService.DeleteScheduleAsync(id);
        if (!deleted)
            return NotFound($"Schedule with ID {id} not found");

        return NoContent();
    }

    [HttpGet("{id}/materialize")]
    [ProducesResponseType(typeof(List<MaterializedShiftResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<MaterializedShiftResponse>>> GetMaterializedShifts(
        int id,
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null)
    {
        var shifts = await _scheduleService.MaterializeScheduleAsync(id, startDate, endDate);
        if (shifts == null)
            return NotFound($"Schedule with ID {id} not found");

        return Ok(shifts);
    }

    [HttpPut("{scheduleId}/patterns/{patternId}/update-this-only")]
    [ProducesResponseType(typeof(ScheduleResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ScheduleResponse>> UpdateThisOnly(
        int scheduleId,
        int patternId,
        [FromBody] UpdateSchedulePatternRequest request)
    {
        request.Scope = UpdateScope.ThisOnly;
        var schedule = await _scheduleService.UpdatePatternAsync(scheduleId, patternId, request);
        return Ok(schedule);
    }

    [HttpPut("{scheduleId}/patterns/{patternId}/update-this-forward")]
    [ProducesResponseType(typeof(ScheduleResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ScheduleResponse>> UpdateThisAndForward(
        int scheduleId,
        int patternId,
        [FromBody] UpdateSchedulePatternRequest request)
    {
        request.Scope = UpdateScope.ThisAndForward;
        var schedule = await _scheduleService.UpdatePatternAsync(scheduleId, patternId, request);
        return Ok(schedule);
    }
}
```

---

## 🔧 Service Layer Migration

### Current Service Methods to Migrate

#### InsertService.cs → IScheduleService
```csharp
// Current (Console)
public static void InsertScheduleWithConflictDetection(NpgsqlConnection conn, ...)

// Target (Web API)
public interface IScheduleService
{
    Task<ScheduleResponse> CreateScheduleAsync(CreateScheduleRequest request);
    Task<ScheduleResponse?> GetScheduleByIdAsync(int id);
    Task<List<ScheduleResponse>> GetSchedulesAsync(DateTime? start, DateTime? end, string? client, string? caregiver);
    Task<ScheduleResponse?> UpdateScheduleAsync(int id, UpdateScheduleRequest request);
    Task<bool> DeleteScheduleAsync(int id);
    Task<List<MaterializedShiftResponse>> MaterializeScheduleAsync(int id, DateTime? start, DateTime? end);
    Task<ScheduleResponse> UpdatePatternAsync(int scheduleId, int patternId, UpdateSchedulePatternRequest request);
}
```

#### UpdateService.cs → IScheduleService (Pattern Updates)
```csharp
// Current methods:
// - UpdateScheduleDates
// - UpdateThisOnly
// - UpdateThisAndForward
// - UpdateAllOccurrences

// Consolidated into single interface method:
Task<ScheduleResponse> UpdatePatternAsync(int scheduleId, int patternId, UpdateSchedulePatternRequest request);
```

#### DeleteService.cs → IScheduleService
```csharp
// Current:
public static void DeleteSchedule(NpgsqlConnection conn, int scheduleId)

// Target:
Task<bool> DeleteScheduleAsync(int id);
Task<bool> SoftDeleteScheduleAsync(int id); // Mark inactive
```

#### ConflictDetectionService.cs → IConflictDetectionService
```csharp
// Current:
public static List<ConflictResult> MaterializeAndDetectConflicts(...)

// Target:
public interface IConflictDetectionService
{
    Task<ConflictResultResponse> DetectConflictsAsync(CreateScheduleRequest request);
    Task<ConflictResultResponse> DetectConflictsForUpdateAsync(UpdateSchedulePatternRequest request);
    Task<bool> HasCaregiverConflictAsync(string caregiverName, DateTime date, TimeSpan startTime, TimeSpan endTime);
    Task<List<ConflictDetailResponse>> GetConflictDetailsAsync(int scheduleId);
}
```

### Utility Classes (Direct Migration)

These can be migrated as-is:

1. **RecurrenceMaterializer.cs** - No changes needed
2. **TimeCalculations.cs** - No changes needed  
3. **ConflictRules.cs** - Minimal changes (use EF entities instead of raw data)

---

## 🔐 appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=HealthcareSchedulingDB;Trusted_Connection=true;MultipleActiveResultSets=true"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore": "Information"
    }
  },
  "AllowedHosts": "*",
  "ConflictDetection": {
    "EnableStrictChecks": true,
    "CacheDurationMinutes": 15,
    "MaxLookAheadDays": 180
  },
  "ScheduleSettings": {
    "MaxRecurrenceYears": 5,
    "DefaultDailyHourLimit": 16,
    "DefaultWeeklyHourLimit": 60
  }
}
```

---

## 📋 Program.cs Setup

```csharp
using Microsoft.EntityFrameworkCore;
using HealthcareSchedulingAPI.Data;
using HealthcareSchedulingAPI.Services.Interfaces;
using HealthcareSchedulingAPI.Services.Implementations;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { 
        Title = "Healthcare Scheduling API", 
        Version = "v1",
        Description = "RESTful API for healthcare caregiver scheduling with conflict detection"
    });
});

// Database context
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Register services
builder.Services.AddScoped<IClientService, ClientService>();
builder.Services.AddScoped<ICaregiverService, CaregiverService>();
builder.Services.AddScoped<IScheduleService, ScheduleService>();
builder.Services.AddScoped<IConflictDetectionService, ConflictDetectionService>();

// CORS policy
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", builder =>
    {
        builder.AllowAnyOrigin()
               .AllowAnyMethod()
               .AllowAnyHeader();
    });
});

// Logging
builder.Services.AddLogging(logging =>
{
    logging.AddConsole();
    logging.AddDebug();
});

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

// Auto-apply migrations (optional, for dev only)
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    context.Database.Migrate();
}

app.Run();
```

---

## 🧪 Testing Strategy

### Unit Tests
```csharp
// Test Service Layer with In-Memory Database
public class ScheduleServiceTests
{
    private ApplicationDbContext GetInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task CreateSchedule_ValidData_ReturnsSchedule()
    {
        // Arrange
        var context = GetInMemoryContext();
        var service = new ScheduleService(context);
        var request = new CreateScheduleRequest { /* ... */ };

        // Act
        var result = await service.CreateScheduleAsync(request);

        // Assert
        Assert.NotNull(result);
        Assert.True(result.ScheduleId > 0);
    }
}
```

### Integration Tests
```csharp
public class SchedulesControllerIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public SchedulesControllerIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetSchedules_ReturnsSuccessStatusCode()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/schedules");
        response.EnsureSuccessStatusCode();
    }
}
```

---

## 📦 NuGet Packages Required

```xml
<ItemGroup>
  <!-- EF Core -->
  <PackageReference Include="Microsoft.EntityFrameworkCore" Version="8.0.0" />
  <PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" Version="8.0.0" />
  <PackageReference Include="Microsoft.EntityFrameworkCore.Tools" Version="8.0.0" />
  <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="8.0.0" />
  
  <!-- ASP.NET Core -->
  <PackageReference Include="Microsoft.AspNetCore.OpenApi" Version="8.0.0" />
  <PackageReference Include="Swashbuckle.AspNetCore" Version="6.5.0" />
  
  <!-- Testing -->
  <PackageReference Include="xunit" Version="2.6.2" />
  <PackageReference Include="xunit.runner.visualstudio" Version="2.5.4" />
  <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" Version="8.0.0" />
  <PackageReference Include="Microsoft.EntityFrameworkCore.InMemory" Version="8.0.0" />
  <PackageReference Include="FluentAssertions" Version="6.12.0" />
</ItemGroup>
```

---

## 🚀 Migration Steps

### Step 1: Database Migration
1. Create MS SQL Server database
2. Run schema creation scripts (converted from PostgreSQL)
3. Verify indexes and constraints
4. (Optional) Migrate existing data from PostgreSQL

### Step 2: Create Web API Project
```bash
dotnet new webapi -n HealthcareSchedulingAPI
cd HealthcareSchedulingAPI
dotnet add package Microsoft.EntityFrameworkCore.SqlServer
dotnet add package Microsoft.EntityFrameworkCore.Tools
dotnet add package Swashbuckle.AspNetCore
```

### Step 3: Create EF Core Models
1. Create all entity classes in `Data/Entities/`
2. Create `ApplicationDbContext` with proper configurations
3. Generate initial migration:
```bash
dotnet ef migrations add InitialCreate
dotnet ef database update
```

### Step 4: Migrate Services
1. Port `RecurrenceMaterializer.cs` → `Utilities/RecurrenceMaterializer.cs`
2. Port `TimeCalculations.cs` → `Utilities/TimeCalculations.cs`
3. Create service interfaces in `Services/Interfaces/`
4. Implement services using EF Core in `Services/Implementations/`

### Step 5: Create Controllers
1. Implement `ClientsController`
2. Implement `CaregiversController`
3. Implement `SchedulesController` with all pattern update endpoints
4. Implement `ConflictDetectionController`

### Step 6: Create DTOs
1. Create request DTOs for all operations
2. Create response DTOs matching entity structures
3. Add validation attributes

### Step 7: Testing
1. Create unit tests for services
2. Create integration tests for controllers
3. Test all conflict detection scenarios
4. Test pattern splitting algorithms

### Step 8: Documentation
1. Configure Swagger with detailed descriptions
2. Add XML comments to controllers
3. Create API usage examples
4. Update README with API endpoints

---

## 🔄 Key Behavioral Changes

### Transaction Management
**Before (Console):**
```csharp
using var tran = conn.BeginTransaction();
try {
    // operations
    tran.Commit();
} catch {
    tran.Rollback();
}
```

**After (Web API with EF Core):**
```csharp
using var transaction = await _context.Database.BeginTransactionAsync();
try {
    // operations
    await _context.SaveChangesAsync();
    await transaction.CommitAsync();
} catch {
    await transaction.RollbackAsync();
}
```

### Conflict Detection Flow
**Before:** Console prompts user to proceed/cancel  
**After:** API returns 409 Conflict with details, client decides

### Pattern Updates
**Before:** Interactive menu selection  
**After:** RESTful endpoints with explicit scope parameter

---

## ⚠️ Critical Considerations

1. **Async/Await Pattern:** All database operations must be asynchronous
2. **Error Handling:** Use try-catch with proper HTTP status codes
3. **Validation:** Use Data Annotations and FluentValidation
4. **Logging:** Implement structured logging with ILogger
5. **Performance:** Use EF Core query optimization (Include, AsNoTracking)
6. **Security:** Add authentication/authorization if needed
7. **API Versioning:** Consider versioning strategy for future updates
8. **Rate Limiting:** Implement for production use
9. **Caching:** Use IMemoryCache for conflict detection results
10. **CORS:** Configure appropriate CORS policy

---

## 📊 Expected Performance Metrics

| Operation | Current (Console) | Target (Web API) | Notes |
|-----------|------------------|------------------|-------|
| Insert Schedule | ~200ms | ~150ms | EF change tracking overhead |
| Conflict Detection | ~500ms | ~400ms | Cached lookups |
| Pattern Split (This Only) | ~300ms | ~250ms | Transaction optimization |
| Materialize 6 months | ~800ms | ~600ms | Async processing |
| Get Schedule List | ~100ms | ~80ms | AsNoTracking queries |

---

## 🎯 Success Criteria

✅ All 14 database tables migrated with proper relationships  
✅ All CRUD operations implemented as RESTful endpoints  
✅ Conflict detection pipeline fully functional  
✅ Pattern splitting algorithms (3 modes) working correctly  
✅ Recurrence materialization producing identical results  
✅ API documented with Swagger/OpenAPI  
✅ Unit test coverage >70%  
✅ Integration tests for critical flows  
✅ Performance within expected ranges  
✅ Proper error handling and logging  

---

## 📞 Contact & Support

For questions during migration, refer to:
- Original README.md for business logic details
- TEST_CASES.md for expected behaviors
- Database schema comments for field meanings
- ConflictDetectionService.cs for conflict rules

---

**Document Version:** 1.0  
**Created:** November 7, 2025  
**Purpose:** Complete specification for migrating Healthcare Scheduling System from PostgreSQL Console App to ASP.NET Core Web API with EF Core and MS SQL Server
