# 🧪 Tests Directory

This folder contains comprehensive test cases and use case documentation for the Caregiver Schedule Management System.

## 📋 Documentation Files

### [USE_CASES.md](USE_CASES.md)
**Complete functional use cases covering**:
- Insert Schedule operations (UC-001 to UC-003)
- Update Schedule operations (UC-004 to UC-007)
  - ✅ Update This Only (single occurrence)
  - ✅ Update This And Forward (schedule-wide forward updates)
  - ✅ Update All Occurrences
- Delete Schedule operations (UC-008)
- View Schedule operations (UC-009)
- Conflict Detection scenarios (UC-010 to UC-016)
- Edge cases and special scenarios (UC-017 to UC-020)
- Performance use cases (UC-021 to UC-022)

**Total**: 22 use cases with detailed flows and expected outcomes

---

### [TEST_CASES.md](TEST_CASES.md)
**Comprehensive test suite covering**:
- Insert Schedule tests (TEST-001 to TEST-004)
- Update Schedule tests (TEST-005 to TEST-010)
  - **TEST-009**: Critical test for multi-pattern forward updates
- Delete Schedule tests (TEST-011 to TEST-012)
- Conflict Detection tests (TEST-013 to TEST-019)
- Recurrence Pattern tests (TEST-020 to TEST-023)
- Edge Case tests (TEST-024 to TEST-030)
- Integration tests (TEST-031 to TEST-033)

**Total**: 33 test cases with setup, steps, and verification queries

---

## 🎯 Test Priorities

### 🔴 Critical Tests (Must Pass)
1. **TEST-009**: Update This And Forward - Multiple Patterns
   - Tests schedule-wide forward updates
   - Verifies pattern consolidation logic
   - Ensures correct pattern splitting

2. **TEST-005**: Update This Only - Middle of Pattern
   - Tests 3-way pattern splitting
   - Verifies single occurrence isolation

3. **TEST-013 to TEST-019**: All Conflict Detection Tests
   - Time overlap detection
   - Daily/weekly hour limits
   - Compliance and preference violations

4. **TEST-029 to TEST-030**: Conflict Exclusion Logic
   - Ensures updated patterns excluded from conflict checks
   - Tests schedule-wide exclusion for forward updates

---

## 🚀 Quick Start Testing

### Setup Test Environment
```bash
# 1. Create test database
psql -U postgres -f ../sql/create_database.sql

# 2. Apply schema
psql -U postgres -d caregiver_schedule_db -f ../sql/database_schema.sql

# 3. Load test data
psql -U postgres -d caregiver_schedule_db -f ../sql/sample_data_inserts.sql
```

### Run Application Tests
```bash
cd ../RecurrenceProblemSolution
dotnet build
dotnet run
# Follow prompts to execute test scenarios
```

---

## 📊 Test Coverage Matrix

| Feature | Test Count | Coverage |
|---------|------------|----------|
| Insert Operations | 4 | ✅ 100% |
| Update Operations | 6 | ✅ 100% |
| Delete Operations | 2 | ✅ 100% |
| Conflict Detection | 7 | ✅ 100% |
| Recurrence Patterns | 4 | ✅ 100% |
| Edge Cases | 7 | ✅ 100% |
| Integration | 3 | ✅ 100% |

**Total Coverage**: 33 tests across all major features

---

## 🔍 Test Execution Checklist

### Pre-Test Setup
- [ ] Database created and schema applied
- [ ] Test data loaded from `sample_data_inserts.sql`
- [ ] Application configuration verified:
  - `COUNT_OVERNIGHT_ON_CURRENT_DAY = true`
  - `WEEK_START_DAY = Wednesday`
  - `WEEKLY_THRESHOLD_DAYS = 7`

### Core Functionality Tests
- [ ] **Insert Tests** (TEST-001 to TEST-004)
  - [ ] Simple daily schedule insertion
  - [ ] Weekly schedule with multiple days
  - [ ] Conflict detection on insert
  - [ ] Compliance violation detection

### Update Operation Tests (CRITICAL)
- [ ] **Update This Only** (TEST-005 to TEST-007)
  - [ ] Middle occurrence split (3 patterns)
  - [ ] First occurrence split (2 patterns)
  - [ ] Last occurrence split (2 patterns)

- [ ] **Update This And Forward** (TEST-008 to TEST-009)
  - [ ] Single pattern split
  - [ ] **Multiple pattern schedule-wide update** ⚠️ CRITICAL

- [ ] **Update All** (TEST-010)
  - [ ] In-place pattern update

### Conflict Detection Tests
- [ ] **Time Conflicts** (TEST-013 to TEST-014)
  - [ ] Exact time overlap
  - [ ] Partial time overlap
  - [ ] Adjacent shift detection

- [ ] **Hour Limit Tests** (TEST-015 to TEST-016)
  - [ ] Daily hour limit exceeded
  - [ ] Weekly hour limit exceeded

- [ ] **Compliance Tests** (TEST-017 to TEST-019)
  - [ ] Caregiver unavailability
  - [ ] Client preference violation
  - [ ] Multiple conflicts on same date

### Edge Case Tests
- [ ] **Overnight Shifts** (TEST-024)
- [ ] **Week Boundaries** (TEST-025)
- [ ] **Pattern Boundaries** (TEST-026 to TEST-027)
- [ ] **Large Datasets** (TEST-028)
- [ ] **Conflict Exclusion** (TEST-029 to TEST-030)

### Integration Tests
- [ ] **Full Workflow** (TEST-031)
- [ ] **Concurrent Updates** (TEST-032)
- [ ] **Multi-Caregiver** (TEST-033)

---

## 🧪 Test Data Requirements

### Clients
- At least 5 clients with varied locations
- Some clients in caregiver "not preferred" lists

### Caregivers
- At least 5 caregivers with:
  - Different license expiration dates
  - Various max hours per day/week settings
  - Unavailability periods
  - Client preferences configured

### Schedules
- Daily patterns
- Weekly patterns (various day combinations)
- Bi-weekly patterns
- Overnight shifts
- Overlapping schedules for conflict testing

**All test data available in**: `../sql/sample_data_inserts.sql`

---

## 📈 Expected Test Results

### Pass Criteria
- ✅ All insert operations succeed or properly detect conflicts
- ✅ Update operations create correct number of patterns
- ✅ "This Only" creates 3 patterns (or 2 at boundaries)
- ✅ "This And Forward" combines forward patterns into ONE
- ✅ "Update All" updates in-place without splitting
- ✅ All 6 conflict types properly detected
- ✅ Conflict exclusion logic works correctly
- ✅ Database integrity maintained (no orphaned records)

### Performance Benchmarks
- Pattern materialization: < 2 seconds for 1000+ occurrences
- Conflict detection: < 1 second for typical schedules
- Update operations: < 500ms per pattern

---

## 🐛 Known Issues & Workarounds

### File Locking Warning
**Issue**: Build warnings about locked .exe files  
**Workaround**: Close application before running tests

### Unreachable Code Warnings
**Issue**: ConflictDetectionService has unreachable return statements  
**Impact**: Non-critical, doesn't affect functionality

### Large Dataset Performance
**Issue**: 1000+ occurrences may take 1-2 seconds  
**Expected**: System shows warning if > 1000 dates

---

## 🔄 Test Maintenance

### Adding New Tests
1. Document in appropriate section of TEST_CASES.md
2. Assign sequential TEST-XXX number
3. Include setup, steps, expected results, and verification
4. Update test count in this README
5. Add corresponding use case if needed

### Test Documentation Format
```markdown
### TEST-XXX: Test Name
**Objective**: Clear statement of what is being tested

**Preconditions**: 
- Required data setup
- System state

**Test Data**:
- Input values

**Steps**:
1. Action 1
2. Action 2

**Expected Result**:
- Expected outcome

**Verification**:
- SQL queries or assertions

**Status**: 🟢 Pass / 🔴 Fail
```

---

## 📞 Support & Troubleshooting

### Test Failures
1. Check **../docs/DEBUG_GUIDE.md** for debugging tips
2. Verify test data is loaded correctly
3. Ensure application configuration matches test environment
4. Review database logs for constraint violations

### Test Environment Issues
- **Database connection**: Check connection string in appsettings.json
- **Missing data**: Re-run `sample_data_inserts.sql`
- **Schema changes**: Re-apply `database_schema.sql`

---

## 📚 Related Documentation

- **[../docs/ARCHITECTURE.md](../docs/ARCHITECTURE.md)** - System design
- **[../docs/database.md](../docs/database.md)** - Database schema
- **[../docs/DEBUG_GUIDE.md](../docs/DEBUG_GUIDE.md)** - Troubleshooting
- **[../sql/README.md](../sql/README.md)** - SQL scripts documentation

---

## ✅ Test Completion Status

**Last Test Run**: Pending  
**Tests Passed**: 0/33  
**Tests Failed**: 0/33  
**Coverage**: 100% (all features have tests)

**Next Steps**:
1. Execute all critical tests (TEST-009, TEST-005, TEST-013-019)
2. Verify edge case handling (TEST-024-030)
3. Run integration tests (TEST-031-033)
4. Document any failures with reproduction steps
