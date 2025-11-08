# Setup Test Database Schema
# This script runs the SQL schema file against the PostgreSQL Test database

$ErrorActionPreference = "Stop"

$dbHost = "localhost"
$dbUser = "postgres"
$dbPassword = "Ninjah2r@123"
$dbName = "Test"
$sqlFile = Join-Path $PSScriptRoot "setup_test_database.sql"

Write-Host "Setting up Test database schema..." -ForegroundColor Cyan
Write-Host "Database: $dbName" -ForegroundColor Yellow
Write-Host "SQL File: $sqlFile" -ForegroundColor Yellow

# Set password environment variable
$env:PGPASSWORD = $dbPassword

try {
    # Find psql executable
    $psqlPath = $null
    $possiblePaths = @(
        "C:\Program Files\PostgreSQL\17\bin\psql.exe",
        "C:\Program Files\PostgreSQL\16\bin\psql.exe",
        "C:\Program Files\PostgreSQL\15\bin\psql.exe",
        "C:\Program Files\PostgreSQL\14\bin\psql.exe",
        "C:\Program Files (x86)\PostgreSQL\17\bin\psql.exe",
        "C:\Program Files (x86)\PostgreSQL\16\bin\psql.exe"
    )
    
    foreach ($path in $possiblePaths) {
        if (Test-Path $path) {
            $psqlPath = $path
            Write-Host "Found psql at: $psqlPath" -ForegroundColor Green
            break
        }
    }
    
    if (-not $psqlPath) {
        # Try to find psql in PATH
        $psqlPath = (Get-Command psql -ErrorAction SilentlyContinue).Source
    }
    
    if (-not $psqlPath) {
        throw "Could not find psql.exe. Please ensure PostgreSQL is installed."
    }
    
    # Run the SQL file
    Write-Host "`nExecuting SQL schema..." -ForegroundColor Cyan
    & $psqlPath -h $dbHost -U $dbUser -d $dbName -f $sqlFile
    
    if ($LASTEXITCODE -eq 0) {
        Write-Host "`n✓ Database schema setup completed successfully!" -ForegroundColor Green
    } else {
        throw "SQL execution failed with exit code: $LASTEXITCODE"
    }
}
catch {
    Write-Host "`n✗ Error: $_" -ForegroundColor Red
    exit 1
}
finally {
    # Clear password environment variable
    Remove-Item Env:\PGPASSWORD -ErrorAction SilentlyContinue
}
