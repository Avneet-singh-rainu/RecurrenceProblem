-- Update existing SchedulePattern records to inherit dates from parent Schedule
UPDATE sp 
SET 
    sp.StartDate = s.StartDate, 
    sp.EndDate = ISNULL(s.EndDate, DATEADD(year, 1, s.StartDate))
FROM SchedulePatterns sp
INNER JOIN Schedules s ON sp.ScheduleId = s.ScheduleId
WHERE sp.StartDate = '0001-01-01' OR sp.EndDate = '0001-01-01';

SELECT 
    'Updated ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' pattern records' AS Result;
