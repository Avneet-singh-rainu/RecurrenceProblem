# Database Setup and Application Guide

## Quick Setup (Windows)
Run the automated setup script:
```powershell
.\setup.ps1
```

## Manual Setup

## Prerequisites
- PostgreSQL installed and running
- .NET 8.0 SDK
- Database named "SimAvn" created

## Step 1: Create Database

```bash
createdb -U postgres SimAvn
```

## Step 2: Create Database Schema

Run the following SQL scripts in order:

```sql
-- 1. Create the database schema
\i database_schema.sql

-- 2. Insert sample data
\i sample_data_inserts.sql
```

Or using psql command line:
```bash
psql -h localhost -U postgres -d SimAvn -f database_schema.sql
psql -h localhost -U postgres -d SimAvn -f sample_data_inserts.sql
```

## Step 3: Update Connection String

In `Program.cs`, update the connection string on line ~117:
```csharp
var connString = "Host=localhost;Username=postgres;Password=YOUR_PASSWORD;Database=SimAvn";
```

## Step 4: Build and Run

```bash
dotnet build
dotnet run
```

## Key Changes Made

### 1. Database Schema Changes
- **ID-based relationships**: All tables now use proper foreign key relationships with IDs
- **client_id** instead of client_name in schedule table
- **caregiver_id** instead of caregiver_name in schedule_pattern table
- **Proper constraints** and indexes for performance

### 2. Removed Demo Data
- `GetCaregiverProfile()` now queries database instead of hard-coded switch statements
- `CheckCaregiverAvailability()` uses `caregiver_unavailability` table
- `CheckCaregiverCompliance()` uses `m_caregiver_compliance` table
- All conflict detection methods use real database queries

### 3. New Database Tables
- **caregiver_constraints**: Max daily/weekly hours, license/insurance expiry
- **caregiver_unavailability**: Time-off periods with approval status
- **client_authorization**: Authorization periods and hour limits
- **caregiver_client_preferences**: Which caregivers prefer/avoid which clients
- **m_caregiver_availability**: Available days and time ranges
- **m_caregiver_compliance**: License, insurance, certification tracking

### 4. Sample Data Includes
- **4 clients**: John Smith, Mary Johnson, Test Client, difficult_client
- **4 caregivers**: ravi, alice (expired license), michael, sarah
- **Realistic constraints**: Different hour limits, expiry dates, unavailability periods
- **Preference data**: ravi doesn't prefer difficult_client
- **Compliance issues**: alice has expired license and certification

## Test Scenarios

### Test Conflict Detection
1. Try scheduling alice (expired license) → Should show compliance conflicts
2. Try scheduling ravi on 2025-11-15 → Should show unavailability conflict
3. Try scheduling 12+ hour shifts → Should show hour limit conflicts
4. Try scheduling ravi for difficult_client → Should show preference conflict

### Test Database Integration
- Insert new schedules with real client/caregiver names
- View schedules by caregiver name
- Update existing schedules with conflict detection

## Debugging
- Use VS Code debugger (F5) to step through conflict detection
- Set breakpoints in `GetCaregiverProfile()` to see database queries
- Check `DebugTestMethod()` for offline testing without database

## Database Views Available
- **v_active_schedules**: Shows all active schedules with names
- **v_caregiver_profile**: Complete caregiver profile with constraints

## ✨ New Features
- **Recurrence Rule Updates**: Change schedule patterns during updates
  - Update This Only: Single occurrence (ignores rule changes)
  - Update This and Forward: Apply new pattern from date forward  
  - Update All Occurrences: Change entire schedule pattern
- **Interactive Format Help**: Built-in guidance for recurrence rule syntax
- **Pattern Validation**: Ensures new patterns are valid before applying

## Connection Fallback
If database connection fails, the application continues in demo mode for testing conflict detection logic without requiring database setup.

---

**Database Name: SimAvn**  
**Connection**: localhost PostgreSQL with proper ID-based relationships  
**Setup**: Use `.\setup.ps1` for automated setup or follow manual steps above