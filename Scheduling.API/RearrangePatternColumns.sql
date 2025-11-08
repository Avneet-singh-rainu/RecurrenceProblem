-- Script to rearrange SchedulePatterns table columns in a logical order
-- This creates a new table with the desired column order, copies data, and replaces the old table

USE HealthcareSchedulingDB;
GO

-- Start a transaction for safety
BEGIN TRANSACTION;

-- Step 1: Create a new table with the desired column order
CREATE TABLE SchedulePatterns_New (
    PatternId INT IDENTITY(1,1) NOT NULL,
    ScheduleId INT NOT NULL,
    CaregiverId INT NOT NULL,
    StartDate DATE NOT NULL,
    EndDate DATE NOT NULL,
    StartTime TIME(0) NOT NULL,
    EndTime TIME(0) NOT NULL,
    ServiceType NVARCHAR(100) NULL,
    HourlyRate DECIMAL(10,2) NULL,
    RecurrenceRule NVARCHAR(50) NOT NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2(0) NOT NULL DEFAULT GETDATE(),
    ModifiedAt DATETIME2(0) NULL,
    CONSTRAINT PK_SchedulePatterns_New PRIMARY KEY (PatternId)
);

-- Step 2: Copy data from old table to new table with correct column mapping
SET IDENTITY_INSERT SchedulePatterns_New ON;

INSERT INTO SchedulePatterns_New (
    PatternId,
    ScheduleId,
    CaregiverId,
    StartDate,
    EndDate,
    StartTime,
    EndTime,
    ServiceType,
    HourlyRate,
    RecurrenceRule,
    IsActive,
    Notes,
    CreatedAt,
    ModifiedAt
)
SELECT 
    PatternId,
    ScheduleId,
    CaregiverId,
    StartDate,
    EndDate,
    StartTime,
    EndTime,
    ServiceType,
    HourlyRate,
    RecurrenceRule,
    IsActive,
    Notes,
    CreatedAt,
    ModifiedAt
FROM SchedulePatterns;

SET IDENTITY_INSERT SchedulePatterns_New OFF;

-- Step 3: Drop foreign key constraints on the old table
DECLARE @ConstraintName NVARCHAR(200);
DECLARE constraint_cursor CURSOR FOR
SELECT name 
FROM sys.foreign_keys 
WHERE parent_object_id = OBJECT_ID('SchedulePatterns');

OPEN constraint_cursor;
FETCH NEXT FROM constraint_cursor INTO @ConstraintName;

WHILE @@FETCH_STATUS = 0
BEGIN
    EXEC('ALTER TABLE SchedulePatterns DROP CONSTRAINT ' + @ConstraintName);
    FETCH NEXT FROM constraint_cursor INTO @ConstraintName;
END;

CLOSE constraint_cursor;
DEALLOCATE constraint_cursor;

-- Step 4: Drop old table
DROP TABLE SchedulePatterns;

-- Step 5: Rename new table to original name
EXEC sp_rename 'SchedulePatterns_New', 'SchedulePatterns';

-- Step 6: Recreate foreign key constraints
ALTER TABLE SchedulePatterns
ADD CONSTRAINT FK_SchedulePatterns_Schedules 
FOREIGN KEY (ScheduleId) REFERENCES Schedules(ScheduleId) ON DELETE CASCADE;

ALTER TABLE SchedulePatterns
ADD CONSTRAINT FK_SchedulePatterns_Caregivers 
FOREIGN KEY (CaregiverId) REFERENCES Caregivers(CaregiverId) ON DELETE CASCADE;

-- Step 7: Recreate indexes
CREATE INDEX IX_SchedulePatterns_ScheduleId ON SchedulePatterns(ScheduleId);
CREATE INDEX IX_SchedulePatterns_CaregiverId ON SchedulePatterns(CaregiverId);
CREATE INDEX IX_SchedulePatterns_StartDate_EndDate ON SchedulePatterns(StartDate, EndDate);

-- Step 8: Recreate check constraint
ALTER TABLE SchedulePatterns
ADD CONSTRAINT CK_SchedulePattern_ValidPeriod 
CHECK (StartDate <= EndDate);

-- Commit the transaction
COMMIT TRANSACTION;

PRINT 'SchedulePatterns table columns have been successfully rearranged!';
PRINT '';
PRINT 'New column order:';
PRINT '1. PatternId';
PRINT '2. ScheduleId';
PRINT '3. CaregiverId';
PRINT '4. StartDate';
PRINT '5. EndDate';
PRINT '6. StartTime';
PRINT '7. EndTime';
PRINT '8. ServiceType';
PRINT '9. HourlyRate';
PRINT '10. RecurrenceRule';
PRINT '11. IsActive';
PRINT '12. Notes';
PRINT '13. CreatedAt';
PRINT '14. ModifiedAt';

-- Verify the new structure
SELECT TOP 3 
    PatternId,
    ScheduleId,
    CaregiverId,
    StartDate,
    EndDate,
    StartTime,
    EndTime,
    ServiceType,
    HourlyRate,
    RecurrenceRule,
    IsActive,
    Notes,
    CreatedAt,
    ModifiedAt
FROM SchedulePatterns
ORDER BY PatternId;
