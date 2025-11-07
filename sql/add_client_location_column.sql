-- Add client_location column to schedule_pattern table
-- This will store the client's location as latitude,longitude for distance calculations
-- Format: "latitude,longitude" (e.g., "40.7128,-74.0060" for New York City)
-- Run this script after the main schema is created

-- Add the column to the existing schedule_pattern table
ALTER TABLE schedule_pattern 
ADD COLUMN IF NOT EXISTS client_location VARCHAR(100);

-- Add comment explaining the format
COMMENT ON COLUMN schedule_pattern.client_location IS 'Client location in format "latitude,longitude" for distance calculations';

-- Add index for performance
CREATE INDEX IF NOT EXISTS idx_pattern_client_location ON schedule_pattern(client_location);

-- Update schema definition (for reference - the complete table should look like this):
---- Updated schedule_pattern table with client_location
--CREATE TABLE schedule_pattern (
--    pattern_id SERIAL PRIMARY KEY,
--    schedule_id INTEGER NOT NULL REFERENCES schedule(schedule_id) ON DELETE CASCADE,
--    caregiver_id INTEGER NOT NULL REFERENCES caregiver(caregiver_id) ON DELETE CASCADE,
--    start_date DATE NOT NULL,
--    end_date DATE NOT NULL,
--    start_time TIME NOT NULL,
--    end_time TIME NOT NULL,
--    service_type VARCHAR(100),
--    recurrence_rule VARCHAR(50) NOT NULL,
--    client_location VARCHAR(100), -- NEW: "latitude,longitude" format for distance calculations
--    hourly_rate DECIMAL(10,2), -- Can override caregiver's default rate
--    is_active BOOLEAN DEFAULT TRUE,
--    created_on TIMESTAMP DEFAULT NOW(),
--    modified_on TIMESTAMP DEFAULT NOW(),
--    CONSTRAINT valid_pattern_period CHECK (start_date <= end_date),
--    CONSTRAINT valid_time_period CHECK (start_time < end_time)
--);

-- Verify the column was added
SELECT 
    column_name, 
    data_type, 
    character_maximum_length, 
    is_nullable,
    column_default
FROM information_schema.columns 
WHERE table_name = 'schedule_pattern' 
  AND column_name = 'client_location';
