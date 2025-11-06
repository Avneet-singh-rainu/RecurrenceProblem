-- Add max_distance_miles column to caregiver_constraints table
-- This will store the maximum distance (in miles) a caregiver is willing to travel between shifts
-- Run this script after the main schema is created

-- Add the column to the existing caregiver_constraints table
ALTER TABLE caregiver_constraints 
ADD COLUMN IF NOT EXISTS max_distance_miles DECIMAL(10,2);

-- Add comment explaining the column
COMMENT ON COLUMN caregiver_constraints.max_distance_miles IS 'Maximum distance in miles the caregiver is willing to travel between consecutive shifts on the same day';

-- Add check constraint to ensure positive values
ALTER TABLE caregiver_constraints 
ADD CONSTRAINT check_max_distance_positive 
CHECK (max_distance_miles IS NULL OR max_distance_miles >= 0);

-- Update schema definition (for reference - the complete table should look like this):
---- Updated caregiver_constraints table with max_distance_miles
--CREATE TABLE caregiver_constraints (
--    constraint_id SERIAL PRIMARY KEY,
--    caregiver_id INTEGER NOT NULL REFERENCES caregiver(caregiver_id) ON DELETE CASCADE,
--    max_daily_hours INTEGER DEFAULT 16,
--    max_weekly_hours INTEGER DEFAULT 60,
--    max_distance_miles DECIMAL(10,2), -- NEW: Maximum travel distance in miles
--    created_on TIMESTAMP DEFAULT NOW(),
--    modified_on TIMESTAMP DEFAULT NOW(),
--    CONSTRAINT valid_daily_hours CHECK (max_daily_hours > 0 AND max_daily_hours <= 24),
--    CONSTRAINT valid_weekly_hours CHECK (max_weekly_hours > 0 AND max_weekly_hours <= 168),
--    CONSTRAINT check_max_distance_positive CHECK (max_distance_miles IS NULL OR max_distance_miles >= 0)
--);

-- Verify the column was added
SELECT 
    column_name, 
    data_type, 
    numeric_precision,
    numeric_scale,
    is_nullable,
    column_default
FROM information_schema.columns 
WHERE table_name = 'caregiver_constraints' 
  AND column_name = 'max_distance_miles';
