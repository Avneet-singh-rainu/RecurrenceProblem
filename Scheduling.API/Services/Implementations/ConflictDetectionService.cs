using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileSystemGlobbing.Internal;
using Scheduling.API.Data;
using Scheduling.API.Data.Entities;
using Scheduling.API.DTOs.Requests;
using Scheduling.API.DTOs.Responses;
using Scheduling.API.Models;
using Scheduling.API.Services.Helpers;
using Scheduling.API.Services.Interfaces;
using Scheduling.API.Utilities;
using System.Diagnostics;

namespace Scheduling.API.Services.Implementations
{
    /// <summary>
    /// Service for detecting conflicts in caregiver schedules using recurrence patterns.
    /// Optimized for single-pass materialization and conflict detection.
    /// </summary>
    public class ConflictDetectionService : IConflictDetectionService
    {
        private readonly ApplicationDbContext _context;

        private const int WEEKLY_THRESHOLD_DAYS = 7;
        private static readonly DayOfWeek WEEK_START_DAY = DayOfWeek.Friday;

        // OVERNIGHT SHIFT CONFIGURATION
        // true = count overnight hours on CURRENT day (the day the shift starts)
        // false = split overnight hours across CURRENT and NEXT day
        private const bool COUNT_OVERNIGHT_ON_CURRENT_DAY = false;

        public ConflictDetectionService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<ConflictDetectionResponse> DetectConflictsAsync(ConflictDetectionRequest request)
        {
            // Convert DTO to internal models
            var patternDataList = new List<PatternData>();

            foreach (var p in request.Patterns)
            {
                var caregiver = await _context.Caregivers.FindAsync(p.CaregiverId);
                var caregiverName = caregiver != null ? $"{caregiver.FirstName} {caregiver.LastName}" : "Unknown";

                patternDataList.Add(new PatternData
                {
                    PatternId = p.PatternId ?? 0,
                    ScheduleId = request.ScheduleId ?? 0,
                    CaregiverId = p.CaregiverId,
                    CaregiverName = caregiverName,
                    StartDate = request.StartDate,
                    EndDate = request.EndDate ?? request.StartDate.AddYears(1),
                    StartTime = p.StartTime.ToTimeSpan(),
                    EndTime = p.EndTime.ToTimeSpan(),
                    RecurrenceRule = p.RecurrenceRule
                });
            }

            // Get first pattern dates as request dates
            var firstPattern = patternDataList.FirstOrDefault();
            if (firstPattern == null)
                return new ConflictDetectionResponse();

            var newScheduleRequest = new NewScheduleRequest
            {
                ClientId = request.ClientId,
                ClientName = "",
                ClientLocation = "",
                Patterns = patternDataList
            };

            // Fetch client info
            var client = await _context.Clients.FindAsync(request.ClientId);
            if (client != null)
            {
                newScheduleRequest.ClientName = $"{client.FirstName} {client.LastName}";
                newScheduleRequest.ClientLocation = $"{client.Address}, {client.City}, {client.State}";
            }

            // Fetch caregiver data for all caregivers involved
            var caregiverIds = request.Patterns.Select(p => p.CaregiverId).Distinct();
            var caregiverDataMap = new Dictionary<int, CaregiverData>();

            foreach (var caregiverId in caregiverIds)
            {
                var caregiverData = await BuildCaregiverData(caregiverId);
                caregiverDataMap[caregiverId] = caregiverData;
            }

            // Calculate extended range
            var extendedStart = request.StartDate.AddDays(-WEEKLY_THRESHOLD_DAYS);
            var extendedEnd = (request.EndDate ?? request.StartDate.AddYears(1)).AddDays(WEEKLY_THRESHOLD_DAYS);

            // Load all existing patterns for these caregivers in the extended range
            var existingPatterns = await LoadExistingPatterns(caregiverIds.ToList(), extendedStart, extendedEnd, request.ScheduleId);

            // CRITICAL: Split the pattern being updated based on update type
            // This simulates the final state BEFORE database changes
            if (request.ScheduleId > 0)
            {
                existingPatterns = SplitPatternBeforeConflictDetection(
                    existingPatterns,
                    request.request.Scope,
                    request.request.OccurrenceDate,
                    request.patternId,
                    request.request.StartTime,
                    request.request.EndTime,
                    request.request.RecurrenceRule,
                    request.request.CaregiverId,
                    request.request.CaregiverId.ToString()
                    );
            }

            // Materialize and detect conflicts (5-step process) - use first caregiver data for now
            var firstCaregiverData = caregiverDataMap.Values.FirstOrDefault() ?? new CaregiverData();

            var (shifts, conflicts) = await MaterializeAndDetectConflictsInternal(
                existingPatterns,
                extendedStart,
                extendedEnd,
                firstCaregiverData,
                newScheduleRequest
            );

            // Convert ConflictResult list to ConflictDetectionResponse
            return ConvertToResponse(conflicts);
        }

        #region Helper Methods - Data Loading

        private async Task<CaregiverData> BuildCaregiverData(int caregiverId)
        {
            var caregiver = await _context.Caregivers.FindAsync(caregiverId);
            var constraints = await _context.CaregiverConstraints
                .FirstOrDefaultAsync(cc => cc.CaregiverId == caregiverId && cc.IsActive);
            var compliances = await _context.CaregiverCompliances
                .Where(cc => cc.CaregiverId == caregiverId && cc.IsActive)
                .ToListAsync();
            var preferences = await _context.CaregiverClientPreferences
                .Where(p => p.CaregiverId == caregiverId && p.PreferenceType == "NotPreferred")
                .Include(p => p.Client)
                .ToListAsync();
            var unavailabilities = await _context.CaregiverUnavailabilities
                .Where(cu => cu.CaregiverId == caregiverId && cu.IsActive)
                .ToListAsync();

            var caregiverData = new CaregiverData
            {
                CaregiverId = caregiverId,
                CaregiverName = caregiver != null ? $"{caregiver.FirstName} {caregiver.LastName}" : "Unknown",
                MaxDailyHours = (double)(constraints?.MaxDailyHours ?? 16),
                MaxWeeklyHours = (double)(constraints?.MaxWeeklyHours ?? 60),
                MaxDistanceMiles = null, // Not available in current schema
                NotPreferredClients = preferences.Select(p => $"{p.Client.FirstName} {p.Client.LastName}").ToList(),
                UnavailablePeriods = unavailabilities.Select(u => new UnavailabilityPeriod
                {
                    StartDate = u.StartDate,
                    EndDate = u.EndDate ?? DateTime.MaxValue,
                    StartTime = null, // Time-specific unavailability not in current schema
                    EndTime = null,
                    Reason = u.Reason ?? "Unavailable"
                }).ToList()
            };

            // Set compliance expiration dates
            var licenseCert = compliances.FirstOrDefault(c => c.RequirementType?.Contains("License") == true);
            var insurance = compliances.FirstOrDefault(c => c.RequirementType?.Contains("Insurance") == true);
            var cert = compliances.FirstOrDefault(c => c.RequirementType?.Contains("Certification") == true);

            if (licenseCert?.ExpirationDate.HasValue == true)
                caregiverData.LicenseExpiry = licenseCert.ExpirationDate.Value;
            if (insurance?.ExpirationDate.HasValue == true)
                caregiverData.InsuranceExpiry = insurance.ExpirationDate.Value;
            if (cert?.ExpirationDate.HasValue == true)
                caregiverData.CertificationExpiry = cert.ExpirationDate.Value;

            return caregiverData;
        }

        private async Task<List<PatternData>> LoadExistingPatterns(
            List<int> caregiverIds,
            DateTime rangeStart,
            DateTime rangeEnd,
            int? excludeScheduleId)
        {
            var patterns = await _context.SchedulePatterns
                .Include(sp => sp.Schedule)
                .ThenInclude(s => s.Client)
                .Include(sp => sp.Caregiver)
                .Where(sp => caregiverIds.Contains(sp.CaregiverId) &&
                            sp.IsActive &&
                            sp.Schedule.IsActive &&
                            sp.StartDate <= rangeEnd &&
                            sp.EndDate >= rangeStart)
                .ToListAsync();

            if (excludeScheduleId.HasValue)
            {
                patterns = patterns.Where(p => p.ScheduleId != excludeScheduleId.Value).ToList();
            }

            return patterns.Select(p => new PatternData
            {
                PatternId = p.PatternId,
                ScheduleId = p.ScheduleId,
                CaregiverId = p.CaregiverId,
                CaregiverName = $"{p.Caregiver.FirstName} {p.Caregiver.LastName}",
                StartDate = p.StartDate,
                EndDate = p.EndDate,
                StartTime = p.StartTime.ToTimeSpan(),
                EndTime = p.EndTime.ToTimeSpan(),
                RecurrenceRule = p.RecurrenceRule,
                ClientLocation = $"{p.Schedule.Client.Address}, {p.Schedule.Client.City}, {p.Schedule.Client.State}"
            }).ToList();
        }

        private async Task<(List<MaterializedShift> shifts, List<ConflictResult> conflicts)> MaterializeAndDetectConflictsInternal(
            List<PatternData> existingPatterns,
            DateTime rangeStart,
            DateTime rangeEnd,
            CaregiverData caregiverData,
            NewScheduleRequest newScheduleRequest)
        {
            var allShifts = new List<MaterializedShift>();
            var conflicts = new List<ConflictResult>();

            // Load excluded dates from database
            var excludedDates = await LoadExcludedDatesAsync(rangeStart, rangeEnd);

            // Initialize dictionaries for tracking hours and patterns
            var dailyHoursDict = new Dictionary<DateTime, double>();
            var weeklyHoursDict = new Dictionary<string, double>();
            var patternsByDateLookup = new Dictionary<DateTime, List<PatternData>>();

            // Get client names for schedules
            var scheduleClientMap = new Dictionary<int, string>();

            // STEP 2: Materialize EXISTING patterns and build dictionaries (only if they exist)
            if (existingPatterns.Count > 0)
            {
                allShifts = MaterializeExistingPatterns(
                    existingPatterns, rangeStart, rangeEnd, excludedDates,
                    dailyHoursDict, weeklyHoursDict, patternsByDateLookup, scheduleClientMap);
            }

            // STEP 3: Materialize NEW schedule patterns (but DON'T add to patterns lookup to avoid self-conflicts)
            foreach (var newPattern in newScheduleRequest.Patterns)
            {
                var dates = RecurrenceMaterializer.Materialize(newPattern.StartDate, newPattern.EndDate, newPattern.RecurrenceRule);

                foreach (var date in dates)
                {
                    if (date < rangeStart || date > rangeEnd) continue;

                    // DON'T add new patterns to patternsByDateLookup - that's only for EXISTING patterns
                    // to check for overlaps. Adding new patterns would cause false conflicts with itself.

                    // Create new shift
                    var shift = new MaterializedShift
                    {
                        Date = date,
                        StartTime = newPattern.StartTime,
                        EndTime = newPattern.EndTime,
                        DurationHours = CalculateShiftDuration(newPattern.StartTime, newPattern.EndTime),
                        ScheduleId = newPattern.ScheduleId,
                        PatternId = newPattern.PatternId,
                        CaregiverId = newPattern.CaregiverId,
                        CaregiverName = newPattern.CaregiverName,
                        ClientName = newScheduleRequest.ClientName,
                        ClientLocation = newScheduleRequest.ClientLocation,
                        IsNewSchedule = true
                    };

                    // Accumulate hours
                    AccumulateDailyHours(date, shift.DurationHours, shift.EndTime < shift.StartTime,
                        date.Add(shift.StartTime), date.Add(shift.EndTime), dailyHoursDict);
                    allShifts.Add(shift);
                }
            }

            // Build weekly hours from daily
            BuildWeeklyFromDaily(dailyHoursDict, weeklyHoursDict, WEEK_START_DAY);

            // STEP 4: Sort all shifts
            allShifts = allShifts.OrderBy(s => s.Date).ThenBy(s => s.StartTime).ToList();

            // Set cumulative hours on each shift
            foreach (var shift in allShifts)
            {
                shift.CumulativeDailyHours = dailyHoursDict.GetValueOrDefault(shift.Date, 0);

                var weekStart = GetWeekStartDate(shift.Date, WEEK_START_DAY);
                shift.WeekStartDate = weekStart;
                var weekKey = $"{shift.CaregiverId}_{weekStart:yyyy-MM-dd}";
                shift.CumulativeWeeklyHours = weeklyHoursDict.GetValueOrDefault(weekKey, 0);
            }

            //============ Buggy Code does not detect conflicts properly for first day the the previousOvernightShift is always null ============            
            // STEP 5: Detect conflicts in single pass
            //var overnightShiftsFromPreviousDay = new List<MaterializedShift>();
            //DateTime? lastProcessedDate = null;

            //for (int i = 0; i < allShifts.Count; i++)
            //{
            //    var shift = allShifts[i];

            //    // Only check new shifts
            //    if (!shift.IsNewSchedule) continue;

            //    // Clear overnight list when date changes
            //    if (lastProcessedDate != shift.Date)
            //    {
            //        overnightShiftsFromPreviousDay.Clear();
            //        if (lastProcessedDate.HasValue)
            //        {
            //            var previousDayShifts = allShifts.Where(s => s.Date == lastProcessedDate.Value && s.EndTime < s.StartTime).ToList();
            //            overnightShiftsFromPreviousDay.AddRange(previousDayShifts);
            //        }
            //    }

            //    lastProcessedDate = shift.Date;

            //    // Calculate distance from previous shift
            //    double distance = 0;
            //    if (i > 0 && allShifts[i - 1].CaregiverId == shift.CaregiverId && allShifts[i - 1].Date == shift.Date)
            //    {
            //        distance = CalculateDistanceFromPrevious(allShifts, i, shift, "");
            //    }

            //    // Get caregiver home location (simplified - could be from caregiver entity)
            //    string caregiverHomeLocation = "";

            //    // Run all conflict checks
            //    conflicts.AddRange(ConflictDetector.CheckDistanceConflict(shift, caregiverData, caregiverHomeLocation, distance));
            //    conflicts.AddRange(ConflictDetector.CheckComplianceConflict(shift, caregiverData));
            //    conflicts.AddRange(ConflictDetector.CheckClientPreferencesConflict(shift, caregiverData));
            //    conflicts.AddRange(ConflictDetector.CheckUnavailabilityConflict(shift, caregiverData));
            //    conflicts.AddRange(ConflictDetector.CheckTimeOverlapConflict(shift, patternsByDateLookup, scheduleClientMap, overnightShiftsFromPreviousDay));
            //    conflicts.AddRange(ConflictDetector.CheckDailyHourLimitConflict(shift, caregiverData));
            //    conflicts.AddRange(ConflictDetector.CheckWeeklyHourLimitConflict(shift, caregiverData));
            //}

            // STEP 5: Detect conflicts in single pass
            var overnightShiftsFromPreviousDay = new List<MaterializedShift>();
            DateTime? lastProcessedDate = null;
            for (int i = 0; i < allShifts.Count; i++)
            {
                var shift = allShifts[i];

                // Only check new shifts
                if (!shift.IsNewSchedule) continue;

                // Recompute overnight if date changed (or first time)
                if (lastProcessedDate != shift.Date)
                {
                    var previousDay = shift.Date.AddDays(-1);  // Always use current shift's true previous day
                    overnightShiftsFromPreviousDay = allShifts
                        .Where(s => !s.IsNewSchedule &&  // Existing only
                                   s.Date.Date == previousDay.Date &&  // Starts on previous day
                                   s.EndTime < s.StartTime)  // Overnight flag
                        .ToList();
                    lastProcessedDate = shift.Date;
                }

                // Calculate distance from previous shift
                double distance = 0;
                if (i > 0 && allShifts[i - 1].CaregiverId == shift.CaregiverId && allShifts[i - 1].Date == shift.Date)
                {
                    distance = CalculateDistanceFromPrevious(allShifts, i, shift, "");
                }

                // Get caregiver home location (simplified - could be from caregiver entity)
                string caregiverHomeLocation = "28.7041,77.1025";  // Or fetch per caregiver

                // Run all conflict checks
                conflicts.AddRange(ConflictDetector.CheckDistanceConflict(shift, caregiverData, caregiverHomeLocation, distance));
                conflicts.AddRange(ConflictDetector.CheckComplianceConflict(shift, caregiverData));
                conflicts.AddRange(ConflictDetector.CheckClientPreferencesConflict(shift, caregiverData));
                conflicts.AddRange(ConflictDetector.CheckUnavailabilityConflict(shift, caregiverData));
                conflicts.AddRange(ConflictDetector.CheckTimeOverlapConflict(shift, patternsByDateLookup, scheduleClientMap, overnightShiftsFromPreviousDay));
                conflicts.AddRange(ConflictDetector.CheckDailyHourLimitConflict(shift, caregiverData));
                conflicts.AddRange(ConflictDetector.CheckWeeklyHourLimitConflict(shift, caregiverData));
            }
            return (allShifts, conflicts);
        }

        private ConflictDetectionResponse ConvertToResponse(List<ConflictResult> conflicts)
        {
            var response = new ConflictDetectionResponse();

            foreach (var conflict in conflicts)
            {
                var detail = new ConflictDetail
                {
                    ConflictType = conflict.Type.ToString(),
                    Description = conflict.Description,
                    ConflictDate = conflict.AffectedDate,
                    CaregiverName = conflict.CaregiverName,
                    ClientName = conflict.ClientName,
                    Severity = conflict.Severity
                };

                // Categorize into response sections
                switch (conflict.Type)
                {
                    case ConflictType.ScheduleOverlap:
                        response.ScheduleConflict.Add(new ScheduleConflictDetail
                        {
                            ConflictType = "Schedule",
                            Description = conflict.Description,
                            Mode = 1,
                            ConflictDate = conflict.AffectedDate,
                            CaregiverName = conflict.CaregiverName,
                            ExistingClientName = conflict.ClientName
                        });
                        break;

                    case ConflictType.ExceedsDailyHourLimit:
                    case ConflictType.ExceedsWeeklyHourLimit:
                        response.OverTimeConflict.Add(detail);
                        break;

                    case ConflictType.ClientAuthorizationExpired:
                    case ConflictType.ClientAuthorizationHoursExceeded:
                        response.AuthorizationConflict.Add(detail);
                        break;

                    default:
                        response.OtherConflict.Add(detail);
                        break;
                }
            }

            // Add developer-friendly view: group conflicts by date
            response.ConflictsByDate = GroupConflictsByDate(conflicts);
            return response;
        }

        private Dictionary<string, List<ConflictDetail>> GroupConflictsByDate(List<ConflictResult> conflicts)
        {
            var result = new Dictionary<string, List<ConflictDetail>>();

            // Group conflicts by date
            var conflictsByDate = conflicts
                .Where(c => c.AffectedDate.HasValue)
                .GroupBy(c => c.AffectedDate!.Value.Date)
                .OrderBy(g => g.Key);

            foreach (var dateGroup in conflictsByDate)
            {
                var dateKey = dateGroup.Key.ToString("yyyy-MM-dd");
                var conflictDetails = new List<ConflictDetail>();

                foreach (var conflict in dateGroup.OrderBy(c => c.Severity))
                {
                    conflictDetails.Add(new ConflictDetail
                    {
                        ConflictType = conflict.Type.ToString(),
                        Description = conflict.Description,
                        ConflictDate = conflict.AffectedDate,
                        CaregiverId = null, // Can be populated if needed
                        CaregiverName = conflict.CaregiverName,
                        //ClientId = null, // Can be populated if needed
                        //ClientName = conflict.ClientName,
                        //Severity = conflict.Severity,
                        //AdditionalInfo = new Dictionary<string, object>
                        //{
                        //    { "ConflictTypeEnum", conflict.Type.ToString() }
                        //}
                    });
                }

                result[dateKey] = conflictDetails;
            }

            // Add conflicts without specific dates under "General" key
            var conflictsWithoutDate = conflicts.Where(c => !c.AffectedDate.HasValue).ToList();
            if (conflictsWithoutDate.Any())
            {
                var generalConflicts = new List<ConflictDetail>();
                foreach (var conflict in conflictsWithoutDate)
                {
                    generalConflicts.Add(new ConflictDetail
                    {
                        ConflictType = conflict.Type.ToString(),
                        Description = conflict.Description,
                        ConflictDate = null,
                        CaregiverId = null,
                        CaregiverName = conflict.CaregiverName,
                        //ClientId = null,
                        //ClientName = conflict.ClientName,
                        //Severity = conflict.Severity,
                        //AdditionalInfo = new Dictionary<string, object>
                        //{
                        //    { "ConflictTypeEnum", conflict.Type.ToString() }
                        //}
                    });
                }
                //result["General"] = generalConflicts;
            }

            return result;
        }

        #endregion

        // =========================================================================
        // Helper Methods for Materialization and Calculation
        // =========================================================================

        /// <summary>
        /// Materializes existing patterns into shifts and populates dictionaries.
        /// </summary>
        private static List<MaterializedShift> MaterializeExistingPatterns(
            List<PatternData> patterns,
            DateTime extendedRangeStart,
            DateTime extendedRangeEnd,
            HashSet<(int, DateTime)> excludedDates,
            Dictionary<DateTime, double> dailyHoursDict,
            Dictionary<string, double> weeklyHoursDict,
            Dictionary<DateTime, List<PatternData>> patternsByDateLookup,
            Dictionary<int, string> scheduleClientMap)
        {
            var allShifts = new List<MaterializedShift>();
            foreach (var pattern in patterns)
            {
                var occurrences = RecurrenceMaterializer.Materialize(pattern.StartDate, pattern.EndDate, pattern.RecurrenceRule);
                foreach (var occurrence in occurrences)
                {
                    if (occurrence < extendedRangeStart || occurrence > extendedRangeEnd) continue;
                    if (excludedDates.Contains((pattern.ScheduleId, occurrence))) continue;

                    // Add to patterns lookup
                    if (!patternsByDateLookup.ContainsKey(occurrence))
                        patternsByDateLookup[occurrence] = new List<PatternData>();
                    patternsByDateLookup[occurrence].Add(pattern);

                    // Calculate duration and handle overnight
                    var startDateTime = occurrence.Date.Add(pattern.StartTime);
                    var endDateTime = occurrence.Date.Add(pattern.EndTime);
                    if (pattern.EndTime < pattern.StartTime)
                        endDateTime = endDateTime.AddDays(1);
                    var duration = (endDateTime - startDateTime).TotalHours;

                    // Accumulate daily hours
                    AccumulateDailyHours(occurrence.Date, duration, pattern.EndTime < pattern.StartTime, startDateTime, endDateTime, dailyHoursDict);

                    // Accumulate weekly hours
                    AccumulateWeeklyHours(occurrence.Date, duration, weeklyHoursDict, WEEK_START_DAY);

                    // Create shift
                    string clientName = scheduleClientMap.GetValueOrDefault(pattern.ScheduleId, "");
                    allShifts.Add(new MaterializedShift
                    {
                        Date = occurrence,
                        StartTime = pattern.StartTime,
                        EndTime = pattern.EndTime,
                        DurationHours = duration,
                        ScheduleId = pattern.ScheduleId,
                        PatternId = pattern.PatternId,
                        CaregiverId = pattern.CaregiverId,
                        CaregiverName = pattern.CaregiverName,
                        ClientName = clientName,
                        ClientLocation = pattern.ClientLocation,
                        IsNewSchedule = false
                    });
                }
            }
            return allShifts;
        }

        /// <summary>
        /// Accumulates daily hours, handling overnight splits.
        /// </summary>
        private static void AccumulateDailyHours(DateTime occurrenceDate, double duration, bool isOvernight, DateTime startDateTime, DateTime endDateTime, Dictionary<DateTime, double> dailyHoursDict)
        {
            if (isOvernight)
            {
                if (COUNT_OVERNIGHT_ON_CURRENT_DAY)
                {
                    dailyHoursDict.TryAdd(occurrenceDate, 0);
                    dailyHoursDict[occurrenceDate] += duration;
                }
                else
                {
                    var hoursOnCurrentDay = (occurrenceDate.AddDays(1) - startDateTime).TotalHours;
                    var hoursOnNextDay = duration - hoursOnCurrentDay;
                    dailyHoursDict.TryAdd(occurrenceDate, 0);
                    dailyHoursDict[occurrenceDate] += hoursOnCurrentDay;
                    var nextDay = occurrenceDate.AddDays(1);
                    dailyHoursDict.TryAdd(nextDay, 0);
                    dailyHoursDict[nextDay] += hoursOnNextDay;
                }
            }
            else
            {
                dailyHoursDict.TryAdd(occurrenceDate, 0);
                dailyHoursDict[occurrenceDate] += duration;
            }
        }

        /// <summary>
        /// Accumulates weekly hours.
        /// </summary>
        private static void AccumulateWeeklyHours(DateTime date, double duration, Dictionary<string, double> weeklyHoursDict, DayOfWeek weekStartDay)
        {
            var weekStart = GetWeekStartDate(date, weekStartDay);
            var weekEnd = weekStart.AddDays(6);
            var weekKey = $"{weekStart:yyyy-MM-dd}_{weekEnd:yyyy-MM-dd}";
            weeklyHoursDict.TryAdd(weekKey, 0);
            weeklyHoursDict[weekKey] += duration;
        }

        /// <summary>
        /// Calculates shift duration, handling overnight.
        /// </summary>
        private static double CalculateShiftDuration(TimeSpan startTime, TimeSpan endTime)
        {
            var duration = (endTime - startTime).TotalHours;
            if (endTime < startTime)
            {
                duration = (TimeSpan.FromDays(1) - startTime + endTime).TotalHours;
            }
            return duration;
        }

        /// <summary>
        /// Builds weekly hours from daily hours.
        /// </summary>
        private static void BuildWeeklyFromDaily(Dictionary<DateTime, double> dailyHoursDict, Dictionary<string, double> weeklyHoursDict, DayOfWeek weekStartDay)
        {
            foreach (var dayEntry in dailyHoursDict)
            {
                var weekStart = GetWeekStartDate(dayEntry.Key, weekStartDay);
                var weekEnd = weekStart.AddDays(6);
                var weekKey = $"{weekStart:yyyy-MM-dd}_{weekEnd:yyyy-MM-dd}";
                weeklyHoursDict.TryAdd(weekKey, 0);
                weeklyHoursDict[weekKey] += dayEntry.Value;
            }
        }

        /// <summary>
        /// Calculates distance from previous shift using index.
        /// </summary>
        private static double CalculateDistanceFromPrevious(List<MaterializedShift> allShifts, int index, MaterializedShift currentShift, string caregiverHomeLocation)
        {
            if (string.IsNullOrEmpty(currentShift.ClientLocation))
                currentShift.ClientLocation = "28.7041,77.1025";

            if (index == 0)
                return CalculateDistance(caregiverHomeLocation ?? "", currentShift.ClientLocation);

            var previousShift = allShifts[index - 1];
            if (previousShift.Date.Date == currentShift.Date.Date)
                return CalculateDistance(previousShift.ClientLocation ?? "", currentShift.ClientLocation);

            return CalculateDistance(caregiverHomeLocation, currentShift.ClientLocation);
        }


        // Existing helpers (unchanged for brevity)
        private static double CalculateDistance(string location1, string location2)
        {
            if (string.IsNullOrWhiteSpace(location1) || string.IsNullOrWhiteSpace(location2)) return 0;
            if (location1.Equals(location2, StringComparison.OrdinalIgnoreCase)) return 0;

            var parts1 = location1.Split(',');
            var parts2 = location2.Split(',');
            if (parts1.Length == 2 && parts2.Length == 2 &&
                double.TryParse(parts1[0].Trim(), out double lat1) &&
                double.TryParse(parts1[1].Trim(), out double lon1) &&
                double.TryParse(parts2[0].Trim(), out double lat2) &&
                double.TryParse(parts2[1].Trim(), out double lon2))
            {
                return CalculateHaversineDistance(lat1, lon1, lat2, lon2);
            }
            return 5.0; // Default small distance
        }

        private static double CalculateHaversineDistance(double lat1, double lon1, double lat2, double lon2)
        {
            const double R = 3958.8; // Earth radius in miles
            double dLat = ToRadians(lat2 - lat1);
            double dLon = ToRadians(lon2 - lon1);
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                      Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                      Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            double c = 2 * Math.Asin(Math.Sqrt(a));
            return R * c;
        }

        private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;

        private async Task<HashSet<(int scheduleId, DateTime date)>> LoadExcludedDatesAsync(DateTime rangeStart, DateTime rangeEnd)
        {
            var excludedDates = new HashSet<(int, DateTime)>();
            // For now, return empty set - can be extended later to load from database if exceptions table exists
            return excludedDates;
        }

        private static DateTime GetWeekStartDate(DateTime date, DayOfWeek weekStartDay)
        {
            int daysFromWeekStart = ((int)date.DayOfWeek - (int)weekStartDay + 7) % 7;
            return date.AddDays(-daysFromWeekStart).Date;
        }


        private static List<PatternData> SplitPatternBeforeConflictDetection(
            List<PatternData> patterns,
            int updateType,
            DateTime occurrenceDate,
            int patternIdToUpdate,
            TimeSpan newStartTime,
            TimeSpan newEndTime,
            string newRecurrenceRule,
            int newCaregiverId,
            string newCaregiverName)
        {
            var result = new List<PatternData>();

            // Get the schedule_id from the pattern being updated
            int? scheduleIdBeingUpdated = patterns.FirstOrDefault(p => p.PatternId == patternIdToUpdate)?.ScheduleId;

            foreach (var p in patterns)
            {
                // For "Update This And Forward", we need to handle ALL patterns in the same schedule
                bool isInSameSchedule = (scheduleIdBeingUpdated.HasValue && p.ScheduleId == scheduleIdBeingUpdated.Value);
                bool isThePatternBeingUpdated = (p.PatternId == patternIdToUpdate);

                // For Update Type 2 (This And Forward): Exclude ALL patterns in the schedule that are >= occurrenceDate
                if (updateType == 2 && isInSameSchedule)
                {
                    // If pattern ends BEFORE occurrence date → keep it entirely
                    if (p.EndDate < occurrenceDate)
                    {
                        result.Add(p);
                        continue;
                    }
                    // If pattern SPANS occurrence date → keep only the "before" part
                    else if (p.StartDate < occurrenceDate && p.EndDate >= occurrenceDate)
                    {
                        DateTime before = occurrenceDate.AddDays(-1);
                        result.Add(new PatternData
                        {
                            PatternId = p.PatternId,
                            ScheduleId = p.ScheduleId,
                            StartDate = p.StartDate,
                            EndDate = before,
                            StartTime = p.StartTime,
                            EndTime = p.EndTime,
                            CaregiverId = p.CaregiverId,
                            CaregiverName = p.CaregiverName,
                            RecurrenceRule = p.RecurrenceRule,
                            ServiceType = p.ServiceType
                        });
                        continue;
                    }
                    // If pattern starts ON OR AFTER occurrence date → EXCLUDE it (don't add)
                    else if (p.StartDate >= occurrenceDate)
                    {
                        // Exclude this pattern - it will have new settings
                        continue;
                    }
                }

                // For other update types, only handle the specific pattern being updated
                if (!isThePatternBeingUpdated)
                {
                    result.Add(p);
                    continue;
                }

                // This is the pattern being updated - split it based on updateType
                bool coversDay = p.StartDate <= occurrenceDate && p.EndDate >= occurrenceDate;

                switch (updateType)
                {
                    case 1: // Update This Only — ONLY keep "before" and "after" parts (EXCLUDE the updated day)
                        if (!coversDay)
                        {
                            result.Add(p);
                            break;
                        }

                        DateTime before = occurrenceDate.AddDays(-1);
                        DateTime after = occurrenceDate.AddDays(1);

                        // Part 1: before (original settings) - KEEP for conflict detection
                        if (p.StartDate < occurrenceDate)
                        {
                            result.Add(new PatternData
                            {
                                PatternId = p.PatternId,
                                ScheduleId = p.ScheduleId,
                                StartDate = p.StartDate,
                                EndDate = before,
                                StartTime = p.StartTime,
                                EndTime = p.EndTime,
                                CaregiverId = p.CaregiverId,
                                CaregiverName = p.CaregiverName,
                                RecurrenceRule = p.RecurrenceRule,
                                ServiceType = p.ServiceType
                            });
                        }

                        // Part 2: selected day (NEW settings) - EXCLUDE (don't add it)
                        // This is the day being updated, so we don't check conflicts against it

                        // Part 3: after (original settings) - KEEP for conflict detection
                        if (p.EndDate > occurrenceDate)
                        {
                            result.Add(new PatternData
                            {
                                PatternId = p.PatternId,
                                ScheduleId = p.ScheduleId,
                                StartDate = after,
                                EndDate = p.EndDate,
                                StartTime = p.StartTime,
                                EndTime = p.EndTime,
                                CaregiverId = p.CaregiverId,
                                CaregiverName = p.CaregiverName,
                                RecurrenceRule = p.RecurrenceRule,
                                ServiceType = p.ServiceType
                            });
                        }
                        break;

                    case 2: // Update This And Forward — Already handled above for ALL patterns in schedule
                        // This case shouldn't be reached because we handle it earlier
                        // But just in case, don't add anything
                        break;

                    case 3: // Update All — EXCLUDE entire pattern (don't add it)
                        // The entire pattern is being updated with new settings,
                        // so we don't check conflicts against it
                        break;

                    default:
                        result.Add(p);
                        break;
                }
            }

            return result;
        }


    }
}
