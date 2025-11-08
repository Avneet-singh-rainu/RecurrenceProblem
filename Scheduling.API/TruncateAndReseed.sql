-- Disable all foreign key constraints
EXEC sp_MSforeachtable 'ALTER TABLE ? NOCHECK CONSTRAINT ALL';

-- Delete all data from tables in correct order (child tables first)
DELETE FROM [CaregiverClientPreferences];
DELETE FROM [CaregiverAvailabilities];
DELETE FROM [CaregiverCompliances];
DELETE FROM [CaregiverConstraints];
DELETE FROM [CaregiverUnavailabilities];
DELETE FROM [SchedulePatterns];
DELETE FROM [Schedules];
DELETE FROM [ClientAuthorizations];
DELETE FROM [Clients];
DELETE FROM [Caregivers];

-- Re-enable all foreign key constraints
EXEC sp_MSforeachtable 'ALTER TABLE ? WITH CHECK CHECK CONSTRAINT ALL';

-- Reseed identity columns to 1
DBCC CHECKIDENT ('[Clients]', RESEED, 0);
DBCC CHECKIDENT ('[Caregivers]', RESEED, 0);
DBCC CHECKIDENT ('[Schedules]', RESEED, 0);
DBCC CHECKIDENT ('[SchedulePatterns]', RESEED, 0);
DBCC CHECKIDENT ('[ClientAuthorizations]', RESEED, 0);
DBCC CHECKIDENT ('[CaregiverConstraints]', RESEED, 0);
DBCC CHECKIDENT ('[CaregiverUnavailabilities]', RESEED, 0);
DBCC CHECKIDENT ('[CaregiverAvailabilities]', RESEED, 0);
DBCC CHECKIDENT ('[CaregiverCompliances]', RESEED, 0);
DBCC CHECKIDENT ('[CaregiverClientPreferences]', RESEED, 0);

PRINT 'All tables truncated and identity columns reseeded to 1';
