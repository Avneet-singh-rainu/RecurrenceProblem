# 🧪 Test Cases - Caregiver Schedule Management System

## Table of Contents
1. [Insert Schedule Tests](#insert-schedule-tests)
2. [Update Schedule Tests](#update-schedule-tests)
3. [Delete Schedule Tests](#delete-schedule-tests)
4. [Conflict Detection Tests](#conflict-detection-tests)
5. [Recurrence Pattern Tests](#recurrence-pattern-tests)
6. [Edge Case Tests](#edge-case-tests)
7. [Integration Tests](#integration-tests)

---

## Test Environment Setup

### Database Configuration
```sql
-- Reset test database
DROP DATABASE IF EXISTS schedule_test;
CREATE DATABASE schedule_test;

-- Apply schema from database_schema.sql
\i sql/database_schema.sql

-- Load test data from sample_data_inserts.sql
\i sql/sample_data_inserts.sql
```

### Test Configuration
```csharp
AppSettings.COUNT_OVERNIGHT_ON_CURRENT_DAY = true;
AppSettings.WEEK_START_DAY = "Wednesday";
AppSettings.WEEKLY_THRESHOLD_DAYS = 7;
```

---

## Insert Schedule Tests

### TEST-001: Insert Daily Schedule - Success Path
**Objective**: Verify successful insertion of daily recurring schedule  
**Preconditions**: 
- Client "John Doe" exists (ID: 1)
- Caregiver "Alice Smith" exists (ID: 1, License valid until 2026-12-31)

**Test Data**:
```
Client: John Doe
Caregiver: Alice Smith
Start Date: 2025-11-01
End Date: 2025-11-15
Start Time: 09:00
End Time: 17:00
Recurrence Rule: 2 1 0 (Daily)
Service Type: Personal Care
```

**Steps**:
1. Run `InsertService.InsertNewSchedule()`
2. Enter test data
3. System runs conflict detection

**Expected Result**:
- ✅ No conflicts detected
- Schedule inserted with auto-generated schedule_id and pattern_id
- Database contains 1 row in `schedule` table
- Database contains 1 row in `schedule_pattern` table
- Pattern materializes to 15 occurrences (Nov 1-15)

**Verification Query**:
```sql
SELECT COUNT(*) FROM schedule WHERE client_id = 1 AND caregiver_id = 1;
-- Expected: 1

SELECT * FROM schedule_pattern WHERE schedule_id = (SELECT MAX(schedule_id) FROM schedule);
-- Verify: recurrence_rule = '2 1 0', start_date = '2025-11-01', end_date = '2025-11-15'
```

**Status**: 🟢 Pass / 🔴 Fail

---

### TEST-002: Insert Weekly Schedule - Multiple Days
**Objective**: Test weekly recurrence with specific days

**Test Data**:
```
Recurrence Rule: 3 1 135 (Weekly: Monday, Wednesday, Friday)
Start Date: 2025-11-01 (Saturday)
End Date: 2025-11-30
```

**Expected Result**:
- Materializes to dates: Nov 3, 5, 7, 10, 12, 14, 17, 19, 21, 24, 26, 28
- Total: 12 occurrences
- No Saturday/Sunday/Tuesday/Thursday dates

**Verification**:
```csharp
var occurrences = MaterializeSchedule(scheduleId);
Assert.Equal(12, occurrences.Count);
Assert.All(occurrences, o => Assert.Contains(o.Date.DayOfWeek, 
    new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }));
```

---

### TEST-003: Insert Schedule with Time Overlap Conflict
**Objective**: Verify conflict detection for overlapping times

**Preconditions**:
- Existing schedule: Caregiver "Alice Smith", Nov 10-20, 09:00-17:00, Mon/Wed/Fri

**Test Data**:
```
Same Caregiver: Alice Smith
Dates: 2025-11-10 to 2025-11-20
Time: 10:00 - 18:00 (overlaps existing 09:00-17:00)
Recurrence: Weekly Mon/Wed
```

**Expected Result**:
- ⚠️ Conflicts detected on: Nov 10, 12, 17, 19
- Conflict type: TIME_OVERLAP
- Message: "Time overlaps with existing shift (09:00-17:00)"
- User can choose to proceed or cancel

**Verification**:
```csharp
var conflicts = ConflictDetectionService.DetectConflicts(newSchedule);
Assert.True(conflicts.Count >= 4);
Assert.All(conflicts, c => Assert.Equal("TIME_OVERLAP", c.ConflictType));
```

---

### TEST-004: Insert Schedule with Expired License
**Objective**: Verify compliance conflict detection

**Test Data**:
```
Caregiver: "Bob Johnson" (License expires: 2025-11-15)
Schedule Dates: 2025-11-10 to 2025-11-25
```

**Expected Result**:
- ⚠️ Conflicts detected on: Nov 15-25
- Conflict type: COMPLIANCE_LICENSE
- Message: "Caregiver License expired on 2025-11-15"

**Verification**:
```csharp
Assert.Contains(conflicts, c => 
    c.ConflictType == "COMPLIANCE_LICENSE" && 
    c.ConflictDate >= new DateTime(2025, 11, 15));
```

---

## Update Schedule Tests

### TEST-005: Update This Only - Middle of Pattern
**Objective**: Verify single occurrence update creates 3 patterns

**Preconditions**:
- Pattern exists: Nov 1-30, Mon/Wed/Fri, 09:00-17:00
- Pattern ID: 5

**Test Data**:
```
Pattern ID: 5
Occurrence Date: 2025-11-15 (Friday)
Update Type: 1 (This Only)
New Time: 10:00 - 18:00
```

**Steps**:
1. Call `UpdateService.UpdatePatternThisOnly(patternId, occurrenceDate, updates)`
2. System runs conflict detection for Nov 15 only

**Expected Result**:
- Pattern 5 deleted from database
- 3 new patterns created:
  - Pattern A: Nov 1-14, Mon/Wed/Fri, 09:00-17:00
  - Pattern B: Nov 15 only, 10:00-18:00
  - Pattern C: Nov 17-30, Mon/Wed/Fri, 09:00-17:00
- Total occurrences unchanged (pattern B has 1 occurrence)

**Verification**:
```sql
SELECT COUNT(*) FROM schedule_pattern WHERE schedule_id = (SELECT schedule_id FROM schedule_pattern WHERE pattern_id = 5 LIMIT 1);
-- Expected: 3 (after update, pattern 5 no longer exists)

-- Verify middle pattern (Nov 15)
SELECT * FROM schedule_pattern WHERE start_date = '2025-11-15' AND end_date = '2025-11-15';
-- Verify: start_time = '10:00', end_time = '18:00'
```

---

### TEST-006: Update This Only - First Occurrence
**Objective**: Test edge case of updating first date in pattern

**Test Data**:
```
Occurrence Date: 2025-11-03 (First Monday)
Update Type: This Only
```

**Expected Result**:
- Only 2 patterns created (no "before" pattern):
  - Pattern A: Nov 3 only (NEW)
  - Pattern B: Nov 5-30, Mon/Wed/Fri (OLD)

---

### TEST-007: Update This Only - Last Occurrence
**Objective**: Test edge case of updating last date in pattern

**Test Data**:
```
Occurrence Date: 2025-11-28 (Last Friday)
Update Type: This Only
```

**Expected Result**:
- Only 2 patterns created (no "after" pattern):
  - Pattern A: Nov 3-26, Mon/Wed/Fri (OLD)
  - Pattern B: Nov 28 only (NEW)

---

### TEST-008: Update This And Forward - Single Pattern
**Objective**: Verify forward update splits pattern into 2

**Preconditions**:
- Pattern ID: 5, Nov 1-30, Daily, Caregiver: Alice

**Test Data**:
```
Pattern ID: 5
Occurrence Date: 2025-11-15
Update Type: 2 (This And Forward)
New Caregiver: Bob Johnson
New Recurrence: 3 1 246 (Tue/Thu/Sat)
```

**Expected Result**:
- Pattern 5 deleted
- 2 new patterns created:
  - Pattern A: Nov 1-14, Daily, Alice (OLD)
  - Pattern B: Nov 15-30, Tue/Thu/Sat, Bob (NEW)

**Verification**:
```sql
-- Check pattern before occurrence date
SELECT * FROM schedule_pattern WHERE end_date < '2025-11-15';
-- Verify: caregiver_id = Alice's ID, recurrence_rule = '2 1 0'

-- Check pattern from occurrence date forward
SELECT * FROM schedule_pattern WHERE start_date >= '2025-11-15';
-- Verify: caregiver_id = Bob's ID, recurrence_rule = '3 1 246'
```

---

### TEST-009: Update This And Forward - Multiple Patterns in Schedule
**Objective**: **CRITICAL TEST** - Verify schedule-wide forward update with pattern consolidation

**Preconditions**:
- Schedule ID: 10, has 3 patterns:
  - Pattern A: Nov 1-10, Mon/Wed/Fri, 09:00-17:00, Caregiver: Alice
  - Pattern B: Nov 11-20, Tue/Thu, 10:00-18:00, Caregiver: Alice
  - Pattern C: Nov 21-30, Mon/Wed/Fri, 09:00-17:00, Caregiver: Alice

**Test Data**:
```
Selected Pattern: Pattern B (pattern_id = 12)
Occurrence Date: 2025-11-15
Update Type: 2 (This And Forward)
New Time: 08:00 - 16:00
New Caregiver: Bob Johnson
```

**Expected Behavior**:
1. System detects Patterns A, B, C are all in same schedule (schedule_id = 10)
2. System fetches ALL patterns in schedule
3. System analyzes each pattern relative to occurrence date (Nov 15):
   - Pattern A (Nov 1-10): Entirely BEFORE → Keep OLD settings
   - Pattern B (Nov 11-20): SPANS occurrence → Split (before=OLD, forward=NEW)
   - Pattern C (Nov 21-30): Entirely AFTER → Apply NEW settings
4. System deletes ALL 3 patterns
5. System creates new patterns:
   - **Pattern NEW-A**: Nov 1-10, OLD settings (Pattern A unchanged)
   - **Pattern NEW-B1**: Nov 11-14, OLD settings (Pattern B before split)
   - **Pattern NEW-COMBINED**: Nov 15-30, NEW settings (consolidates B forward + C)

**Expected Result**:
- 3 patterns in database after update:
  - Nov 1-10: Alice, Mon/Wed/Fri, 09:00-17:00
  - Nov 11-14: Alice, Tue/Thu, 10:00-18:00
  - **Nov 15-30: Bob, Tue/Thu, 08:00-16:00** ← COMBINED PATTERN

**Verification**:
```sql
SELECT COUNT(*) FROM schedule_pattern WHERE schedule_id = 10;
-- Expected: 3

-- Check combined forward pattern
SELECT * FROM schedule_pattern WHERE schedule_id = 10 AND start_date = '2025-11-15';
-- Verify: end_date = '2025-11-30', caregiver_id = Bob's ID, start_time = '08:00', end_time = '16:00'

-- Verify NO separate pattern for Nov 21-30
SELECT COUNT(*) FROM schedule_pattern WHERE schedule_id = 10 AND start_date = '2025-11-21';
-- Expected: 0 (should be merged into Nov 15-30 pattern)
```

---

### TEST-010: Update All Occurrences
**Objective**: Verify entire pattern update without splitting

**Test Data**:
```
Pattern ID: 5
Occurrence Date: 2025-11-15 (any date in pattern)
Update Type: 3 (Update All)
New Service Type: Companion Care
New Recurrence: 3 1 1357 (Mon/Wed/Fri/Sun)
```

**Expected Result**:
- Pattern 5 updated IN PLACE (not deleted)
- No new patterns created
- All occurrences reflect new values
- Total pattern count unchanged

**Verification**:
```sql
SELECT COUNT(*) FROM schedule_pattern WHERE pattern_id = 5;
-- Expected: 1 (same pattern, updated)

SELECT service_type, recurrence_rule FROM schedule_pattern WHERE pattern_id = 5;
-- Verify: service_type = 'Companion Care', recurrence_rule = '3 1 1357'
```

---

## Delete Schedule Tests

### TEST-011: Delete Schedule with Single Pattern
**Objective**: Verify complete schedule deletion

**Preconditions**:
- Schedule ID: 20, has 1 pattern

**Steps**:
1. Call `DeleteService.DeleteSchedule(scheduleId)`
2. Confirm deletion

**Expected Result**:
- Pattern deleted from `schedule_pattern` table
- Schedule remains in `schedule` table (orphaned)

**Verification**:
```sql
SELECT COUNT(*) FROM schedule_pattern WHERE schedule_id = 20;
-- Expected: 0

SELECT COUNT(*) FROM schedule WHERE schedule_id = 20;
-- Expected: 1 (schedule row still exists)
```

---

### TEST-012: Delete Schedule with Multiple Patterns
**Objective**: Verify all patterns deleted for schedule

**Preconditions**:
- Schedule ID: 30, has 5 patterns

**Expected Result**:
- All 5 patterns deleted
- No orphaned patterns remain

**Verification**:
```sql
SELECT COUNT(*) FROM schedule_pattern WHERE schedule_id = 30;
-- Expected: 0
```

---

## Conflict Detection Tests

### TEST-013: Time Overlap Detection - Exact Same Time
**Objective**: Detect exact time match

**Existing Schedule**:
- Nov 10, 09:00-17:00

**New Schedule**:
- Nov 10, 09:00-17:00

**Expected Result**:
- Conflict: TIME_OVERLAP
- Message: "Time overlaps with existing shift (09:00-17:00)"

---

### TEST-014: Time Overlap Detection - Partial Overlap
**Objective**: Detect partial time overlap

**Test Cases**:
| Existing | New | Expected Conflict |
|----------|-----|-------------------|
| 09:00-17:00 | 10:00-18:00 | TIME_OVERLAP |
| 09:00-17:00 | 08:00-10:00 | TIME_OVERLAP |
| 09:00-17:00 | 16:00-20:00 | TIME_OVERLAP |
| 09:00-17:00 | 17:00-21:00 | TIME_OVERLAP (adjacent) |

---

### TEST-015: Daily Hour Limit Exceeded
**Objective**: Detect when cumulative daily hours exceed limit

**Caregiver Config**:
- Max hours per day: 12

**Existing Schedules**:
- Nov 10: 09:00-17:00 (8 hours)

**New Schedule**:
- Nov 10: 18:00-23:00 (5 hours)
- Total: 13 hours

**Expected Result**:
- Conflict: DAILY_HOUR_LIMIT
- Message: "Daily hours 13.0h exceed limit 12.0h"

---

### TEST-016: Weekly Hour Limit Exceeded
**Objective**: Detect weekly cumulative hours

**Caregiver Config**:
- Max hours per week: 40
- Week start: Wednesday

**Existing Schedules (Week of Nov 10-16)**:
- Nov 10-14: 8 hours/day = 40 hours

**New Schedule**:
- Nov 15: 09:00-17:00 (8 hours)
- Total week: 48 hours

**Expected Result**:
- Conflict: WEEKLY_HOUR_LIMIT
- Message: "Weekly hours 48.0h exceed limit 40.0h (week starting 2025-11-10)"

---

### TEST-017: Caregiver Unavailability Detection
**Objective**: Detect schedule during unavailability period

**Caregiver Unavailability**:
- Nov 15-20: "Vacation"

**New Schedule**:
- Nov 17: 09:00-17:00

**Expected Result**:
- Conflict: UNAVAILABILITY
- Message: "Caregiver unavailable (all day): Vacation"

---

### TEST-018: Client Preference Violation
**Objective**: Detect not-preferred client assignment

**Caregiver Config**:
- notPreferredClients: ["John Doe"]

**New Schedule**:
- Client: John Doe

**Expected Result**:
- Conflict: CLIENT_PREFERENCE
- Message: "Caregiver has marked client 'John Doe' as not preferred"

---

### TEST-019: Multiple Conflicts Same Date
**Objective**: Detect all conflict types on single date

**Scenario**:
- Nov 15: License expired + Time overlap + Daily limit

**Expected Result**:
```
📅 2025-11-15 (Friday):
 🔴 [COMPLIANCE_LICENSE] Caregiver License expired on 2025-11-15
 🟠 [TIME_OVERLAP] Time overlaps with existing shift (09:00-17:00)
 🟠 [DAILY_HOUR_LIMIT] Daily hours 14.0h exceed limit 12.0h
```

---

## Recurrence Pattern Tests

### TEST-020: Daily Recurrence Materialization
**Objective**: Verify daily pattern generates correct dates

**Pattern**:
- Recurrence: 2 1 0
- Start: 2025-11-01
- End: 2025-11-10

**Expected Occurrences**:
- Nov 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 (10 dates)

---

### TEST-021: Weekly Recurrence - Single Day
**Objective**: Test weekly pattern with one day

**Pattern**:
- Recurrence: 3 1 1 (Weekly Monday)
- Start: 2025-11-01 (Saturday)
- End: 2025-11-30

**Expected Occurrences**:
- Nov 3, 10, 17, 24 (4 Mondays)

---

### TEST-022: Weekly Recurrence - Multiple Days
**Objective**: Test weekly pattern with multiple days

**Pattern**:
- Recurrence: 3 1 135 (Mon/Wed/Fri)
- Start: 2025-11-01
- End: 2025-11-30

**Expected Occurrences**:
- 12 dates: 3, 5, 7, 10, 12, 14, 17, 19, 21, 24, 26, 28

---

### TEST-023: Bi-Weekly Recurrence
**Objective**: Test every-other-week pattern

**Pattern**:
- Recurrence: 3 2 135 (Every 2 weeks: Mon/Wed/Fri)
- Start: 2025-11-01
- End: 2025-11-30

**Expected Occurrences**:
- Week 1: Nov 3, 5, 7
- Week 3: Nov 17, 19, 21
- Total: 6 dates

---

## Edge Case Tests

### TEST-024: Overnight Shift - Hour Calculation
**Objective**: Verify overnight shift counting with CONFIG flag

**Config**: `COUNT_OVERNIGHT_ON_CURRENT_DAY = true`

**Schedule**:
- Date: Nov 10
- Time: 22:00 to 06:00 (next day)

**Expected Result**:
- Total hours: 8
- Counted on: Nov 10 (not split between Nov 10 and Nov 11)

---

### TEST-025: Week Boundary - Wednesday Start
**Objective**: Test weekly hours with custom week start

**Config**: `WEEK_START_DAY = Wednesday`

**Schedule**:
- Nov 10 (Wed): 8 hours
- Nov 11 (Thu): 8 hours
- Nov 16 (Tue): 8 hours ← Still same week

**Expected Result**:
- Cumulative weekly hours for week starting Nov 10: 24 hours

---

### TEST-026: Pattern Spanning Occurrence Date
**Objective**: Test "Update This And Forward" with pattern that spans selected date

**Pattern**:
- Nov 1-30, Daily

**Update**:
- Occurrence: Nov 15
- Update Type: This And Forward

**Expected Result**:
- Pattern 1: Nov 1-14 (OLD)
- Pattern 2: Nov 15-30 (NEW)

---

### TEST-027: Pattern Not Covering Occurrence Date
**Objective**: Test update when occurrence falls outside pattern range

**Pattern**:
- Nov 1-10, Mon/Wed/Fri

**Update**:
- Occurrence: Nov 15 ← Not in pattern
- Update Type: This And Forward

**Expected Result**:
- Pattern unchanged (occurrence not covered)
- Warning: "Selected date does not fall within pattern range"

---

### TEST-028: Large Pattern Materialization (1000+ Occurrences)
**Objective**: Test performance with large datasets

**Pattern**:
- Daily schedule for 3 years (2025-01-01 to 2027-12-31)
- Expected occurrences: ~1095

**Expected Result**:
- Warning displayed if > 1000 dates
- Materialization completes within 2 seconds
- Conflict detection uses optimized algorithm

---

### TEST-029: Conflict Detection Excludes Updated Parts
**Objective**: Verify split patterns don't self-conflict

**Pattern**:
- Nov 1-30, Daily, 09:00-17:00

**Update (This Only)**:
- Nov 15, change to 10:00-18:00

**Expected Result**:
- System creates:
  - Pattern A: Nov 1-14
  - Pattern B: Nov 15 (NEW)
  - Pattern C: Nov 16-30
- Conflict detection runs ONLY on Pattern B (Nov 15)
- Patterns A and C excluded from conflict checks

**Verification**:
```csharp
// SplitPatternBeforeConflictDetection should return:
// existingSchedules that EXCLUDE Nov 1-14 and Nov 16-30
var (existing, new) = UpdateService.SplitPatternBeforeConflictDetection(pattern, updateType, occurrenceDate);
Assert.DoesNotContain(existing, s => s.Date >= Nov1 && s.Date <= Nov14);
Assert.DoesNotContain(existing, s => s.Date >= Nov16 && s.Date <= Nov30);
```

---

### TEST-030: Forward Update Excludes Entire Schedule's Updated Parts
**Objective**: Verify "This And Forward" excludes ALL forward patterns from conflicts

**Preconditions**:
- Schedule has 3 patterns: A (Nov 1-10), B (Nov 11-20), C (Nov 21-30)

**Update**:
- Pattern B, occurrence Nov 15, This And Forward

**Expected Result**:
- Conflict detection excludes:
  - Pattern B: Nov 15-20
  - Pattern C: Nov 21-30
- Conflict detection checks ONLY against:
  - Pattern A: Nov 1-10
  - Pattern B: Nov 11-14
  - Other schedules (different schedule_id)

---

## Integration Tests

### TEST-031: Full Workflow - Insert → Update → Delete
**Objective**: Test complete lifecycle

**Steps**:
1. Insert schedule (Nov 1-30, Daily)
2. Update This Only (Nov 15)
3. Update This And Forward (Nov 20)
4. Delete schedule

**Expected Result**:
- All operations succeed
- Database consistent at each step
- No orphaned records

---

### TEST-032: Concurrent Updates - Transaction Rollback
**Objective**: Test database integrity with concurrent modifications

**Scenario**:
- Two users update same pattern simultaneously

**Expected Result**:
- One transaction succeeds
- Other transaction rolls back
- No data corruption

---

### TEST-033: Multi-Caregiver Schedule Conflict
**Objective**: Test conflict detection across multiple caregivers

**Scenario**:
- Client has 2 caregivers scheduled at overlapping times

**Expected Result**:
- No conflicts (different caregivers)
- Both schedules inserted successfully

---

## Test Metrics

| Category | Test Count | Priority |
|----------|------------|----------|
| Insert Tests | 4 | HIGH |
| Update Tests | 6 | **CRITICAL** |
| Delete Tests | 2 | MEDIUM |
| Conflict Detection | 7 | HIGH |
| Recurrence Tests | 4 | MEDIUM |
| Edge Cases | 7 | HIGH |
| Integration | 3 | MEDIUM |
| **TOTAL** | **33** | |

---

## Test Execution Checklist

- [ ] Database setup complete
- [ ] Test data loaded
- [ ] Configuration verified
- [ ] All insert tests passed
- [ ] **All update tests passed** (especially TEST-009)
- [ ] All conflict detection tests passed
- [ ] Edge cases handled
- [ ] Integration tests passed
- [ ] Performance acceptable
- [ ] Database integrity verified

---

## Critical Test Priority

**Must Pass Before Production**:
1. ✅ **TEST-009**: Update This And Forward - Multiple Patterns (CRITICAL)
2. ✅ **TEST-005**: Update This Only - Middle of Pattern
3. ✅ **TEST-013-019**: All conflict detection tests
4. ✅ **TEST-029-030**: Conflict exclusion logic

---

## Known Issues / Notes

- **File Locking Warning**: Application must be closed before running tests
- **Unreachable Code Warnings**: ConflictDetectionService has some unreachable return statements (non-critical)
- **Performance**: Large patterns (1000+ occurrences) may take 1-2 seconds to materialize

---

## Test Data Scripts

See `/sql/sample_data_inserts.sql` for comprehensive test data setup.

