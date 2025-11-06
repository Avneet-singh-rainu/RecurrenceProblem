# 🔧 Debugging Guide for RecurrenceProblemSolution

## 🚀 Quick Start Debugging

### **1. Set Breakpoints**
Click in the left margin next to line numbers in `Program.cs` to set breakpoints:
- **Line 128**: `Main()` method entry point
- **Line 200**: `DebugTestMethod()` - Test conflict detection logic
- **Line 646**: `DetectConflictsForNewSchedule()` - Core conflict detection
- **Line 715**: `CheckScheduleOverlap()` - Schedule overlap detection
- **Line 853**: `GetCaregiverProfile()` - Caregiver data retrieval

### **2. Start Debugging**
- Press `F5` or click the "Run and Debug" button in VS Code
- Choose "Debug RecurrenceProblemSolution" configuration
- The application will start and stop at your first breakpoint

### **3. Debug Controls**
- **F5**: Continue execution
- **F10**: Step over (next line)
- **F11**: Step into (enter function)
- **Shift+F11**: Step out (exit function)
- **Ctrl+Shift+F5**: Restart debugging
- **Shift+F5**: Stop debugging

### **4. Useful Debug Scenarios**

#### **Scenario A: Test Conflict Detection (No Database Required)**
1. Set breakpoint at line 200 (`DebugTestMethod()`)
2. Start debugging (F5)
3. Choose option `5` (Debug Test)
4. Step through conflict detection logic

#### **Scenario B: Test Schedule Insertion**
1. Set breakpoint at line 280 (`TestInsertScheduleFlow()`)
2. Start debugging (F5)
3. Choose option `1` (Insert) when no database connection
4. Enter test data:
   - Client: "Test Client"
   - Caregiver: "alice" (has expired license)
   - Dates: 2025-11-10 to 2025-11-15
   - Times: 08:00 to 20:00 (12-hour shift)
   - Rule: "2 1 0" (daily)

#### **Scenario C: Pattern Materialization**
1. Set breakpoint at line 1510 (`RecurrenceMaterializer.Materialize()`)
2. Test different recurrence rules:
   - `"1 1"` - Single occurrence
   - `"2 1 0"` - Daily (all days)
   - `"2 1 1"` - Daily (weekdays only)
   - `"3 1 135"` - Weekly (Sun, Tue, Thu)

### **5. Variables to Watch**
Add these to the "Watch" panel:
- `conflicts` - List of detected conflicts
- `occurrences` - Materialized schedule dates
- `caregiverProfile` - Caregiver constraints and limits
- `newSchedule` - New schedule request details

### **6. Debug Console Commands**
Use the Debug Console to evaluate expressions:
```csharp
// Check materialized dates
RecurrenceMaterializer.Materialize(new DateTime(2025,11,1), new DateTime(2025,11,7), "2 1 0")

// Check caregiver profile
GetCaregiverProfile("alice")

// Test time overlap
TimesOverlap(new TimeSpan(8,0,0), new TimeSpan(16,0,0), new TimeSpan(14,0,0), new TimeSpan(22,0,0))
```

### **7. Common Debug Points**

| Feature | Method | Line | Purpose |
|---------|--------|------|---------|
| Main Entry | `Main()` | 128 | Application start |
| Conflict Detection | `DetectConflictsForNewSchedule()` | 646 | Core conflict logic |
| Schedule Overlap | `CheckScheduleOverlap()` | 715 | Time conflict detection |
| Compliance Check | `CheckCaregiverCompliance()` | 767 | License/insurance validation |
| Hour Limits | `CheckHourLimits()` | 795 | Daily/weekly hour validation |
| Pattern Materialization | `RecurrenceMaterializer.Materialize()` | 1510 | Convert rules to dates |

### **8. Error Testing**
Test error scenarios:
- Invalid date formats
- Database connection failures
- Malformed recurrence rules
- Missing caregiver data

### **9. Performance Debugging**
Monitor performance with:
- Stopwatch around conflict detection
- Memory usage during materialization
- Database query execution times

### **10. Live Debugging Tips**
- Use conditional breakpoints for specific dates
- Leverage "Immediate Window" for quick expression evaluation
- Use "Call Stack" to trace execution flow
- Monitor "Locals" panel for variable state changes

## 🎯 Example Debug Session

1. **Set breakpoint** at line 646 (`DetectConflictsForNewSchedule`)
2. **Start debugging** (F5)
3. **Choose option 5** (Debug Test)
4. **Step into** conflict detection methods
5. **Watch variables**: `conflicts`, `occurrenceDate`, `caregiverProfile`
6. **Examine** each conflict type being checked
7. **Continue** to see final conflict list

This will give you a complete view of how the conflict detection pipeline works!