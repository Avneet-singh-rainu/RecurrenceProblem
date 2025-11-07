# 🧪 Manual Testing Guide - Current Implementation

**Last Updated**: 2025-11-07  
**Scope**: Testing the implemented features (Insert, Update, Delete, View, 6 Conflict Types)

---

## 🎯 **Pre-Test Setup**

### 1. Database Setup
```bash
# From sql folder
psql -U postgres -f create_database.sql
psql -U postgres -d scheduling_db -f database_schema.sql
psql -U postgres -d scheduling_db -f sample_data.sql
```

### 2. Verify Sample Data
```sql
-- Check caregivers
SELECT * FROM caregiver;

-- Check clients  
SELECT * FROM client;

-- Check existing schedules
SELECT s.schedule_id, c.client_name, cg.caregiver_name, s.start_date, s.end_date
FROM schedule s
JOIN client c ON s.client_id = c.client_id
JOIN caregiver cg ON s.primary_caregiver_id = cg.caregiver_id
WHERE s.is_active = true;

-- Check patterns
SELECT * FROM schedule_pattern WHERE is_active = true;
```

### 3. Build and Run
```bash
cd RecurrenceProblemSolution
dotnet build
dotnet run
```

---

## 📝 **Test Execution Checklist**

### **TEST-001: Create Simple Daily Schedule (Happy Path)**

**Objective**: Verify basic schedule creation with no conflicts

**Steps**:
1. Select option `1` (Insert)
2. Enter:
   ```
   Client name: suman
   Caregiver name: ravi
   Start date: 2025-12-01
   End date: 2025-12-07
   Start time: 10:00
   End time: 12:00
   Recurrence rule: 2 1 0  (Daily, every 1 day)
   Service type: [Enter]
   ```

**Expected Result**:
- ✅ "Checking for conflicts..."
- ✅ "Materialized X occurrences for new schedule"
- ✅ "Conflict detection complete: 0 conflicts found" (if no existing schedules overlap)
- ✅ Schedule inserted successfully
- ✅ Database should have new schedule_id and pattern_id

**Verification Query**:
```sql
SELECT s.schedule_id, sp.pattern_id, sp.start_date, sp.end_date, 
       sp.start_time, sp.end_time, sp.recurrence_rule
FROM schedule s
JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
WHERE s.is_active = true
ORDER BY s.created_on DESC
LIMIT 1;
```

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-002: Create Weekly Schedule with Specific Days**

**Objective**: Test weekly recurrence pattern

**Steps**:
1. Select option `1`
2. Enter:
   ```
   Client name: suman
   Caregiver name: ravi
   Start date: 2025-12-01
   End date: 2025-12-31
   Start time: 14:00
   End time: 16:00
   Recurrence rule: 3 1 135  (Weekly, every 1 week, Mon/Wed/Fri)
   Service type: [Enter]
   ```

**Expected Result**:
- ✅ Should materialize ~13 occurrences (only Mon/Wed/Fri in Dec 2025)
- ✅ Conflicts detected or none
- ✅ Pattern saved with recurrence_rule = "3 1 135"

**Verification**:
```sql
-- Count expected occurrences for Mon/Wed/Fri in Dec 2025
-- Should be approximately 13 days
```

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-013: Time Overlap Conflict Detection**

**Objective**: Detect overlapping schedules for same caregiver

**Prerequisites**: Run TEST-001 first to create base schedule (10:00-12:00)

**Steps**:
1. Select option `1`
2. Enter:
   ```
   Client name: suman
   Caregiver name: ravi  (SAME caregiver)
   Start date: 2025-12-01
   End date: 2025-12-07
   Start time: 11:00  (Overlaps with 10:00-12:00)
   End time: 13:00
   Recurrence rule: 2 1 0
   Service type: [Enter]
   ```

**Expected Result**:
- ✅ "Found X potential conflicts"
- ✅ Should show `[ScheduleOverlap]` conflicts
- ✅ Each conflict should show:
  ```
  🔴 [ScheduleOverlap] New task has overlapping time with existing shift on 2025-12-01:
      New task: 11:00-13:00, Existing shift: 10:00-12:00 (Schedule X, Client: suman)
  ```
- ✅ User can choose: (1) Ignore conflicts (2) Cancel

**Test Adjacent Times** (No Break):
3. Try again with:
   ```
   Start time: 12:00  (Ends exactly when previous starts)
   End time: 14:00
   ```

**Expected Result**:
- ✅ Should show `[ScheduleOverlap] New task has adjacent (no break) time...`

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-014: Caregiver Unavailability Conflict**

**Objective**: Detect conflicts with unavailable periods

**Prerequisites**: Add unavailability to database
```sql
INSERT INTO caregiver_unavailability (caregiver_id, start_date, end_date, reason, is_active)
VALUES (1, '2025-12-05', '2025-12-07', 'Personal leave', true);
```

**Steps**:
1. Select option `1`
2. Enter:
   ```
   Client name: suman
   Caregiver name: ravi
   Start date: 2025-12-01
   End date: 2025-12-10
   Start time: 09:00
   End time: 11:00
   Recurrence rule: 2 1 0
   Service type: [Enter]
   ```

**Expected Result**:
- ✅ Should show conflicts for Dec 5-7:
  ```
  🔴 [CaregiverNotAvailable] Caregiver unavailable (all day): Personal leave
  ```

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-015: Compliance Expiry Conflict**

**Objective**: Detect expired certifications/licenses

**Prerequisites**: Check caregiver compliance dates
```sql
SELECT caregiver_name, license_expiry, insurance_expiry, certification_expiry
FROM caregiver
WHERE caregiver_id = 1;
```

**Steps**:
1. If all dates are future, update one to past:
   ```sql
   UPDATE caregiver 
   SET certification_expiry = '2025-08-15'
   WHERE caregiver_id = 1;
   ```

2. Select option `1`
3. Enter schedule for ravi in future dates

**Expected Result**:
- ✅ Should show on ALL dates:
  ```
  🔴 [CaregiverComplianceExpired] Certification expired on 2025-08-15
  ```

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-016: Client Preference Conflict**

**Objective**: Detect not-preferred caregiver assignments

**Prerequisites**: Add preference
```sql
INSERT INTO caregiver_client_preferences (caregiver_id, client_id, preference_type, is_active)
VALUES (1, 1, 'NOT_PREFERRED', true);
```

**Steps**:
1. Select option `1`
2. Assign ravi to suman (should trigger conflict)

**Expected Result**:
- ✅ Should show:
  ```
  🟡 [CaregiverNotPreferred] Caregiver has marked client 'suman' as not preferred
  ```

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-017: Daily Hour Limit Conflict**

**Objective**: Detect when daily hours exceed limit

**Prerequisites**: Set low daily limit
```sql
UPDATE caregiver_constraints 
SET max_daily_hours = 5
WHERE caregiver_id = 1;
```

**Steps**:
1. Create schedule with 6+ hours:
   ```
   Start time: 08:00
   End time: 15:00  (7 hours)
   ```

**Expected Result**:
- ✅ Should show:
  ```
  🔴 [ExceedsDailyHourLimit] Daily hours 7.0h exceed limit 5h
  ```

**Test with Existing Schedules**:
2. If there's already a 3-hour schedule, create 3-hour new schedule
3. Should show: `Daily hours 6.0h exceed limit 5h`

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-018: Weekly Hour Limit Conflict**

**Objective**: Detect when weekly hours exceed limit

**Prerequisites**: Set low weekly limit
```sql
UPDATE caregiver_constraints 
SET max_weekly_hours = 20
WHERE caregiver_id = 1;
```

**Steps**:
1. Create daily schedule for 1 week with 4 hours/day:
   ```
   Start date: 2025-12-01 (Wednesday - week start)
   End date: 2025-12-07
   Start time: 09:00
   End time: 13:00  (4 hours)
   Recurrence: 2 1 0
   ```

**Expected Result**:
- ✅ Should show weekly total = 28 hours (7 days × 4 hours)
- ✅ Conflict: `[ExceedsWeeklyHourLimit] Weekly hours 28.0h exceed limit 20h (week starting 2025-12-01)`
- ✅ **All days in same week should show SAME cumulative weekly hours**

**Verify Week Boundary**:
2. Check if Wednesday (12-04) and Tuesday (12-03) are in different weeks
3. Cumulative should reset on Wednesday

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-025: Overnight Shift Handling**

**Objective**: Test cross-midnight shifts

**Steps**:
1. Create schedule:
   ```
   Start time: 23:00
   End time: 02:00  (next day)
   ```

**Expected Result**:
- ✅ Duration calculated correctly (3 hours, not -21 hours)
- ✅ If `COUNT_OVERNIGHT_ON_CURRENT_DAY = true`:
  - All 3 hours count on start date (Dec 1)
- ✅ If `false`:
  - Split: 1 hour on Dec 1, 2 hours on Dec 2
- ✅ No crashes or negative hours

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-005: Update This Only**

**Objective**: Update single occurrence by splitting pattern

**Prerequisites**: Create base schedule
```sql
-- Should have a daily schedule from Dec 1-31
```

**Steps**:
1. Select option `2` (Update)
2. View available patterns (should list with pattern_id)
3. Select a pattern, enter occurrence date: `2025-12-15`
4. Choose update type: `1` (This Only)
5. Enter new values:
   ```
   New start time: 14:00
   New end time: 16:00
   (Keep other fields same or change)
   ```

**Expected Result**:
- ✅ System shows: "Splitting pattern into 3 parts..."
- ✅ Conflict detection runs
- ✅ After confirmation:
  - Old pattern DELETED
  - 3 new patterns created:
    1. Dec 1-14 with OLD settings
    2. Dec 15 with NEW settings (single occurrence, rule = "1 1 0")
    3. Dec 16-31 with OLD settings

**Verification Query**:
```sql
SELECT pattern_id, start_date, end_date, start_time, end_time, recurrence_rule
FROM schedule_pattern
WHERE schedule_id = [schedule_id]
  AND is_active = true
ORDER BY start_date;
```

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-006: Update This And Forward**

**Objective**: Update from occurrence date to end

**Steps**:
1. Select option `2`
2. Select pattern, enter occurrence: `2025-12-15`
3. Choose update type: `2` (This And Forward)
4. Enter new times: `16:00-18:00`

**Expected Result**:
- ✅ Old pattern DELETED
- ✅ **ALL patterns in same schedule with dates >= Dec 15 are updated**
- ✅ 2 patterns created:
  1. Dec 1-14 with OLD settings
  2. Dec 15-31 with NEW settings (combined into ONE pattern)

**Multi-Pattern Test**:
If schedule has multiple patterns (e.g., Pattern A: Dec 1-15, Pattern B: Dec 16-31):
- ✅ Selecting Dec 20 should update BOTH patterns from Dec 20 onward
- ✅ Pattern A: Dec 1-15 stays
- ✅ Pattern A split: Dec 16-19 stays, Dec 20+ updated
- ✅ Pattern B: Fully updated

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-007: Update All Occurrences**

**Objective**: Update entire pattern

**Steps**:
1. Select option `2`
2. Select pattern
3. Choose update type: `3` (Update All)
4. Enter new values

**Expected Result**:
- ✅ Old pattern DELETED
- ✅ NEW pattern created with ALL new values
- ✅ start_date, end_date, times, recurrence rule all updated
- ✅ Only 1 pattern remains for that schedule (or same count if multi-pattern)

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-008: Update Caregiver (Transfer)**

**Objective**: Change caregiver assignment

**Steps**:
1. Update a pattern
2. Change caregiver name: `ravi` → `amit`
3. Confirm

**Expected Result**:
- ✅ Conflict detection runs for NEW caregiver
- ✅ If amit has overlaps, should show conflicts
- ✅ After save, pattern has new caregiver_id
- ✅ Old occurrences in audit should still show original CG

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-009: Update Multiple Patterns Forward**

**Objective**: Test "This And Forward" affects ALL patterns in schedule

**Prerequisites**: Create schedule with 2 patterns
```sql
-- Pattern 1: Dec 1-15, Mon/Wed/Fri
-- Pattern 2: Dec 16-31, Tue/Thu
```

**Steps**:
1. Update Pattern 2 with occurrence `2025-12-20`
2. Choose "This And Forward"
3. Change times to 10:00-12:00

**Expected Result**:
- ✅ Pattern 1 (Dec 1-15) stays unchanged
- ✅ Pattern 2 splits:
  - Dec 16-19 with OLD times
  - Dec 20-31 with NEW times (10:00-12:00)

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-010: Conflict Override**

**Objective**: Proceed despite conflicts

**Steps**:
1. Create schedule that triggers conflicts (e.g., overlap)
2. System shows conflicts
3. Select option `1` (Ignore conflicts and proceed)

**Expected Result**:
- ✅ Schedule inserted despite conflicts
- ✅ Success message shown
- ✅ Database has the new schedule

**Audit Check** (if audit logging exists):
```sql
-- Should log that user proceeded with conflicts
```

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-026: Distance Calculation**

**Objective**: Verify distance tracking between locations

**Prerequisites**: Set home and client locations
```sql
UPDATE caregiver SET home_location = 'HomeAddress' WHERE caregiver_id = 1;
UPDATE schedule SET client_location = 'ClientAddress1' WHERE schedule_id = X;
```

**Steps**:
1. Create multiple schedules for same day with different clients
2. Check materialized shifts output

**Expected Result**:
- ✅ First shift of day: distance from home
- ✅ Subsequent shifts: distance from previous client location
- ✅ Next day resets to home

**Note**: Currently uses placeholder calculation; real implementation would use geocoding API

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-027: View Schedules**

**Objective**: Test schedule viewing functionality

**Steps**:
1. Select option `4` (View)
2. Enter caregiver name: `ravi`
3. Enter date range: `2025-12-01` to `2025-12-31`

**Expected Result**:
- ✅ Shows all schedules for ravi in December
- ✅ Displays materialized occurrences (actual dates, not just patterns)
- ✅ Shows client name, times, hours
- ✅ Cumulative daily/weekly hours displayed

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-011: Delete Schedule**

**Objective**: Test schedule deletion

**Steps**:
1. Select option `3` (Delete)
2. View available schedules
3. Select a schedule_id
4. Confirm deletion

**Expected Result**:
- ✅ Schedule set to `is_active = false`
- ✅ All patterns under schedule set to `is_active = false`
- ✅ No longer shows in View

**Verification**:
```sql
SELECT schedule_id, is_active FROM schedule WHERE schedule_id = X;
SELECT pattern_id, is_active FROM schedule_pattern WHERE schedule_id = X;
```

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-028: Recurrence Materialization - Daily**

**Objective**: Verify daily pattern generates correct dates

**Steps**:
1. Create schedule:
   ```
   Recurrence rule: 2 1 0  (Daily, every 1 day, no specific days)
   Start: Dec 1, End: Dec 7
   ```

**Expected Result**:
- ✅ Should generate 7 occurrences (Dec 1, 2, 3, 4, 5, 6, 7)

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-029: Recurrence Materialization - Weekly**

**Objective**: Verify weekly pattern with specific days

**Steps**:
1. Create schedule:
   ```
   Recurrence rule: 3 1 135  (Weekly, every 1 week, Mon/Wed/Fri)
   Start: Dec 1, End: Dec 31
   ```

**Expected Result**:
- ✅ Should only generate Mon/Wed/Fri dates
- ✅ Count should be ~13 occurrences

**Verification**:
```csharp
// Dec 2025 calendar:
// Mon: 1, 8, 15, 22, 29 = 5
// Wed: 3, 10, 17, 24, 31 = 5  
// Fri: 5, 12, 19, 26 = 4
// Total = 14 occurrences
```

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

### **TEST-030: Edge Case - Same Day Multiple Conflicts**

**Objective**: Multiple conflict types on same date

**Prerequisites**:
```sql
-- Set compliance expired
UPDATE caregiver SET certification_expiry = '2025-08-01' WHERE caregiver_id = 1;

-- Add unavailability
INSERT INTO caregiver_unavailability VALUES (1, '2025-12-05', '2025-12-05', 'Sick', true);

-- Set low daily limit
UPDATE caregiver_constraints SET max_daily_hours = 3 WHERE caregiver_id = 1;
```

**Steps**:
1. Create 4-hour schedule on Dec 5

**Expected Result**:
- ✅ Should show ALL conflicts for Dec 5:
  - [CaregiverComplianceExpired]
  - [CaregiverNotAvailable]
  - [ExceedsDailyHourLimit]

**Status**: [ ] Pass [ ] Fail  
**Notes**: _______________________

---

## 📊 **Test Results Summary**

| Test ID | Feature | Status | Issues Found |
|---------|---------|--------|--------------|
| TEST-001 | Create Daily Schedule | [ ] | |
| TEST-002 | Create Weekly Schedule | [ ] | |
| TEST-013 | Time Overlap Detection | [ ] | |
| TEST-014 | Unavailability Detection | [ ] | |
| TEST-015 | Compliance Expiry | [ ] | |
| TEST-016 | Client Preference | [ ] | |
| TEST-017 | Daily Hour Limit | [ ] | |
| TEST-018 | Weekly Hour Limit | [ ] | |
| TEST-025 | Overnight Shifts | [ ] | |
| TEST-005 | Update This Only | [ ] | |
| TEST-006 | Update This And Forward | [ ] | |
| TEST-007 | Update All Occurrences | [ ] | |
| TEST-008 | Update Caregiver | [ ] | |
| TEST-009 | Multi-Pattern Update | [ ] | |
| TEST-010 | Conflict Override | [ ] | |
| TEST-026 | Distance Calculation | [ ] | |
| TEST-027 | View Schedules | [ ] | |
| TEST-011 | Delete Schedule | [ ] | |
| TEST-028 | Daily Recurrence | [ ] | |
| TEST-029 | Weekly Recurrence | [ ] | |
| TEST-030 | Multiple Conflicts | [ ] | |

**Total Tests**: 21  
**Passed**: ___  
**Failed**: ___  
**Blocked**: ___

---

## 🐛 **Bug Report Template**

```
Bug ID: BUG-XXX
Test Case: TEST-XXX
Severity: [Critical/High/Medium/Low]
Description: 
Steps to Reproduce:
Expected Result:
Actual Result:
Screenshots/Logs:
Environment: Windows/PostgreSQL 16/.NET 8
```

---

## ✅ **Sign-Off**

**Tester Name**: _____________  
**Date**: _____________  
**Overall Assessment**: [ ] Ready for Production [ ] Needs Fixes [ ] Major Issues

**Critical Bugs**: ___  
**Recommendations**: ___

---