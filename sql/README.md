# 🗄️ SQL Scripts Directory

This folder contains all SQL scripts for database setup, migrations, and testing.

## 📋 Script Categories

### Core Database Setup
- **[create_database.sql](create_database.sql)** - Creates the main database
- **[database_schema.sql](database_schema.sql)** - Complete schema with all tables, constraints, and indexes
- **[sample_data_inserts.sql](sample_data_inserts.sql)** - Test data for development and testing

### Schema Migrations
- **[add_client_location_column.sql](add_client_location_column.sql)** - Adds location column to client table
- **[add_home_location_column.sql](add_home_location_column.sql)** - Adds home location to caregiver table
- **[add_max_distance_miles_column.sql](add_max_distance_miles_column.sql)** - Adds max distance preference

### Utility Scripts
- **[materialize_schedules.sql](materialize_schedules.sql)** - SQL function to materialize recurring schedules
- **[debug_ravi_schedule.sql](debug_ravi_schedule.sql)** - Debug script for specific schedule analysis
- **[fix_ravi_schedule.sql](fix_ravi_schedule.sql)** - Fix script for data corrections

---

## 🚀 Quick Setup

### Initial Database Setup
```bash
# 1. Create database
psql -U postgres -f create_database.sql

# 2. Create schema
psql -U postgres -d caregiver_schedule_db -f database_schema.sql

# 3. Insert sample data (optional)
psql -U postgres -d caregiver_schedule_db -f sample_data_inserts.sql
```

### Apply Migrations
```bash
# Run migrations in order
psql -U postgres -d caregiver_schedule_db -f add_client_location_column.sql
psql -U postgres -d caregiver_schedule_db -f add_home_location_column.sql
psql -U postgres -d caregiver_schedule_db -f add_max_distance_miles_column.sql
```

---

## 📊 Database Schema Overview

### Core Tables
1. **client** - Client information and location
2. **caregiver** - Caregiver profiles, licenses, preferences
3. **schedule** - Master schedule records
4. **schedule_pattern** - Recurrence patterns for schedules
5. **caregiver_unavailability** - Caregiver time-off and restrictions

### Key Relationships
```
schedule (1) ──< (N) schedule_pattern
client (1) ──< (N) schedule
caregiver (1) ──< (N) schedule
caregiver (1) ──< (N) caregiver_unavailability
```

---

## 🔧 Schema Details

### schedule_pattern Table
**Purpose**: Stores recurring schedule patterns

**Key Columns**:
- `pattern_id` (PK) - Unique pattern identifier
- `schedule_id` (FK) - Parent schedule reference
- `start_date`, `end_date` - Pattern date range
- `start_time`, `end_time` - Shift times
- `recurrence_rule` - Format: `type interval days_of_week`
  - Type: 2=Daily, 3=Weekly
  - Example: `"3 1 135"` = Weekly, every week, Mon/Wed/Fri

### Recurrence Rule Format
```
"2 1 0"      → Daily, every day
"3 1 135"    → Weekly, Mon/Wed/Fri
"3 2 246"    → Bi-weekly, Tue/Thu/Sat
```

---

## 🧪 Testing Scripts

### Sample Data
`sample_data_inserts.sql` includes:
- 5 clients with various locations
- 5 caregivers with different skills and preferences
- Multiple schedule patterns covering:
  - Daily schedules
  - Weekly schedules (various day combinations)
  - Bi-weekly schedules
  - Overnight shifts
  - Overlapping schedules (for conflict testing)

### Debug Scripts
- **debug_ravi_schedule.sql** - Query schedule details and conflicts
- **fix_ravi_schedule.sql** - Correct data inconsistencies

---

## 📝 Migration Guidelines

### Creating New Migrations
1. Name format: `add_<feature>_<table>.sql` or `modify_<table>_<change>.sql`
2. Include rollback script in comments
3. Test on development database first
4. Document in this README

### Migration Template
```sql
-- Migration: <Description>
-- Date: YYYY-MM-DD
-- Author: <Name>

-- Apply changes
ALTER TABLE <table_name> ADD COLUMN <column_name> <type>;

-- Rollback (commented)
-- ALTER TABLE <table_name> DROP COLUMN <column_name>;
```

---

## 🔍 Useful Queries

### View All Patterns for a Schedule
```sql
SELECT * FROM schedule_pattern 
WHERE schedule_id = <id> 
ORDER BY start_date;
```

### Find Overlapping Schedules
```sql
SELECT s1.*, s2.* 
FROM schedule_pattern s1
JOIN schedule_pattern s2 ON s1.caregiver_id = s2.caregiver_id
WHERE s1.pattern_id < s2.pattern_id
AND s1.start_date <= s2.end_date
AND s1.end_date >= s2.start_date
AND (s1.start_time, s1.end_time) OVERLAPS (s2.start_time, s2.end_time);
```

### Count Schedules by Caregiver
```sql
SELECT c.first_name, c.last_name, COUNT(sp.pattern_id) as pattern_count
FROM caregiver c
LEFT JOIN schedule s ON c.caregiver_id = s.caregiver_id
LEFT JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
GROUP BY c.caregiver_id, c.first_name, c.last_name
ORDER BY pattern_count DESC;
```

---

## 🛡️ Database Constraints

### Foreign Keys
- `schedule.client_id` → `client.client_id`
- `schedule.caregiver_id` → `caregiver.caregiver_id`
- `schedule_pattern.schedule_id` → `schedule.schedule_id`

### Check Constraints
- `end_date >= start_date`
- `end_time > start_time` (handles overnight in application logic)
- `max_hours_per_day > 0`
- `max_hours_per_week > 0`

### Indexes
- Primary keys on all tables
- Foreign key indexes for join performance
- Composite index on `(schedule_id, start_date)` for pattern queries

---

## 📦 Backup & Restore

### Create Backup
```bash
pg_dump -U postgres -d caregiver_schedule_db -F c -f backup_$(date +%Y%m%d).dump
```

### Restore Backup
```bash
pg_restore -U postgres -d caregiver_schedule_db -F c backup_20250101.dump
```

---

## 🔄 Version History

| Version | Date | Changes |
|---------|------|---------|
| 1.0 | 2024-11 | Initial schema with schedule table |
| 1.5 | 2024-12 | Added schedule_pattern for recurrence support |
| 2.0 | 2025-01 | Pattern-based updates, added location columns |

---

## 📞 Support

For database issues:
- Check **../docs/README_DATABASE_SETUP.md** for setup instructions
- Review **../docs/database.md** for schema documentation
- Consult **../docs/DEBUG_GUIDE.md** for troubleshooting

---

## ⚠️ Important Notes

- **Hard Deletes**: Pattern updates use `DELETE` not soft deletes
- **Transactions**: All update operations are wrapped in transactions
- **Cascading**: No cascading deletes - must delete patterns before schedules
- **Time Zones**: All times stored in local time (no UTC conversion)
