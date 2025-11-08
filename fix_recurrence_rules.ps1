# Fix recurrence rules in test files
$files = @(
    "c:\Users\avnee\source\repos\RecurrenceProblem\Scheduling.API.IntegrationTests\ConflictDetectionServiceTests.cs",
    "c:\Users\avnee\source\repos\RecurrenceProblem\Scheduling.API.IntegrationTests\ScheduleInsertFlowTests.cs"
)

$replacements = @{
    'RecurrenceRule = "1 1111100"' = 'RecurrenceRule = "3 1 23456"'
    'RecurrenceRule = "1 1111111"' = 'RecurrenceRule = "2 1 0"'
    'RecurrenceRule = "1 0101000"' = 'RecurrenceRule = "3 1 35"'
    'RecurrenceRule = "1 1010100"' = 'RecurrenceRule = "3 1 246"'
    'RecurrenceRule = "1 0000011"' = 'RecurrenceRule = "3 1 67"'
    'RecurrenceRule = "1 1010101"' = 'RecurrenceRule = "2 2 0"'
    'RecurrenceRule = "1 1"' = 'RecurrenceRule = "2 1 0"'
}

foreach ($file in $files) {
    Write-Host "Processing $file..."
    $content = Get-Content $file -Raw
    
    foreach ($old in $replacements.Keys) {
        $new = $replacements[$old]
        $content = $content -replace [regex]::Escape($old), $new
    }
    
    Set-Content $file $content -NoNewline
    Write-Host "  Completed $file"
}

Write-Host "All replacements completed successfully!"
