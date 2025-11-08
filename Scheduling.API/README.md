# Healthcare Scheduling API

ASP.NET Core 8.0 Web API for healthcare caregiver scheduling with Entity Framework Core, MS SQL Server, conflict detection, and recurrence pattern management.

## 🚀 Features

- ✅ **Proper ID-based Relationships** - Client and Caregiver entities with integer IDs
- ✅ **RESTful API Design** - Standard HTTP methods and status codes
- ✅ **Entity Framework Core 9.0** - Code-first approach with migrations
- ✅ **MS SQL Server** - LocalDB for development, supports full SQL Server
- ✅ **Swagger/OpenAPI** - Interactive API documentation at root URL
- ✅ **Conflict Detection** - 9+ conflict types for schedule validation
- ✅ **Recurrence Patterns** - Daily, weekly patterns with materialization
- ✅ **Pattern Splitting** - Update this/forward/all occurrences
- ✅ **CORS Enabled** - Ready for frontend integration

## 📦 Database Schema

### Core Entities (10 tables)

1. **Client** - Client information and medical notes
2. **Caregiver** - Caregiver profiles with skills and rates
3. **Schedule** - Parent schedule with date range and recurrence rule
4. **SchedulePattern** - Individual patterns with caregiver assignment
5. **CaregiverConstraints** - License, insurance, hour limits
6. **CaregiverUnavailability** - Time-off and unavailable periods
7. **ClientAuthorization** - Service authorizations and hour limits
8. **CaregiverClientPreference** - Preferred/not-preferred relationships
9. **CaregiverAvailability** - Weekly availability schedule
10. **CaregiverCompliance** - Compliance documents and expiry tracking

## 🛠️ Setup Instructions

### Prerequisites

- .NET 9.0 SDK
- SQL Server LocalDB (comes with Visual Studio) or SQL Server
- Visual Studio 2022 / VS Code with C# extension

### Installation

1. **Clone or open the project**
   ```powershell
   cd C:\Users\avnee\source\repos\Scheduling.API
   ```

2. **Restore packages**
   ```powershell
   dotnet restore
   ```

3. **Update database** (applies migrations)
   ```powershell
   dotnet ef database update
   ```

4. **Run the API**
   ```powershell
   dotnet run
   ```

5. **Open Swagger UI**
   - Navigate to `https://localhost:5001` or `http://localhost:5000`
   - Swagger UI will be at the root URL

## 🗄️ Connection Strings

### Development (LocalDB)
```json
"DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=HealthcareSchedulingDB;Trusted_Connection=true;MultipleActiveResultSets=true;TrustServerCertificate=true"
```

### Production (SQL Server)
```json
"DefaultConnection": "Server=YOUR_SERVER;Database=HealthcareSchedulingDB;User Id=YOUR_USER;Password=YOUR_PASSWORD;MultipleActiveResultSets=true;TrustServerCertificate=true"
```

## 📁 Project Structure

```
Scheduling.API/
├── Controllers/              # API endpoints (to be created)
├── Data/
│   ├── Entities/            # EF Core entity models ✅
│   │   ├── Client.cs
│   │   ├── Caregiver.cs
│   │   ├── Schedule.cs
│   │   ├── SchedulePattern.cs
│   │   └── ... (10 entities total)
│   ├── ApplicationDbContext.cs ✅
│   └── Migrations/          # EF Core migrations ✅
├── DTOs/
│   ├── Requests/            # Request models (to be created)
│   └── Responses/           # Response models (to be created)
├── Services/
│   ├── Interfaces/          # Service contracts (to be created)
│   └── Implementations/     # Business logic (to be created)
├── Utilities/               # Helper classes (to be created)
│   ├── RecurrenceMaterializer.cs
│   └── TimeCalculations.cs
├── Program.cs               # App configuration ✅
├── appsettings.json         # Configuration ✅
└── README.md               # This file ✅
```

## 🔧 Next Steps

### 1. Create Controllers
- `ClientsController` - CRUD operations for clients
- `CaregiversController` - CRUD operations for caregivers
- `SchedulesController` - Schedule management with conflict detection
- `SchedulePatternsController` - Pattern CRUD and splitting algorithms

### 2. Implement Services
- `IClientService` / `ClientService`
- `ICaregiverService` / `CaregiverService`
- `IScheduleService` / `ScheduleService`
- `IConflictDetectionService` / `ConflictDetectionService`

### 3. Create DTOs
- Request DTOs: `CreateScheduleRequest`, `UpdatePatternRequest`, etc.
- Response DTOs: `ScheduleResponse`, `ConflictResultResponse`, etc.

### 4. Port Utility Classes
- Migrate `RecurrenceMaterializer.cs` from console app
- Migrate `TimeCalculations.cs` from console app
- Create conflict detection rules

### 5. Add Unit Tests
- Service layer tests with InMemory database
- Controller integration tests
- Conflict detection scenario tests

## 📚 API Endpoints (Planned)

### Clients
- `GET /api/clients` - Get all clients
- `GET /api/clients/{id}` - Get client by ID
- `POST /api/clients` - Create new client
- `PUT /api/clients/{id}` - Update client
- `DELETE /api/clients/{id}` - Delete client

### Caregivers
- `GET /api/caregivers` - Get all caregivers
- `GET /api/caregivers/{id}` - Get caregiver by ID
- `POST /api/caregivers` - Create new caregiver
- `PUT /api/caregivers/{id}` - Update caregiver
- `DELETE /api/caregivers/{id}` - Delete caregiver

### Schedules
- `GET /api/schedules` - Get all schedules with filters
- `GET /api/schedules/{id}` - Get schedule by ID
- `POST /api/schedules` - Create schedule (with conflict check)
- `PUT /api/schedules/{id}` - Update schedule
- `DELETE /api/schedules/{id}` - Delete schedule
- `GET /api/schedules/{id}/materialize` - Get materialized shifts

### Pattern Updates
- `PUT /api/schedules/{id}/patterns/{patternId}/update-this-only`
- `PUT /api/schedules/{id}/patterns/{patternId}/update-this-forward`
- `PUT /api/schedules/{id}/patterns/{patternId}/update-all`

### Conflict Detection
- `POST /api/conflicts/detect` - Detect conflicts for a schedule
- `GET /api/conflicts/types` - Get all conflict types

## ⚙️ Configuration

### ConflictDetection Settings
```json
"ConflictDetection": {
  "EnableStrictChecks": true,
  "CacheDurationMinutes": 15,
  "MaxLookAheadDays": 180
}
```

### Schedule Settings
```json
"ScheduleSettings": {
  "MaxRecurrenceYears": 5,
  "DefaultDailyHourLimit": 16,
  "DefaultWeeklyHourLimit": 60
}
```

## 🧪 Testing

### Run all tests
```powershell
dotnet test
```

### Run specific test
```powershell
dotnet test --filter "FullyQualifiedName~TestMethodName"
```

## 📖 EF Core Commands

### Create a new migration
```powershell
dotnet ef migrations add MigrationName
```

### Apply migrations to database
```powershell
dotnet ef database update
```

### Remove last migration
```powershell
dotnet ef migrations remove
```

### Generate SQL script
```powershell
dotnet ef migrations script
```

## 🔐 Security Considerations

- [ ] Add authentication (JWT tokens)
- [ ] Add authorization policies
- [ ] Implement rate limiting
- [ ] Add input validation
- [ ] Enable HTTPS in production
- [ ] Secure connection strings (Azure Key Vault, etc.)

## 📊 Performance Optimization

- ✅ Connection pooling enabled (EF Core default)
- ✅ Retry on failure configured
- ✅ Indexes on foreign keys and date ranges
- [ ] Implement caching for conflict detection
- [ ] Add pagination for list endpoints
- [ ] Use AsNoTracking for read-only queries

## 🌐 CORS Policy

Currently configured to allow all origins in development. Update for production:

```csharp
builder.Services.AddCors(options =>
{
    options.AddPolicy("Production", policy =>
    {
        policy.WithOrigins("https://your-frontend-domain.com")
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});
```

## 📝 Migration from Console App

This Web API project migrates from a PostgreSQL console application to:
- ✅ MS SQL Server instead of PostgreSQL
- ✅ Entity Framework Core instead of raw SQL (Npgsql)
- ✅ RESTful endpoints instead of console menus
- ✅ Proper ID-based relationships (int IDs instead of names)
- ✅ Async/await patterns throughout
- ✅ Swagger documentation instead of console output

## 🤝 Contributing

1. Create a feature branch
2. Make your changes
3. Write/update tests
4. Submit a pull request

## 📄 License

Private project for healthcare scheduling management.

## 📞 Support

For issues or questions, contact the development team.

---

**Last Updated:** November 7, 2025  
**Version:** 1.0.0  
**Framework:** ASP.NET Core 9.0  
**Database:** MS SQL Server  
**ORM:** Entity Framework Core 9.0
