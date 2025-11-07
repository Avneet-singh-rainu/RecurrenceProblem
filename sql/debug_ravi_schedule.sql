-- Debug query to check ravi's actual schedule data
-- Run this in your PostgreSQL database

SELECT 
    sp.pattern_id,
    sp.schedule_id,
    c.client_name,
    cg.caregiver_name,
    sp.start_date,
    sp.end_date,
    sp.recurrence_rule,
    -- Calculate the date range
    (sp.end_date - sp.start_date) as days_span,
    -- Extract rule parts
    split_part(sp.recurrence_rule, ' ', 1) as rule_type,
    split_part(sp.recurrence_rule, ' ', 2) as rule_interval,
    split_part(sp.recurrence_rule, ' ', 3) as rule_mode
FROM schedule_pattern sp
JOIN schedule s ON sp.schedule_id = s.schedule_id
JOIN client c ON s.client_id = c.client_id
JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
WHERE cg.caregiver_name = 'ravi'
ORDER BY sp.start_date;

-- Also check if there are any other patterns for ravi
SELECT COUNT(*) as total_patterns_for_ravi
FROM schedule_pattern sp
JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
WHERE cg.caregiver_name = 'ravi';