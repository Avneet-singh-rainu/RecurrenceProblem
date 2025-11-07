-- Add home_location column to caregiver table
-- This will store the caregiver's home location as latitude,longitude for distance calculations
-- Format: "latitude,longitude" (e.g., "40.7128,-74.0060" for New York City)
-- Run this script after the main schema is created

-- Add the column to the existing caregiver table
ALTER TABLE caregiver 
ADD COLUMN IF NOT EXISTS home_location VARCHAR(100);

-- Add comment explaining the format
COMMENT ON COLUMN caregiver.home_location IS 'Caregiver home location in format "latitude,longitude" for distance calculations from home to first shift of the day';

-- Add index for performance
CREATE INDEX IF NOT EXISTS idx_caregiver_home_location ON caregiver(home_location);

-- Update schema definition (for reference - the complete table should look like this):
---- Updated caregiver table with home_location
--CREATE TABLE caregiver (
--    caregiver_id SERIAL PRIMARY KEY,
--    caregiver_name VARCHAR(100) NOT NULL UNIQUE,
--    email VARCHAR(150),
--    phone VARCHAR(20),
--    address TEXT,
--    city VARCHAR(50),
--    state VARCHAR(50),
--    zip_code VARCHAR(10),
--    home_location VARCHAR(100), -- NEW: "latitude,longitude" format for distance calculations
--    skill_level VARCHAR(50), -- 'Beginner', 'Intermediate', 'Advanced', 'Expert'
--    hourly_rate DECIMAL(10,2),
--    hire_date DATE,
--    is_active BOOLEAN DEFAULT TRUE,
--    created_on TIMESTAMP DEFAULT NOW(),
--    modified_on TIMESTAMP DEFAULT NOW()
--);

-- Verify the column was added
SELECT 
    column_name, 
    data_type, 
    character_maximum_length, 
    is_nullable,
    column_default
FROM information_schema.columns 
WHERE table_name = 'caregiver' 
  AND column_name = 'home_location';
