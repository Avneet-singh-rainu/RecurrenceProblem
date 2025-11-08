-- Healthcare Scheduling System Database Schema
-- Setup script for Test database with proper normalized structure

-- Drop existing tables if they exist (for clean rebuild)
DROP TABLE IF EXISTS caregiver_unavailability CASCADE;
DROP TABLE IF EXISTS caregiver_constraints CASCADE;
DROP TABLE IF EXISTS client_authorization CASCADE;
DROP TABLE IF EXISTS schedule_pattern CASCADE;
DROP TABLE IF EXISTS schedule CASCADE;
DROP TABLE IF EXISTS m_caregiver_compliance CASCADE;
DROP TABLE IF EXISTS m_caregiver_availability CASCADE;
DROP TABLE IF EXISTS caregiver_client_preferences CASCADE;
DROP TABLE IF EXISTS caregiver CASCADE;
DROP TABLE IF EXISTS client CASCADE;

-- Core entity tables
CREATE TABLE client (
    client_id SERIAL PRIMARY KEY,
    client_name VARCHAR(100) NOT NULL UNIQUE,
    email VARCHAR(150),
    phone VARCHAR(20),
    address TEXT,
    city VARCHAR(50),
    state VARCHAR(50),
    zip_code VARCHAR(10),
    emergency_contact VARCHAR(100),
    emergency_phone VARCHAR(20),
    medical_notes TEXT,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW()
);

CREATE TABLE caregiver (
    caregiver_id SERIAL PRIMARY KEY,
    caregiver_name VARCHAR(100) NOT NULL UNIQUE,
    email VARCHAR(150),
    phone VARCHAR(20),
    address TEXT,
    city VARCHAR(50),
    state VARCHAR(50),
    zip_code VARCHAR(10),
    skill_level VARCHAR(50), -- 'Beginner', 'Intermediate', 'Advanced', 'Expert'
    hourly_rate DECIMAL(10,2),
    hire_date DATE,
    is_active BOOLEAN DEFAULT TRUE,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW()
);

-- Caregiver constraints and limits
CREATE TABLE caregiver_constraints (
    constraint_id SERIAL PRIMARY KEY,
    caregiver_id INTEGER NOT NULL REFERENCES caregiver(caregiver_id) ON DELETE CASCADE,
    max_daily_hours INTEGER DEFAULT 16,
    max_weekly_hours INTEGER DEFAULT 60,
    license_number VARCHAR(50),
    license_expiry DATE,
    insurance_number VARCHAR(50),
    insurance_expiry DATE,
    certification_type VARCHAR(100),
    certification_expiry DATE,
    is_active BOOLEAN DEFAULT TRUE,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW()
);

-- Caregiver unavailability periods
CREATE TABLE caregiver_unavailability (
    unavailability_id SERIAL PRIMARY KEY,
    caregiver_id INTEGER NOT NULL REFERENCES caregiver(caregiver_id) ON DELETE CASCADE,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    start_time TIME, -- NULL means all day
    end_time TIME,   -- NULL means all day
    reason VARCHAR(200),
    is_approved BOOLEAN DEFAULT FALSE,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW(),
    CONSTRAINT valid_date_range CHECK (start_date <= end_date),
    CONSTRAINT valid_time_range CHECK (start_time IS NULL OR end_time IS NULL OR start_time <= end_time)
);

-- Client authorization and hour limits
CREATE TABLE client_authorization (
    authorization_id SERIAL PRIMARY KEY,
    client_id INTEGER NOT NULL REFERENCES client(client_id) ON DELETE CASCADE,
    authorization_start DATE NOT NULL,
    authorization_end DATE NOT NULL,
    max_weekly_hours INTEGER DEFAULT 40,
    max_daily_hours INTEGER DEFAULT 8,
    total_authorized_hours INTEGER,
    service_type VARCHAR(100),
    insurance_provider VARCHAR(100),
    authorization_number VARCHAR(50),
    is_active BOOLEAN DEFAULT TRUE,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW(),
    CONSTRAINT valid_auth_period CHECK (authorization_start <= authorization_end)
);

-- Caregiver-Client preferences (which caregivers prefer/avoid which clients)
CREATE TABLE caregiver_client_preferences (
    preference_id SERIAL PRIMARY KEY,
    caregiver_id INTEGER NOT NULL REFERENCES caregiver(caregiver_id) ON DELETE CASCADE,
    client_id INTEGER NOT NULL REFERENCES client(client_id) ON DELETE CASCADE,
    preference_type VARCHAR(20) CHECK (preference_type IN ('PREFERRED', 'NOT_PREFERRED', 'NEUTRAL')),
    reason TEXT,
    created_on TIMESTAMP DEFAULT NOW(),
    UNIQUE(caregiver_id, client_id)
);

-- Updated schedule table to use client_id
CREATE TABLE schedule (
    schedule_id SERIAL PRIMARY KEY,
    client_id INTEGER NOT NULL REFERENCES client(client_id) ON DELETE CASCADE,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    recurrence_rule VARCHAR(50) NOT NULL,
    is_active BOOLEAN DEFAULT TRUE,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW(),
    CONSTRAINT valid_schedule_period CHECK (start_date <= end_date)
);

-- Updated schedule_pattern table to use caregiver_id
CREATE TABLE schedule_pattern (
    pattern_id SERIAL PRIMARY KEY,
    schedule_id INTEGER NOT NULL REFERENCES schedule(schedule_id) ON DELETE CASCADE,
    caregiver_id INTEGER NOT NULL REFERENCES caregiver(caregiver_id) ON DELETE CASCADE,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    start_time TIME NOT NULL,
    end_time TIME NOT NULL,
    service_type VARCHAR(100),
    recurrence_rule VARCHAR(50) NOT NULL,
    hourly_rate DECIMAL(10,2), -- Can override caregiver's default rate
    is_active BOOLEAN DEFAULT TRUE,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW(),
    CONSTRAINT valid_pattern_period CHECK (start_date <= end_date),
    CONSTRAINT valid_time_period CHECK (start_time < end_time)
);

-- Caregiver availability (days of week, time ranges)
CREATE TABLE m_caregiver_availability (
    availability_id SERIAL PRIMARY KEY,
    caregiver_id INTEGER NOT NULL REFERENCES caregiver(caregiver_id) ON DELETE CASCADE,
    day_of_week INTEGER CHECK (day_of_week >= 0 AND day_of_week <= 6), -- 0=Sunday, 6=Saturday
    start_time TIME NOT NULL,
    end_time TIME NOT NULL,
    is_available BOOLEAN DEFAULT TRUE,
    effective_date DATE DEFAULT CURRENT_DATE,
    created_on TIMESTAMP DEFAULT NOW(),
    CONSTRAINT valid_availability_time CHECK (start_time < end_time),
    UNIQUE(caregiver_id, day_of_week, start_time, end_time)
);

-- Caregiver compliance tracking
CREATE TABLE m_caregiver_compliance (
    compliance_id SERIAL PRIMARY KEY,
    caregiver_id INTEGER NOT NULL REFERENCES caregiver(caregiver_id) ON DELETE CASCADE,
    compliance_type VARCHAR(50) NOT NULL, -- 'LICENSE', 'INSURANCE', 'CERTIFICATION', 'BACKGROUND_CHECK'
    status VARCHAR(20) DEFAULT 'VALID' CHECK (status IN ('VALID', 'EXPIRED', 'EXPIRING_SOON', 'PENDING')),
    issue_date DATE,
    expiry_date DATE,
    document_number VARCHAR(100),
    issuing_authority VARCHAR(100),
    notes TEXT,
    is_active BOOLEAN DEFAULT TRUE,
    created_on TIMESTAMP DEFAULT NOW(),
    modified_on TIMESTAMP DEFAULT NOW()
);

-- Indexes for performance
CREATE INDEX idx_schedule_client ON schedule(client_id);
CREATE INDEX idx_schedule_dates ON schedule(start_date, end_date);
CREATE INDEX idx_pattern_schedule ON schedule_pattern(schedule_id);
CREATE INDEX idx_pattern_caregiver ON schedule_pattern(caregiver_id);
CREATE INDEX idx_pattern_dates ON schedule_pattern(start_date, end_date);
CREATE INDEX idx_unavailability_caregiver ON caregiver_unavailability(caregiver_id);
CREATE INDEX idx_unavailability_dates ON caregiver_unavailability(start_date, end_date);
CREATE INDEX idx_constraints_caregiver ON caregiver_constraints(caregiver_id);
CREATE INDEX idx_authorization_client ON client_authorization(client_id);
CREATE INDEX idx_authorization_dates ON client_authorization(authorization_start, authorization_end);
CREATE INDEX idx_availability_caregiver ON m_caregiver_availability(caregiver_id);
CREATE INDEX idx_compliance_caregiver ON m_caregiver_compliance(caregiver_id);

-- Views for common queries
CREATE OR REPLACE VIEW v_active_schedules AS
SELECT 
    s.schedule_id,
    c.client_name,
    cg.caregiver_name,
    s.start_date,
    s.end_date,
    sp.start_time,
    sp.end_time,
    sp.service_type,
    s.recurrence_rule
FROM schedule s
JOIN client c ON s.client_id = c.client_id
JOIN schedule_pattern sp ON s.schedule_id = sp.schedule_id
JOIN caregiver cg ON sp.caregiver_id = cg.caregiver_id
WHERE s.is_active = TRUE AND sp.is_active = TRUE;

CREATE OR REPLACE VIEW v_caregiver_profile AS
SELECT 
    cg.caregiver_id,
    cg.caregiver_name,
    cg.email,
    cg.skill_level,
    cg.hourly_rate,
    cc.max_daily_hours,
    cc.max_weekly_hours,
    cc.license_expiry,
    cc.insurance_expiry,
    cc.certification_expiry
FROM caregiver cg
LEFT JOIN caregiver_constraints cc ON cg.caregiver_id = cc.caregiver_id AND cc.is_active = TRUE
WHERE cg.is_active = TRUE;

-- Success message
SELECT 'Test database schema created successfully!' as status;
