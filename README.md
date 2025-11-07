# 🏥 Caregiver Schedule Management System

A comprehensive scheduling system for managing caregiver-client relationships with advanced recurrence patterns, conflict detection, and pattern-based updates.

## 🎯 Project Overview

This system enables healthcare organizations to:
- **Schedule caregivers** with complex recurring patterns
- **Detect conflicts** across 6 different types (compliance, preferences, availability, time overlaps, hour limits)
- **Update schedules** with 3 flexible modes (This Only, This And Forward, Update All)
- **Manage patterns** at scale with optimized materialization algorithms
- **Track compliance** with licensing, client preferences, and working hour regulations

### Key Features
✅ Pattern-based schedule management (not just schedule-based)  
✅ Schedule-wide forward updates with automatic pattern consolidation  
✅ Comprehensive conflict detection with 6 validation types  
✅ Optimized materialize-sort-detect algorithm for performance  
✅ Transaction-safe operations with rollback capability  
✅ Support for daily, weekly, and bi-weekly recurrence patterns  
✅ Overnight shift handling with configurable counting rules  

---

## 📂 Project Structure

```
RecurrenceProblem/
├── 📄 RecurrenceProblemSolution.sln        # Visual Studio solution
│
├── 📁 RecurrenceProblemSolution/           # Main C# application
│   ├── Program.cs                          # Entry point with menu system
│   ├── Models/
│   │   └── ScheduleModels.cs              # Data models (PatternInfo, etc.)
│   ├── Services/
│   │   ├── UpdateService.cs               # Pattern-based update operations
│   │   ├── ConflictDetectionService.cs    # Conflict detection engine
│   │   └── ScheduleRepository.cs          # Database operations
│   └── README.md                           # Technical implementation guide
│
├── 📁 docs/                                # Complete documentation
│   ├── README.md                           # Documentation index
│   ├── ARCHITECTURE.md                     # System design & patterns
│   ├── database.md                         # Database schema reference
│   ├── DEBUG_GUIDE.md                      # Troubleshooting guide
│   ├── SIMPLIFIED_CONFLICT_DETECTION.md    # Conflict algorithm details
│   ├── RECURRENCE_RULE_UPDATES.md          # Recurrence rule documentation
│   └── [other .md files]                   # Additional documentation
│
├── 📁 sql/                                 # Database scripts
│   ├── README.md                           # SQL documentation index
│   ├── database_schema.sql                 # Complete schema definition
│   ├── create_database.sql                 # Database creation script
│   ├── sample_data_inserts.sql             # Test data
│   └── [migration scripts]                 # Schema migrations
│
└── 📁 tests/                               # Test documentation
    ├── README.md                           # Test documentation index
    ├── TEST_CASES.md                       # 33 comprehensive tests
    └── USE_CASES.md                        # 22 functional use cases
```

---

## 🚀 Quick Start

### Prerequisites
- PostgreSQL 15+ installed
- .NET 8.0 SDK installed
- Connection string configured in code

### Setup Steps

1. **Clone Repository**
   ```bash
   git clone <repository-url>
   cd RecurrenceProblem
   ```

2. **Create Database**
   ```bash
   psql -U postgres -f sql/create_database.sql
   ```

3. **Apply Schema**
   ```bash
   psql -U postgres -d caregiver_schedule_db -f sql/database_schema.sql
   ```

4. **Load Test Data** (Optional)
   ```bash
   psql -U postgres -d caregiver_schedule_db -f sql/sample_data_inserts.sql
   ```

5. **Build Application**
   ```bash
   cd RecurrenceProblemSolution
   dotnet build
   ```

6. **Run Application**
   ```bash
   dotnet run
   ```

---

## 💡 Usage Examples

### Inserting a Schedule
```
Menu: Insert Schedule
1. Enter client name: "John Doe"
2. Enter caregiver name: "Alice Smith"
3. Enter dates: 2025-11-01 to 2025-11-30
4. Enter times: 09:00 to 17:00
5. Enter recurrence: "3 1 135" (Mon/Wed/Fri)
6. System checks conflicts → Proceed or cancel
7. Schedule inserted with auto-generated pattern_id
```

### Updating a Pattern - "This Only"
```
Menu: Update Schedule
1. System shows all patterns with pattern_id
2. Select pattern_id: 5
3. Enter occurrence date: 2025-11-15
4. Choose update type: 1 (This Only)
5. Modify time: 10:00 to 18:00
6. System splits into 3 patterns:
   - Pattern A: Nov 1-14 (OLD settings)
   - Pattern B: Nov 15 (NEW settings)
   - Pattern C: Nov 16-30 (OLD settings)
```

### Updating a Pattern - "This And Forward"
```
Menu: Update Schedule
1. Select pattern_id: 5 (part of schedule with 3 patterns)
2. Enter occurrence date: 2025-11-15
3. Choose update type: 2 (This And Forward)
4. System affects ALL patterns in schedule:
   - Patterns before Nov 15: Keep OLD settings
   - Patterns from Nov 15 forward: Apply NEW settings
   - Forward patterns CONSOLIDATED into ONE pattern
```

---

## 📊 System Architecture

### Core Components

#### 1. UpdateService (Pattern-Based Operations)
- **Purpose**: Manage schedule patterns with pattern_id as primary key
- **Key Methods**:
  - `ShowAvailablePatterns()` - Display all patterns
  - `GetPatternInfo(patternId)` - Retrieve pattern details
  - `UpdatePatternThisOnly()` - Split into 3 patterns
  - `UpdatePatternThisAndForward()` - Schedule-wide forward update
  - `UpdatePatternAll()` - In-place update
  - `SplitPatternBeforeConflictDetection()` - Exclude updated parts

#### 2. ConflictDetectionService (Optimization Engine)
- **Algorithm**: Materialize → Sort → Detect (6-step pipeline)
- **Conflict Types**:
  1. **COMPLIANCE_LICENSE** - Expired caregiver license
  2. **CLIENT_PREFERENCE** - Not-preferred client assignment
  3. **UNAVAILABILITY** - Caregiver time-off conflicts
  4. **TIME_OVERLAP** - Double-booking detection
  5. **DAILY_HOUR_LIMIT** - Exceeds daily hour cap
  6. **WEEKLY_HOUR_LIMIT** - Exceeds weekly hour cap

#### 3. ScheduleModels (Data Structures)
- **PatternInfo**: Pattern details with recurrence rules
- **MaterializedShift**: Individual occurrence representation
- **ConflictInfo**: Conflict details with severity levels

### Database Design

**Core Tables**:
- `client` - Client information and location
- `caregiver` - Caregiver profiles with compliance data
- `schedule` - Master schedule records
- `schedule_pattern` - Recurrence pattern definitions
- `caregiver_unavailability` - Time-off periods

**Key Relationships**:
```
schedule (1) ──< (N) schedule_pattern
client (1) ──< (N) schedule
caregiver (1) ──< (N) schedule
```

---

## 🧪 Testing

### Test Coverage
- **33 Test Cases** covering all major features
- **22 Use Cases** with detailed scenarios
- **100% Coverage** for CRUD operations, updates, and conflict detection

### Running Tests
See [tests/README.md](tests/README.md) for complete test execution guide.

**Critical Tests**:
- TEST-009: Multi-pattern schedule-wide forward updates
- TEST-005: 3-way pattern splitting
- TEST-013 to TEST-019: All conflict types

### Test Data
Sample data available in `sql/sample_data_inserts.sql`:
- 5 clients with varied locations
- 5 caregivers with different compliance profiles
- Multiple schedule patterns for conflict scenarios

---

## 📚 Documentation

### For Developers
- **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)** - System design and patterns
- **[RecurrenceProblemSolution/README.md](RecurrenceProblemSolution/README.md)** - Implementation details
- **[docs/DEBUG_GUIDE.md](docs/DEBUG_GUIDE.md)** - Troubleshooting guide

### For Testers
- **[tests/TEST_CASES.md](tests/TEST_CASES.md)** - 33 comprehensive test scenarios
- **[tests/USE_CASES.md](tests/USE_CASES.md)** - 22 functional use cases

### For Database Administrators
- **[sql/README.md](sql/README.md)** - SQL scripts and setup guide
- **[docs/database.md](docs/database.md)** - Schema documentation

---

## ⚙️ Configuration

### Application Settings
```csharp
// In AppSettings.cs (or configuration)
COUNT_OVERNIGHT_ON_CURRENT_DAY = true;     // Count overnight shifts on start date
WEEK_START_DAY = "Wednesday";              // Week starts on Wednesday
WEEKLY_THRESHOLD_DAYS = 7;                 // 7-day rolling window
```

### Database Connection
```csharp
// Update connection string in Program.cs
var connString = "Host=localhost;Username=postgres;Password=yourpassword;Database=caregiver_schedule_db";
```

---

## 🔄 Update Modes Explained

### Mode 1: Update This Only
**Use Case**: Single exception to recurring pattern  
**Result**: Creates 3 patterns (before, single, after)  
**Example**: Change Nov 15 shift from 9-17 to 10-18

### Mode 2: Update This And Forward ⭐ **CRITICAL**
**Use Case**: Policy change affecting future schedules  
**Result**: 
- Fetches ALL patterns in schedule
- Splits patterns at occurrence date
- **Consolidates forward patterns into ONE**
- Schedule-wide forward consistency

**Example**: Change all shifts from Nov 15 onwards to new caregiver

### Mode 3: Update All Occurrences
**Use Case**: Global pattern modification  
**Result**: Updates pattern in-place without splitting  
**Example**: Change entire Nov schedule's service type

---

## 🛠️ Technical Stack

- **Language**: C# 10 / .NET 8.0
- **Database**: PostgreSQL 15+
- **ORM**: Npgsql (raw SQL with transactions)
- **Architecture**: Layered (Services → Repository → Database)
- **Patterns**: Repository, Service Layer, Transaction Management

---

## 🐛 Known Issues

### Build Warnings
- **File Locking**: Close application before building
- **Unreachable Code**: ConflictDetectionService has non-critical warnings

### Performance Notes
- Large patterns (1000+ occurrences) may take 1-2 seconds to materialize
- System shows warning if pattern exceeds 1000 dates

---

## 📈 Roadmap

### Completed ✅
- Pattern-based updates (changed from schedule-based)
- Schedule-wide forward updates with consolidation
- 6-type conflict detection engine
- Hard DELETE implementation
- Comprehensive test documentation

### Planned 🔮
- [ ] Add `schedule_exclusion` table for date exclusions
- [ ] Add `schedule_completion` table for tracking finished shifts
- [ ] Pattern merge functionality for adjacent patterns
- [ ] Bulk pattern operations API
- [ ] Web interface (REST API + frontend)
- [ ] Reporting and analytics dashboard

---

## 🤝 Contributing

### Code Style
- Follow C# naming conventions
- Add XML comments for public methods
- Write tests for new features
- Update documentation

### Pull Request Process
1. Create feature branch from `main`
2. Implement changes with tests
3. Update relevant documentation
4. Submit PR with description

---

## 📞 Support

### Troubleshooting
1. Check **[docs/DEBUG_GUIDE.md](docs/DEBUG_GUIDE.md)**
2. Review error messages in console
3. Verify database connection
4. Check test cases for examples

### Common Issues
- **Connection failed**: Verify PostgreSQL is running and connection string is correct
- **Conflicts detected**: Review conflict messages and adjust schedule
- **Build errors**: Ensure .NET 8.0 SDK is installed

---

## 📄 License

[Add your license information here]

---

## 🏆 Credits

**Development Team**: [Add team information]  
**Project Start**: November 2024  
**Current Version**: 2.0 (Pattern-Based Architecture)  
**Last Updated**: January 2025

---

## 📖 Quick Reference

### Recurrence Rule Format
```
"2 1 0"      → Daily, every day
"3 1 135"    → Weekly, Mon/Wed/Fri (1=Mon, 3=Wed, 5=Fri)
"3 2 246"    → Bi-weekly, Tue/Thu/Sat
```

### Conflict Severity
- 🔴 **CRITICAL**: Compliance violations (must fix)
- 🟠 **WARNING**: Overlaps, preferences (can ignore)
- 🟡 **INFO**: Advisory messages

### Database Operations
```sql
-- View all patterns
SELECT * FROM schedule_pattern ORDER BY start_date;

-- Check for overlaps
SELECT * FROM schedule_pattern 
WHERE caregiver_id = 1 
AND start_date <= '2025-11-30' 
AND end_date >= '2025-11-01';
```

---

**Ready to schedule caregivers efficiently? Start with the [Quick Start](#-quick-start) guide!** 🚀
