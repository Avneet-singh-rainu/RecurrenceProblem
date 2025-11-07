-- Sample Data Insert Queries for Healthcare Scheduling System
-- These replace the hard-coded demo data in the application

-- Insert sample clients
INSERT INTO client (client_name, email, phone, city, state, emergency_contact, emergency_phone, medical_notes) VALUES
('John Smith', 'john.smith@email.com', '555-0101', 'Seattle', 'WA', 'Jane Smith', '555-0102', 'Diabetes management required'),
('Mary Johnson', 'mary.johnson@email.com', '555-0201', 'Portland', 'OR', 'Bob Johnson', '555-0202', 'Mobility assistance needed'),
('Test Client', 'test.client@email.com', '555-0301', 'Tacoma', 'WA', 'Emergency Contact', '555-0302', 'Test client for development'),
('difficult_client', 'difficult@email.com', '555-0401', 'Vancouver', 'WA', 'Family Member', '555-0402', 'Requires specialized care');

-- Insert sample caregivers
INSERT INTO caregiver (caregiver_name, email, phone, city, state, skill_level, hourly_rate, hire_date) VALUES
('ravi', 'ravi@caregivers.com', '555-1001', 'Seattle', 'WA', 'Intermediate', 25.50, '2023-01-15'),
('alice', 'alice@caregivers.com', '555-1002', 'Portland', 'OR', 'Advanced', 28.75, '2022-06-10'),
('michael', 'michael@caregivers.com', '555-1003', 'Tacoma', 'WA', 'Expert', 32.00, '2021-03-20'),
('sarah', 'sarah@caregivers.com', '555-1004', 'Vancouver', 'WA', 'Beginner', 22.00, '2024-02-01');

-- Insert caregiver constraints
INSERT INTO caregiver_constraints (caregiver_id, max_daily_hours, max_weekly_hours, license_number, license_expiry, insurance_number, insurance_expiry, certification_type, certification_expiry) VALUES
(1, 12, 50, 'LIC-001-RAVI', '2025-12-31', 'INS-001-RAVI', '2026-06-30', 'CNA Certification', '2025-08-15'),
(2, 10, 40, 'LIC-002-ALICE', '2025-11-05', 'INS-002-ALICE', '2026-03-15', 'LPN License', '2024-10-30'), -- Expired license and certification!
(3, 16, 60, 'LIC-003-MICHAEL', '2026-12-31', 'INS-003-MICHAEL', '2026-12-31', 'RN License', '2026-05-20'),
(4, 8, 40, 'LIC-004-SARAH', '2026-12-31', 'INS-004-SARAH', '2026-12-31', 'HHA Certificate', '2025-12-15');

-- Insert caregiver unavailability periods
INSERT INTO caregiver_unavailability (caregiver_id, start_date, end_date, start_time, end_time, reason, is_approved) VALUES
(1, '2025-11-15', '2025-11-17', NULL, NULL, 'Personal leave', TRUE),
(1, '2025-12-24', '2025-12-26', NULL, NULL, 'Holiday break', TRUE),
(2, '2025-11-20', '2025-11-22', '09:00', '17:00', 'Training seminar', TRUE),
(3, '2025-11-10', '2025-11-10', '14:00', '18:00', 'Medical appointment', TRUE),
(4, '2025-11-25', '2025-11-29', NULL, NULL, 'Thanksgiving week off', TRUE);

-- Insert client authorizations
INSERT INTO client_authorization (client_id, authorization_start, authorization_end, max_weekly_hours, max_daily_hours, total_authorized_hours, service_type, insurance_provider, authorization_number) VALUES
(1, '2025-01-01', '2025-12-31', 40, 8, 2000, 'Personal Care', 'Medicare', 'AUTH-2025-001'),
(2, '2025-01-01', '2025-12-31', 35, 10, 1800, 'Physical Therapy Support', 'Medicaid', 'AUTH-2025-002'),
(3, '2025-01-01', '2025-12-31', 20, 6, 1000, 'Companionship', 'Private Pay', 'AUTH-2025-003'),
(4, '2025-01-01', '2025-12-31', 50, 12, 2500, 'Specialized Care', 'Private Insurance', 'AUTH-2025-004');

-- Insert caregiver-client preferences
INSERT INTO caregiver_client_preferences (caregiver_id, client_id, preference_type, reason) VALUES
(1, 4, 'NOT_PREFERRED', 'Previous scheduling conflicts'),
(2, 1, 'PREFERRED', 'Good working relationship'),
(3, 2, 'PREFERRED', 'Specialized in required care type'),
(4, 3, 'NEUTRAL', 'Standard assignment');

-- Insert caregiver availability (standard work hours)
INSERT INTO m_caregiver_availability (caregiver_id, day_of_week, start_time, end_time, is_available) VALUES
-- Ravi: Monday-Friday 7AM-7PM
(1, 1, '07:00', '19:00', TRUE), -- Monday
(1, 2, '07:00', '19:00', TRUE), -- Tuesday  
(1, 3, '07:00', '19:00', TRUE), -- Wednesday
(1, 4, '07:00', '19:00', TRUE), -- Thursday
(1, 5, '07:00', '19:00', TRUE), -- Friday
-- Alice: Monday-Saturday 8AM-6PM
(2, 1, '08:00', '18:00', TRUE),
(2, 2, '08:00', '18:00', TRUE),
(2, 3, '08:00', '18:00', TRUE),
(2, 4, '08:00', '18:00', TRUE),
(2, 5, '08:00', '18:00', TRUE),
(2, 6, '08:00', '18:00', TRUE),
-- Michael: 24/7 availability (all days, extended hours)
(3, 0, '06:00', '22:00', TRUE), -- Sunday
(3, 1, '06:00', '22:00', TRUE),
(3, 2, '06:00', '22:00', TRUE),
(3, 3, '06:00', '22:00', TRUE),
(3, 4, '06:00', '22:00', TRUE),
(3, 5, '06:00', '22:00', TRUE),
(3, 6, '06:00', '22:00', TRUE),
-- Sarah: Part-time, Monday-Wednesday-Friday 9AM-3PM
(4, 1, '09:00', '15:00', TRUE),
(4, 3, '09:00', '15:00', TRUE),
(4, 5, '09:00', '15:00', TRUE);

-- Insert compliance records
INSERT INTO m_caregiver_compliance (caregiver_id, compliance_type, status, issue_date, expiry_date, document_number, issuing_authority) VALUES
-- Ravi - all valid
(1, 'LICENSE', 'VALID', '2023-01-01', '2025-12-31', 'LIC-001-RAVI', 'State Health Department'),
(1, 'INSURANCE', 'VALID', '2025-01-01', '2026-06-30', 'INS-001-RAVI', 'Professional Insurance Co'),
(1, 'CERTIFICATION', 'VALID', '2023-08-15', '2025-08-15', 'CERT-001-RAVI', 'CNA Board'),
(1, 'BACKGROUND_CHECK', 'VALID', '2023-01-10', '2026-01-10', 'BG-001-RAVI', 'State Bureau of Investigation'),

-- Alice - expired license and certification
(2, 'LICENSE', 'EXPIRED', '2022-11-05', '2025-11-05', 'LIC-002-ALICE', 'State Health Department'),
(2, 'INSURANCE', 'VALID', '2025-01-01', '2026-03-15', 'INS-002-ALICE', 'Professional Insurance Co'),
(2, 'CERTIFICATION', 'EXPIRED', '2022-10-30', '2024-10-30', 'CERT-002-ALICE', 'LPN Board'),
(2, 'BACKGROUND_CHECK', 'VALID', '2022-06-01', '2025-06-01', 'BG-002-ALICE', 'State Bureau of Investigation'),

-- Michael - all valid, expert level
(3, 'LICENSE', 'VALID', '2021-01-01', '2026-12-31', 'LIC-003-MICHAEL', 'State Health Department'),
(3, 'INSURANCE', 'VALID', '2025-01-01', '2026-12-31', 'INS-003-MICHAEL', 'Professional Insurance Co'),
(3, 'CERTIFICATION', 'VALID', '2024-05-20', '2026-05-20', 'CERT-003-MICHAEL', 'RN Board'),
(3, 'BACKGROUND_CHECK', 'VALID', '2021-03-15', '2026-03-15', 'BG-003-MICHAEL', 'State Bureau of Investigation'),

-- Sarah - all valid, newer employee
(4, 'LICENSE', 'VALID', '2024-01-01', '2026-12-31', 'LIC-004-SARAH', 'State Health Department'),
(4, 'INSURANCE', 'VALID', '2024-02-01', '2026-12-31', 'INS-004-SARAH', 'Professional Insurance Co'),
(4, 'CERTIFICATION', 'VALID', '2023-12-15', '2025-12-15', 'CERT-004-SARAH', 'HHA Board'),
(4, 'BACKGROUND_CHECK', 'VALID', '2024-01-25', '2027-01-25', 'BG-004-SARAH', 'State Bureau of Investigation');

-- Note: You can now query specific caregivers and their constraints like this:
-- 
-- Get caregiver profile with constraints:
-- SELECT * FROM v_caregiver_profile WHERE caregiver_name = 'alice';
--
-- Get caregiver unavailability:
-- SELECT * FROM caregiver_unavailability cu 
-- JOIN caregiver c ON cu.caregiver_id = c.caregiver_id 
-- WHERE c.caregiver_name = 'ravi' AND cu.is_approved = TRUE;
--
-- Get expired compliance items:
-- SELECT * FROM m_caregiver_compliance mc
-- JOIN caregiver c ON mc.caregiver_id = c.caregiver_id
-- WHERE mc.status = 'EXPIRED' AND c.caregiver_name = 'alice';