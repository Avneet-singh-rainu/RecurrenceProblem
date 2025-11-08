import os

files = [
    r'c:\Users\avnee\source\repos\RecurrenceProblem\Scheduling.API.IntegrationTests\ConflictDetectionServiceTests.cs',
    r'c:\Users\avnee\source\repos\RecurrenceProblem\Scheduling.API.IntegrationTests\ScheduleInsertFlowTests.cs'
]

replacements = {
    'RecurrenceRule = "1 1111100"': 'RecurrenceRule = "3 1 23456"',
    'RecurrenceRule = "1 1111111"': 'RecurrenceRule = "2 1 0"',
    'RecurrenceRule = "1 0101000"': 'RecurrenceRule = "3 1 35"',
    'RecurrenceRule = "1 1010100"': 'RecurrenceRule = "3 1 246"',
    'RecurrenceRule = "1 0000011"': 'RecurrenceRule = "3 1 67"',
    'RecurrenceRule = "1 1010101"': 'RecurrenceRule = "2 2 0"',
    'RecurrenceRule = "1 1"': 'RecurrenceRule = "2 1 0"',
}

for file in files:
    print(f"Processing {file}...")
    with open(file, 'r', encoding='utf-8') as f:
        content = f.read()
    
    for old, new in replacements.items():
        count = content.count(old)
        if count > 0:
            content = content.replace(old, new)
            print(f"  Replaced {count} occurrences of '{old}'")
    
    with open(file, 'w', encoding='utf-8') as f:
        f.write(content)
    print(f"  Completed {file}\n")

print("All replacements completed successfully!")
