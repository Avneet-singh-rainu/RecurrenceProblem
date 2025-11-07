# 📋 Use Cases - Caregiver Schedule Management System

## Table of Contents
1. [Insert Schedule Use Cases](#insert-schedule-use-cases)
2. [Update Schedule Use Cases](#update-schedule-use-cases)
3. [Delete Schedule Use Cases](#delete-schedule-use-cases)
4. [View Schedule Use Cases](#view-schedule-use-cases)
5. [Conflict Detection Use Cases](#conflict-detection-use-cases)

---

## Insert Schedule Use Cases

### UC-001: Insert Simple Daily Schedule
**Actor**: Scheduler/Admin  
**Preconditions**: Client and Caregiver exist in database  
**Flow**:
1. User selects "Insert" option
2. System prompts for schedule details
3. User enters:
   - Client: "John Doe"
   - Caregiver: "Alice Smith"
   - Start Date: 2025-11-10
   - End Date: 2025-11-20
   - Start Time: 09:00
   - End Time: 17:00
   - Recurrence Rule: "2 1 0" (Daily, every day)
   - Service Type: "Personal Care"
4. System checks for conflicts
5. System displays: "✅ No conflicts detected"
6. System inserts schedule into database
7. System confirms: "✅ Schedule inserted successfully (ID: X)"

**Postconditions**: New schedule created with pattern_id

---

### UC-002: Insert Weekly Schedule with Conflicts
**Actor**: Scheduler/Admin  
**Preconditions**: Caregiver has existing schedule  
**Flow**:
1. User enters schedule details:
   - Caregiver: "Bob Johnson" (already scheduled Mon/Wed/Fri 9-17)
   - New schedule: Mon/Wed 10-18
2. System runs conflict detection
3. System displays conflicts:
   ```
   ⚠️ Found 6 potential conflicts:
   📅 2025-11-10 (Monday):
    🟠 [TIME_OVERLAP] Time overlaps with existing shift (09:00-17:00)
   📅 2025-11-12 (Wednesday):
    🟠 [TIME_OVERLAP] Time overlaps with existing shift (09:00-17:00)
   ...
   ```
4. User chooses: "(1) Ignore conflicts and proceed"
5. System inserts schedule with warning
6. System confirms: "✅ Schedule inserted successfully"
   "⚠️ Note: 6 conflicts were ignored as requested"

**Postconditions**: Schedule inserted despite conflicts

---

### UC-003: Insert Schedule with Compliance Conflict
**Actor**: Scheduler/Admin  
**Preconditions**: Caregiver license expires 2025-11-15  
**Flow**:
1. User creates schedule from 2025-11-10 to 2025-11-25
2. System detects compliance conflict:
   ```
   ⚠️ Found 11 potential conflicts:
   📅 2025-11-15 onwards:
    🔴 [COMPLIANCE_LICENSE] Caregiver License expired on 2025-11-15
   ```
3. User cancels insertion to renew license first

**Postconditions**: Schedule NOT inserted

---

## Update Schedule Use Cases

### UC-004: Update Single Occurrence (This Only)
**Actor**: Scheduler/Admin  
**Preconditions**: Schedule pattern exists for Nov 1-30 (Mon/Wed/Fri)  
**Flow**:
1. User selects "Update" option
2. System displays available patterns
3. User selects Pattern ID: 5
4. System displays pattern details:
   ```
   Pattern ID: 5 | Schedule ID: 2
   Client: John Doe | Caregiver: Alice Smith
   Period: 2025-11-01 to 2025-11-30
   Time: 09:00 - 17:00
   Recurrence: 3 1 135 (Weekly Mon/Wed/Fri)
   ```
5. User enters occurrence date: 2025-11-15 (Friday)
6. User selects: "1. Update This Only"
7. User enters new values:
   - New start time: 10:00
   - New end time: 18:00
   - (Keeps caregiver, service type same)
8. System runs conflict detection on Nov 15 only
9. System shows: "✅ No conflicts detected"
10. System updates database:
    - Deletes Pattern 5
    - Creates 3 new patterns:
      - Pattern A: Nov 1-14 (Mon/Wed/Fri 9-17) [OLD]
      - Pattern B: Nov 15 only (10-18) [NEW]
      - Pattern C: Nov 16-30 (Mon/Wed/Fri 9-17) [OLD]

**Postconditions**: Single occurrence updated, rest unchanged

---

### UC-005: Update This And Forward - Single Pattern
**Actor**: Scheduler/Admin  
**Preconditions**: Schedule pattern exists for Nov 1-30  
**Flow**:
1. User selects Pattern ID: 5 with occurrence date: Nov 15
2. User selects: "2. Update This and Forward"
3. User enters:
   - New caregiver: "Bob Johnson"
   - New recurrence: "2 1 0" (Daily)
4. System runs conflict detection from Nov 15-30
5. System shows: "✅ No conflicts detected"
6. System updates:
   - Deletes Pattern 5
   - Creates 2 patterns:
     - Pattern A: Nov 1-14 (Mon/Wed/Fri, Alice) [OLD]
     - Pattern B: Nov 15-30 (Daily, Bob) [NEW]

**Postconditions**: Forward occurrences updated with new settings

---

### UC-006: Update This And Forward - Multiple Patterns in Schedule
**Actor**: Scheduler/Admin  
**Preconditions**: 
- Schedule has 3 patterns:
  - Pattern A: Nov 1-10 (Mon/Wed/Fri)
  - Pattern B: Nov 11-20 (Tue/Thu) ← User selects this
  - Pattern C: Nov 21-30 (Mon/Wed/Fri)
**Flow**:
1. User selects Pattern B, occurrence date: Nov 15
2. User selects: "2. Update This and Forward"
3. User changes time to 08:00-16:00
4. System detects ALL patterns in same schedule
5. System updates database:
   - Deletes Patterns A, B, C
   - Creates:
     - Pattern A: Nov 1-10 (OLD settings)
     - Pattern B1: Nov 11-14 (OLD settings)
     - **Pattern NEW: Nov 15-30 (NEW settings, COMBINED)**

**Postconditions**: All forward patterns combined into one with new settings

---

### UC-007: Update All Occurrences
**Actor**: Scheduler/Admin  
**Preconditions**: Pattern exists for Nov 1-30  
**Flow**:
1. User selects pattern and occurrence date
2. User selects: "3. Update All Occurrences"
3. User changes:
   - Service Type: "Companion Care"
   - Recurrence: "3 1 1357" (Mon/Wed/Fri/Sun)
4. System runs conflict detection for entire range (Nov 1-30)
5. System updates the pattern in-place (no splitting)

**Postconditions**: Entire pattern updated with new values

---

## Delete Schedule Use Cases

### UC-008: Delete Entire Schedule
**Actor**: Scheduler/Admin  
**Preconditions**: Schedule exists  
**Flow**:
1. User selects "Delete" option
2. System shows available schedules
3. User enters schedule ID
4. System confirms: "Delete all patterns for this schedule? (y/N)"
5. User confirms: "y"
6. System deletes all patterns for that schedule
7. System displays: "✅ Schedule deleted successfully"

**Postconditions**: All patterns for schedule deleted

---

## View Schedule Use Cases

### UC-009: View Caregiver Schedule with Materialization
**Actor**: Scheduler/Admin  
**Preconditions**: Caregiver has active patterns  
**Flow**:
1. User selects "View" option
2. User enters caregiver name: "Alice Smith"
3. System materializes all recurrence patterns
4. System displays:
   ```
   === Materialized Schedules ===
   Total occurrences found: 45
   
   2025-11-01 | John Doe | Alice Smith | Personal Care
   2025-11-03 | John Doe | Alice Smith | Personal Care
   2025-11-04 | Jane Doe | Alice Smith | Companion Care
   ...
   
   ✅ Total Occurrences: 45
   ```

**Postconditions**: All occurrences displayed

---

## Conflict Detection Use Cases

### UC-010: Time Overlap Conflict
**Scenario**: Caregiver double-booked  
**Detection**: System finds existing shift at same time  
**Message**: "Time overlaps with existing shift (09:00-17:00)"

---

### UC-011: Adjacent Time Conflict
**Scenario**: No break between shifts  
**Detection**: New shift 17:00-21:00, existing ends at 17:00  
**Message**: "Shift is adjacent to existing shift (09:00-17:00) with no break"

---

### UC-012: Daily Hour Limit Exceeded
**Scenario**: Caregiver max 12 hours/day, schedule adds 6 hours (total 14)  
**Detection**: CumulativeDailyHours > MaxHoursPerDay  
**Message**: "Daily hours 14.0h exceed limit 12.0h"

---

### UC-013: Weekly Hour Limit Exceeded
**Scenario**: Caregiver max 40 hours/week, new schedule causes 45 hours  
**Detection**: CumulativeWeeklyHours > MaxHoursPerWeek  
**Message**: "Weekly hours 45.0h exceed limit 40.0h (week starting 2025-11-10)"

---

### UC-014: Caregiver Unavailability
**Scenario**: Caregiver on vacation Nov 15-20  
**Detection**: Schedule date falls in unavailability period  
**Message**: "Caregiver unavailable (all day): Vacation"

---

### UC-015: Client Preference Violation
**Scenario**: Caregiver marked "not preferred" for specific client  
**Detection**: notPreferredClients contains client name  
**Message**: "Caregiver has marked client 'John Doe' as not preferred"

---

### UC-016: Multiple Conflicts on Same Date
**Scenario**: Nov 15 has time overlap + daily hour limit + compliance issue  
**Display**:
```
📅 2025-11-15 (Friday):
 🔴 [COMPLIANCE_LICENSE] Caregiver License expired on 2025-11-15
 🟠 [TIME_OVERLAP] Time overlaps with existing shift (09:00-17:00)
 🟠 [DAILY_HOUR_LIMIT] Daily hours 14.0h exceed limit 12.0h
```

---

## Edge Cases & Special Scenarios

### UC-017: Overnight Shift Handling
**Scenario**: Shift from 22:00 to 06:00 (next day)  
**Behavior**: 
- With `COUNT_OVERNIGHT_ON_CURRENT_DAY = true`: All 8 hours counted on start date
- Conflict detection checks time overlap across midnight

---

### UC-018: Week Boundary Transition
**Scenario**: Weekly hours calculated Wed-Tue, schedule spans multiple weeks  
**Behavior**: System tracks cumulative hours per week starting Wednesday

---

### UC-019: Update Pattern That No Longer Covers Occurrence Date
**Scenario**: User selects Nov 15, but pattern only runs until Nov 10  
**Behavior**: System keeps pattern unchanged (doesn't cover selected date)

---

### UC-020: Conflict Resolution Workflow
**Scenario**: User encounters conflicts during insert  
**Options**:
1. Cancel and fix conflicts first (renew license, adjust times)
2. Proceed anyway (documented acknowledgment of conflicts)
3. Modify schedule parameters and retry

---

## Performance Use Cases

### UC-021: Large Pattern Materialization
**Scenario**: Pattern with 1000+ occurrences over 5 years  
**Behavior**: 
- System shows warning if > 1000 dates
- Performance metrics displayed
- Conflict detection optimized with single-pass algorithm

---

### UC-022: Multiple Concurrent Updates
**Scenario**: Two schedulers updating different patterns simultaneously  
**Behavior**: 
- Transactions ensure atomic operations
- Rollback on conflict
- Database integrity maintained

---

## Summary

**Total Use Cases**: 22  
**Coverage**:
- ✅ CRUD Operations (Insert, Update, Delete, View)
- ✅ All 3 Update Modes (This Only, This And Forward, Update All)
- ✅ All 6 Conflict Types
- ✅ Edge Cases (Overnight, Week Boundaries, Large Datasets)
- ✅ Multi-Pattern Schedule Updates
- ✅ Performance Scenarios
