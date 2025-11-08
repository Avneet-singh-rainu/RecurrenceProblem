# Healthcare Scheduling API - Project Instructions

This is an ASP.NET Core 8.0 Web API project for healthcare caregiver scheduling with:
- Entity Framework Core for data access
- MS SQL Server database
- Proper ID-based relationships (Client, Caregiver entities)
- RESTful API endpoints for CRUD operations
- Conflict detection for schedule overlaps
- Swagger/OpenAPI documentation

## Project Structure
- **Data/Entities/** - EF Core entity models
- **Data/** - ApplicationDbContext and migrations
- **Services/** - Business logic layer
- **Controllers/** - API endpoints
- **DTOs/** - Request/Response models
- **Utilities/** - Helper classes (RecurrenceMaterializer, TimeCalculations)

## Key Features
1. Schedule management with recurrence patterns
2. Pattern splitting algorithms (update this/forward/all)
3. Comprehensive conflict detection (9+ conflict types)
4. Caregiver availability and compliance tracking
5. Client authorization management
