-- =====================================================================
-- PostgreSQL Function: Materialize Schedules with Exclusions
-- =====================================================================
-- This function materializes recurrence patterns into individual
-- occurrences and filters out excluded dates (deleted + completed).
-- Returns a table of materialized occurrences ready for conflict checking.
-- =====================================================================

-- Drop existing function if it exists
DROP FUNCTION IF EXISTS materialize_schedules(DATE, DATE, INTEGER);

-- Create function to materialize schedule occurrences
CREATE OR REPLACE FUNCTION materialize_schedules(
    p_start_date DATE,
    p_end_date DATE,
    p_exclude_schedule_id INTEGER DEFAULT NULL
)
RETURNS TABLE (
    schedule_id INTEGER,
    pattern_id INTEGER,
    caregiver_id INTEGER,
    caregiver_name VARCHAR,
    occurrence_date DATE,
    start_time TIME,
    end_time TIME,
    duration_hours DECIMAL(5,2),
    service_type VARCHAR,
    recurrence_rule VARCHAR
) AS $$
BEGIN
    RETURN QUERY
    WITH 
    -- Step 1: Get active patterns
    active_patterns AS (
        SELECT 
            sp.pattern_id,
            sp.schedule_id,
            sp.caregiver_id,
            cg.caregiver_name,
            sp.start_date,
            sp.end_date,
            sp.start_time,
            sp.end_time,
            EXTRACT(EPOCH FROM (sp.end_time - sp.start_time)) / 3600 AS duration_hours,
            sp.service_type,
            sp.recurrence_rule
        FROM schedule_pattern sp
        JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
        JOIN schedule s ON sp.schedule_id = s.schedule_id
        WHERE sp.is_active = true
          AND s.is_active = true
          AND sp.end_date >= p_start_date
          AND sp.start_date <= p_end_date
          AND (p_exclude_schedule_id IS NULL OR sp.schedule_id != p_exclude_schedule_id)
    ),
    
    -- Step 2: Get all exclusions (deleted occurrences)
    deleted_occurrences AS (
        SELECT schedule_id, occurrence_date
        FROM schedule_exceptions
        WHERE is_active = true
          AND occurrence_date BETWEEN p_start_date AND p_end_date
    ),
    
    -- Step 3: Get completed shifts
    completed_shifts AS (
        SELECT schedule_id, shift_date AS occurrence_date
        FROM shift_execution
        WHERE status IN ('completed', 'approved')
          AND shift_date BETWEEN p_start_date AND p_end_date
    ),
    
    -- Step 4: Combine all exclusions
    all_exclusions AS (
        SELECT schedule_id, occurrence_date FROM deleted_occurrences
        UNION
        SELECT schedule_id, occurrence_date FROM completed_shifts
    ),
    
    -- Step 5: Generate date series for each pattern and materialize
    materialized_occurrences AS (
        SELECT 
            ap.schedule_id,
            ap.pattern_id,
            ap.caregiver_id,
            ap.caregiver_name,
            d.occurrence_date,
            ap.start_time,
            ap.end_time,
            ap.duration_hours,
            ap.service_type,
            ap.recurrence_rule
        FROM active_patterns ap
        CROSS JOIN LATERAL (
            -- Generate all dates between pattern start and end
            SELECT generate_series(
                GREATEST(ap.start_date, p_start_date),
                LEAST(ap.end_date, p_end_date),
                '1 day'::INTERVAL
            )::DATE AS occurrence_date
        ) d
        WHERE 
            -- Filter based on recurrence rule
            CASE 
                -- Daily pattern (2 1 0)
                WHEN ap.recurrence_rule LIKE '2 1 0%' THEN TRUE
                
                -- Weekly pattern (2 7 0 followed by day numbers)
                WHEN ap.recurrence_rule LIKE '2 7 0%' THEN 
                    -- Extract day of week (0=Sunday, 6=Saturday) and check if it's in the rule
                    POSITION(EXTRACT(DOW FROM d.occurrence_date)::TEXT IN ap.recurrence_rule) > 0
                
                -- Bi-weekly pattern (2 14 0 followed by day numbers)
                WHEN ap.recurrence_rule LIKE '2 14 0%' THEN
                    -- Check if day is in rule AND weeks difference is even
                    POSITION(EXTRACT(DOW FROM d.occurrence_date)::TEXT IN ap.recurrence_rule) > 0
                    AND MOD(FLOOR(EXTRACT(EPOCH FROM (d.occurrence_date - ap.start_date)) / (7 * 86400))::INTEGER, 2) = 0
                
                -- Monthly pattern (3 1 0 followed by day number)
                WHEN ap.recurrence_rule LIKE '3 1 0%' THEN
                    -- Extract day of month from rule and compare
                    EXTRACT(DAY FROM d.occurrence_date) = SPLIT_PART(ap.recurrence_rule, ' ', 4)::INTEGER
                
                -- Default: include all dates (for unknown patterns)
                ELSE TRUE
            END
    )
    
    -- Step 6: Filter out exclusions and return
    SELECT 
        mo.schedule_id,
        mo.pattern_id,
        mo.caregiver_id,
        mo.caregiver_name,
        mo.occurrence_date,
        mo.start_time,
        mo.end_time,
        mo.duration_hours::DECIMAL(5,2),
        mo.service_type,
        mo.recurrence_rule
    FROM materialized_occurrences mo
    LEFT JOIN all_exclusions ex 
        ON mo.schedule_id = ex.schedule_id 
        AND mo.occurrence_date = ex.occurrence_date
    WHERE ex.occurrence_date IS NULL  -- Exclude rows where exclusion exists
    ORDER BY mo.occurrence_date, mo.start_time;
    
END;
$$ LANGUAGE plpgsql;

-- =====================================================================
-- Example Usage:
-- =====================================================================
-- Get all materialized occurrences for January 2025
-- SELECT * FROM materialize_schedules('2025-01-01', '2025-01-31', NULL);

-- Get materialized occurrences excluding schedule ID 10
-- SELECT * FROM materialize_schedules('2025-01-01', '2025-01-31', 10);

-- Count occurrences per caregiver
-- SELECT caregiver_name, COUNT(*) as shift_count, SUM(duration_hours) as total_hours
-- FROM materialize_schedules('2025-01-01', '2025-01-31', NULL)
-- GROUP BY caregiver_name
-- ORDER BY total_hours DESC;

-- =====================================================================
-- Performance Notes:
-- =====================================================================
-- 1. Uses CTEs for clarity and maintainability
-- 2. CROSS JOIN LATERAL for efficient date series generation per pattern
-- 3. Filters applied at database level (recurrence rules, exclusions)
-- 4. Indexes recommended on:
--    - schedule_pattern (is_active, start_date, end_date)
--    - schedule_exceptions (schedule_id, occurrence_date)
--    - shift_execution (schedule_id, shift_date, status)
-- =====================================================================

-- Grant execute permission to application user
-- GRANT EXECUTE ON FUNCTION materialize_schedules(DATE, DATE, INTEGER) TO your_app_user;
