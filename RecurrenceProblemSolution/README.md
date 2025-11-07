# 🧩 Recurrence Pattern Management System (PostgreSQL + C#)

This file outlines the comprehensive approach for building the scheduling and recurrence pattern management system — from basic CRUD operations to advanced pattern splitting algorithms.

## 📚 **Documentation Navigation**

| Directory | Purpose | Key Files |
|-----------|---------|-----------|
| **[../docs/](../docs/)** | Complete system documentation | ARCHITECTURE.md, DEBUG_GUIDE.md, database.md |
| **[../sql/](../sql/)** | Database scripts & migrations | database_schema.sql, sample_data_inserts.sql |
| **[../tests/](../tests/)** | Test cases & use cases | TEST_CASES.md (33 tests), USE_CASES.md (22 use cases) |

**Quick Links:**
- 🏗️ [System Architecture](../docs/ARCHITECTURE.md) - Design patterns and structure
- 🧪 [Test Cases](../tests/TEST_CASES.md) - 33 comprehensive tests
- 📋 [Use Cases](../tests/USE_CASES.md) - 22 functional scenarios
- 🗄️ [Database Schema](../sql/README.md) - SQL scripts and setup
- 🐛 [Debugging Guide](../docs/DEBUG_GUIDE.md) - Troubleshooting tips

---

## ⚙️ 1️⃣ Setup

### ✅ Database Connection
Use Npgsql for PostgreSQL connectivity:
```csharp
var connString = "Host=localhost;Username=postgres;Password=Ninjah2r@123;Database=Test";
using var conn = new NpgsqlConnection(connString);
conn.Open();
```

---

## 🔄 2️⃣ **NEW: Advanced Recurrence Update Algorithm**

### 🎯 **Core Concept**
When updating a recurring schedule, users have three options that determine how the pattern is modified:

1. **Update This Only** - Splits pattern into 3 segments
2. **Update This and Forward** - Splits pattern into 2 segments  
3. **Update All Occurrences** - Updates entire pattern

### 🏗️ **Algorithm Architecture**

#### **Key Principle: Same Schedule ID**
- All resulting patterns maintain the **same `schedule_id`**
- Only `schedule_pattern` records are split/created
- Parent `schedule` record spans the entire date range

### 📊 **Pattern Splitting Logic**

#### **Option 1: Update This Only** 
```
Original:  [────────────────────────────────]
          Nov 1                        Nov 30

After:    [──────────][●][──────────────]
         Nov 1    Nov 14|Nov 15|Nov 16    Nov 30
                      Pattern Split Points
```

**Algorithm Steps:**
1. **Validate Input**: Check occurrence date exists in materialized pattern
2. **Extract Current Pattern**: Get existing schedule pattern details
3. **Calculate Split Points**: 
   - `dayBefore = occurrenceDate.AddDays(-1)`
   - `dayAfter = occurrenceDate.AddDays(1)`
4. **Delete Original Pattern**: Remove existing `schedule_pattern` record
5. **Create 3 New Patterns** (same `schedule_id`):
   - **Pattern 1**: `[start_date to dayBefore]` with original settings
   - **Pattern 2**: `[occurrenceDate to occurrenceDate]` with new settings + rule `"1 1"`
   - **Pattern 3**: `[dayAfter to end_date]` with original settings
6. **Update Schedule Table**: Ensure date range spans all patterns

#### **Option 2: Update This and Forward**
```
Original:  [────────────────────────────────]
          Nov 1                        Nov 30

After:    [──────────][████████████████]
         Nov 1    Nov 14|Nov 15      Nov 30
                      Split Point
```

**Algorithm Steps:**
1. **Validate & Extract**: Same as Option 1
2. **Calculate Split Point**: `dayBefore = occurrenceDate.AddDays(-1)`
3. **Delete Original Pattern**: Remove existing record
4. **Create 2 New Patterns** (same `schedule_id`):
   - **Pattern 1**: `[start_date to dayBefore]` with original settings
   - **Pattern 2**: `[occurrenceDate to end_date]` with new settings + original recurrence rule
5. **Update Schedule Table**: Maintain full date range

#### **Option 3: Update All Occurrences**
```
Original:  [────────────────────────────────]
          Nov 1                        Nov 30

After:    [████████████████████████████████]
         Nov 1                        Nov 30
```

**Algorithm Steps:**
1. **Simple Update**: Modify existing `schedule_pattern` record
2. **Apply New Values**: Update only provided fields
3. **Preserve Structure**: Keep same dates and recurrence rule

### 🔧 **Implementation Details**

#### **Core Methods:**

```csharp
// Master update controller
static void UpdateScheduleFlow(NpgsqlConnection conn)

// Pattern splitting algorithms  
static void UpdateThisOnly(conn, tran, scheduleId, occurrenceDate, newValues...)
static void UpdateThisAndForward(conn, tran, scheduleId, occurrenceDate, newValues...)
static void UpdateAllOccurrences(conn, tran, scheduleId, newValues...)

// Helper utilities
static SchedulePatternInfo GetSchedulePattern(conn, tran, scheduleId)
static void CreateSchedulePattern(conn, tran, scheduleId, dates, times, settings...)
static void UpdateSchedulePattern(conn, tran, scheduleId, dates, times, settings...)
```

#### **Data Structures:**
```csharp
public class SchedulePatternInfo
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string CaregiverName { get; set; }
    public string? ServiceType { get; set; }
    public string RecurrenceRule { get; set; }
}
```

### 🛡️ **Transaction Safety**
- **Atomic Operations**: All pattern operations wrapped in database transactions
- **Rollback on Error**: Any failure restores original state
- **Referential Integrity**: Foreign key relationships maintained
- **Consistency Checks**: Validates pattern continuity

### 📈 **Performance Characteristics**

| Operation | DB Writes | Complexity | Use Case |
|-----------|-----------|------------|----------|
| Update All | 1 UPDATE | O(1) | Bulk changes |
| Update Forward | 1 DELETE + 2 INSERTs | O(1) | Policy changes |
| Update This Only | 1 DELETE + 3 INSERTs | O(1) | Exception handling |

### ⚡ **Recurrence Materialization Engine**

#### **Enhanced Rule Parser:**
```csharp
public static class RecurrenceMaterializer
{
    // Handles both quoted and unquoted rules: "2 1 0" and 2 1 0
    public static List<DateTime> Materialize(DateTime start, DateTime end, string rule)
}
```

#### **Supported Patterns:**
- **Type 1**: Single occurrence `"1 1"`
- **Type 2**: Daily patterns `"2 [interval] [mode]"` 
  - Mode 0: All days
  - Mode 1: Weekdays only
- **Type 3**: Weekly patterns `"3 [interval] [days]"`
  - Days: 1234567 (Sun-Sat)

---
---

## 🧱 3️⃣ Table Modules

### 🧍‍♂️ Caregiver Module
**Table**: `caregiver`  
**CRUD Operations**:
- Insert caregiver
- Update caregiver info  
- Delete caregiver
- View all caregivers

### 🧍 Client Module
**Table**: `client`  
**CRUD Operations**:
- Insert client
- Update client info
- Delete client  
- View all clients

### 📅 Schedule Pattern Module  
**Tables**: `schedule`, `schedule_pattern`

**Core Operations**:
- **🆕 Insert with Conflict Detection** ⭐
- **Advanced Update with Pattern Splitting** ⭐
- Delete pattern
- View all active patterns
- Fetch patterns within date range (for conflict detection)

**Enhanced Insert Features**:
- **Comprehensive Conflict Detection Pipeline**
- **Date-wise Conflict Reporting**
- **User Choice: Ignore Conflicts or Cancel**
- **Multiple Conflict Types Supported**
- **Transaction-safe insertion with conflict awareness**

**Enhanced Update Features**:
- Interactive schedule selection with materialized occurrences
- Three update modes with visual pattern splitting
- Granular field updates (time, caregiver, service type)
- Transaction-safe pattern management

## 🧩 4️⃣ Conflict Data Modules
Each module provides read-only data to support the conflict detection logic.

| Module | Table | Purpose |
|--------|-------|---------|
| 🕒 Availability | `m_caregiver_availability` | Day/time caregiver available |
| ⚖️ Compliance | `m_caregiver_compliance` | Check license/expiry for validity |
| 📍 Distance | `m_caregiver_preferred_distance` | Max travel range (km) |
| 🚫 Exclusions | `schedule_exclusion` (future) | Exclude days from recurrence |
| ✅ Completion | `schedule_completion` (future) | Mark finished occurrences |

Each module will expose one function or SQL view to fetch all relevant rows for a caregiver between date ranges.

🧠 4️⃣ Core Query Logic
🗓 Step 1: Fetch relevant schedules for range
Fetch all patterns overlapping with new_task.start_date ± 7 days.

sql
Copy code
SELECT *
FROM schedule_pattern
WHERE start_date <= @end_date
  AND end_date >= @start_date
  AND caregiver_name = @caregiver_name;
⚙️ Step 2: Fetch supporting data
Fetch in parallel or sequentially:

sql
Copy code
SELECT * FROM m_caregiver_availability WHERE caregiver_id = @id;
SELECT * FROM m_caregiver_compliance WHERE caregiver_id = @id AND is_active = true;
SELECT * FROM m_caregiver_preferred_distance WHERE caregiver_id = @id;
🧩 Step 3: Filter exclusions & completions (if available)
Skip materialization for:

Excluded days

Completed schedules

⚡ Step 4: Materialization (in C#)
Materialize only valid, non-excluded, overlapping occurrences from existing patterns within the new task’s window.

Pseudo:

```csharp
foreach (var pattern in activePatterns)
{
    foreach (var date in pattern.GetDatesInRange(start, end))
    {
        if (!excluded.Contains(date) && !completed.Contains(date))
            occurrences.Add(date);
    }
}
```

## 📊 6️⃣ Caching & Optimization
- Cache weekly summaries for hour limits
- Cache compliance validity by expiry date  
- Cache availability matrix (7×24 grid)

## 💾 7️⃣ Space + Time Complexity Reference

| Component | Expected Rows (5 yrs) | Size/Row | Est. Space | Notes |
|-----------|----------------------|----------|------------|--------|
| SchedulePattern | 14,600 | ~150 B | ~2.2 MB | active patterns only |
| Availability | 365 × 7 × 1 | ~100 B | ~0.25 MB | weekly pattern data |
| Compliance | ~50 | ~200 B | ~10 KB | rarely changes |
| Distance | ~10 | ~120 B | ~1 KB | fixed range data |
| Weekly summary cache | 260 | ~80 B | ~20 KB | 5-year weekly rollup |

**Total ≈ 2.5–3 MB per caregiver (5 years)**
**Total ≈ 2.5–3 MB per caregiver (5 years)**

## 🪜 8️⃣ Implementation Phases

### **Phase 1 — Base CRUD Operations** ✅
- [x] Create Console Menu (Schedule/Client/Pattern)
- [x] Implement basic Insert/View operations
- [x] Enhanced Delete with pattern cleanup

### **Phase 2 — Advanced Pattern Updates** ✅  
- [x] **Three-way pattern splitting algorithm**
- [x] **Interactive schedule selection with materialized views**
- [x] **Transaction-safe pattern management**
- [x] **Same schedule ID preservation across splits**

### **Phase 3 — Data Fetch for Conflict Detection**
- [ ] Write SQL for availability, compliance, distance
- [ ] Write functions to fetch those in C#

### **Phase 4 — Materialization & Filtering**
- [x] Enhanced recurrence rule parser (quoted/unquoted)
- [x] Range overlap logic in C#
- [ ] Apply exclusions and completions filtering
- [x] Materialize valid occurrences

### **Phase 5 — Conflict Rules**
- [ ] Add rule evaluation (overlap, availability, compliance, distance)
- [ ] Return conflict list to UI layer

## 🧭 9️⃣ Naming Conventions

| Type | Prefix | Example |
|------|--------|---------|
| Table | `m_` for master | `m_caregiver_availability` |
| Function | `fn_` | `fn_get_active_schedules` |
| Stored Procedure | `usp_` | `usp_conflict_detection_prepare` |
| Variable | `@snake_case` | `@caregiver_name` |
J
## 🚀 10️⃣ Recent Enhancements

### **⚠️ Conflict Detection Pipeline (Latest)**
- **Comprehensive Conflict Checking**: 9 different conflict types with severity levels
- **Pre-Update Validation**: Conflicts detected before any database changes
- **User Confirmation Flow**: Clear conflict reporting with proceed/cancel options
- **Optimized Detection**: Efficient algorithms for large-scale schedule validation
- **Extensible Architecture**: Easy to add new conflict types and rules

#### **Supported Conflict Types:**
1. **Schedule Overlap** - Caregiver double-booking prevention
2. **Caregiver Compliance Expired** - License/insurance/certification validation
3. **Caregiver Not Preferred** - Client preference enforcement
4. **Caregiver Not Available** - Unavailability period checking
5. **Exceeds Daily/Weekly Hour Limits** - Working hour regulation compliance
6. **Authorization Limit Exceeded** - Client service hour validation
7. **Ad-Hoc Authorization Limit Exceeded** - One-time visit validation
8. **Ad-Hoc Weekly Limit Exceeded** - Caregiver overtime prevention

#### **Conflict Detection Flow:**
```
User Request → Extract Schedule Info → Simulate Update → Run All Checks → 
Report Conflicts → User Decision → Proceed/Cancel → Database Update
```

### **✨ Pattern Update Algorithm**
- **Smart Pattern Splitting**: Automatically splits recurring patterns based on update scope
- **Same Schedule ID Preservation**: All split patterns maintain parent schedule relationship  
- **Transaction Safety**: Atomic operations with rollback capability
- **Enhanced User Experience**: Interactive selection with materialized occurrence preview
- **Flexible Field Updates**: Granular control over time, caregiver, and service modifications

### **🔧 Technical Improvements**
- **Enhanced Input Validation**: Robust date parsing with error handling
- **Improved Rule Parser**: Handles both `'2 1 0'` and `2 1 0` formats
- **Database Schema Adaptation**: Removed dependency on non-existent `caregiver_id` column
- **Clean Code Structure**: Modular methods for each update operation type

## 🧩 11️⃣ Future Enhancements
- [ ] Add `schedule_exclusion` and `schedule_completion` tables
- [ ] Add task-type filters and client priority handling  
- [ ] Enable multi-caregiver conflict batching
- [ ] Move filtering to stored procedure for pre-optimized range fetch
- [ ] Add pattern merge functionality for combining adjacent patterns
- [ ] Implement bulk pattern operations for efficiency

## 🧰 12️⃣ Tools & Libraries
- **PostgreSQL 15+** - Primary database engine
- **Npgsql for .NET** - Database connectivity
- **C# 10 / .NET 6+** - Application framework
- **Console Application** - Interactive user interface
- **Transaction Management** - Data consistency and safety