# Recurrence Rule Update Feature

## Overview
The application now supports changing recurrence rules during schedule updates, providing complete flexibility for schedule modifications.

## Update Types and Recurrence Rule Changes

### 1. Update This Only
- **Recurrence Rule**: Changes are **ignored** (always creates single occurrence)
- **Behavior**: Creates a single occurrence pattern for the specific date
- **Use Case**: One-time schedule adjustments without affecting pattern

### 2. Update This and Forward  
- **Recurrence Rule**: Changes **apply** to forward occurrences
- **Behavior**: Original pattern before date + new pattern from date forward
- **Use Case**: Change ongoing schedule pattern starting from specific date

### 3. Update All Occurrences
- **Recurrence Rule**: Changes **apply** to entire schedule
- **Behavior**: Updates the entire schedule with new pattern
- **Use Case**: Completely change the schedule pattern

## Recurrence Rule Format

```
Format: "interval frequency days"

interval:  1 = daily, 2 = weekly, 3 = monthly
frequency: 1 = every, 2 = every other, 3 = every third, etc.
days:      for weekly patterns - 1234567 (Mon-Sun)
           for daily patterns - 0
```

### Examples:

- **`2 1 135`** = Weekly every Monday, Wednesday, Friday
- **`2 2 24`** = Every other week on Tuesday, Thursday  
- **`1 1 0`** = Every day
- **`3 1 1`** = Monthly on the 1st
- **`2 1 6`** = Weekly every Friday

## User Interface Flow

```
Enter new recurrence rule (e.g., '3 1 135') or press Enter to keep current:
  Format: 'interval frequency days' where:
    interval: 1=daily, 2=weekly, 3=monthly
    frequency: how often (1=every, 2=every other, etc.)
    days: for weekly - 1234567 (Mon-Sun), for daily - 0
Your choice: 2 1 246
```

## Update Type Explanations

### Clear User Guidance:
```
Select update type:
1. Update This Only (splits into 3 patterns, recurrence rule changes ignored)
2. Update This and Forward (splits into 2 patterns, applies new recurrence rule) 
3. Update All Occurrences (applies new recurrence rule to entire schedule)
```

## Example Scenarios

### Scenario 1: Change Weekly to Daily (This and Forward)
**Original**: Weekly Mon-Wed-Fri (`2 1 135`)  
**Change**: Daily starting next week (`1 1 0`)  
**Result**: 
- Pattern 1: Original weekly until change date
- Pattern 2: Daily from change date forward

### Scenario 2: Change to Monthly (All Occurrences)  
**Original**: Weekly Mon-Wed-Fri (`2 1 135`)  
**Change**: Monthly 1st and 15th (`3 1 115`)  
**Result**: Entire schedule becomes monthly pattern

### Scenario 3: One-time Change (This Only)
**Original**: Weekly Mon-Wed-Fri (`2 1 135`)  
**Input**: User enters `1 1 0` (daily)  
**Result**: 
- Single occurrence on selected date (ignores daily input)
- Original weekly pattern continues before and after

## Implementation Benefits

1. **Flexible Scheduling**: Complete control over pattern changes
2. **Clear Intentions**: Different update types for different needs  
3. **Data Integrity**: Proper pattern splitting maintains schedule history
4. **User Guidance**: Built-in format help and examples
5. **Conflict Detection**: Full conflict checking for new patterns

## Technical Implementation

- **Database**: Uses `schedule_pattern.recurrence_rule` field
- **Validation**: Patterns validated during materialization
- **Conflicts**: New patterns checked against caregiver availability
- **History**: Original patterns preserved in pattern splits

This feature provides healthcare schedulers with complete flexibility to adapt to changing care requirements while maintaining data integrity and conflict detection.