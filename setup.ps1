# PowerShell Setup Script for SimAvn Healthcare Scheduling System
# Run this script to set up the complete database and application

Write-Host "🏥 SimAvn Healthcare Scheduling System Setup" -ForegroundColor Cyan
Write-Host "=" * 50

# Check if PostgreSQL is running
Write-Host "📋 Checking PostgreSQL service..." -ForegroundColor Yellow
$pgService = Get-Service -Name "postgresql*" -ErrorAction SilentlyContinue
if ($pgService) {
    Write-Host "✅ PostgreSQL service found: $($pgService.Name)" -ForegroundColor Green
} else {
    Write-Host "❌ PostgreSQL service not found. Please install PostgreSQL first." -ForegroundColor Red
    exit 1
}

# Check if psql is available
Write-Host "📋 Checking psql command..." -ForegroundColor Yellow
try {
    $psqlVersion = psql --version 2>$null
    Write-Host "✅ psql available: $psqlVersion" -ForegroundColor Green
} catch {
    Write-Host "❌ psql command not found. Please add PostgreSQL bin directory to PATH." -ForegroundColor Red
    exit 1
}

# Database setup
Write-Host "`n🗄️ Database Setup" -ForegroundColor Cyan
Write-Host "Creating database 'SimAvn'..." -ForegroundColor Yellow

# Prompt for postgres password
$pgPassword = Read-Host "Enter PostgreSQL postgres user password" -AsSecureString
$pgPasswordText = [System.Runtime.InteropServices.Marshal]::PtrToStringAuto([System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($pgPassword))

# Set environment variable for password
$env:PGPASSWORD = $pgPasswordText

try {
    # Create database
    Write-Host "Creating database..." -ForegroundColor Yellow
    createdb -U postgres SimAvn 2>$null
    if ($LASTEXITCODE -eq 0) {
        Write-Host "✅ Database 'SimAvn' created successfully" -ForegroundColor Green
    } else {
        Write-Host "⚠️ Database might already exist, continuing..." -ForegroundColor Yellow
    }

    # Run schema script
    Write-Host "Creating database schema..." -ForegroundColor Yellow
    psql -U postgres -d SimAvn -f "database_schema.sql" -q
    if ($LASTEXITCODE -eq 0) {
        Write-Host "✅ Database schema created successfully" -ForegroundColor Green
    } else {
        Write-Host "❌ Failed to create database schema" -ForegroundColor Red
        exit 1
    }

    # Insert sample data
    Write-Host "Inserting sample data..." -ForegroundColor Yellow
    psql -U postgres -d SimAvn -f "sample_data_inserts.sql" -q
    if ($LASTEXITCODE -eq 0) {
        Write-Host "✅ Sample data inserted successfully" -ForegroundColor Green
    } else {
        Write-Host "❌ Failed to insert sample data" -ForegroundColor Red
        exit 1
    }

} finally {
    # Clear password from environment
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}

# Build .NET application
Write-Host "`n🔨 Building .NET Application" -ForegroundColor Cyan
Set-Location "RecurrenceProblemSolution"
dotnet build
if ($LASTEXITCODE -eq 0) {
    Write-Host "✅ Application built successfully" -ForegroundColor Green
} else {
    Write-Host "❌ Failed to build application" -ForegroundColor Red
    exit 1
}

Write-Host "`n🎉 Setup Complete!" -ForegroundColor Green
Write-Host "=" * 50
Write-Host "To run the application:" -ForegroundColor Cyan
Write-Host "  dotnet run" -ForegroundColor White
Write-Host ""
Write-Host "Sample data includes:" -ForegroundColor Cyan
Write-Host "  • Clients: John Smith, Mary Johnson, Test Client, difficult_client" -ForegroundColor White
Write-Host "  • Caregivers: ravi, alice (expired license), michael, sarah" -ForegroundColor White
Write-Host "  • Test 'alice' for compliance conflicts" -ForegroundColor Yellow
Write-Host "  • Test 'ravi' for unavailability conflicts" -ForegroundColor Yellow
Write-Host ""
Write-Host "Database: SimAvn on localhost" -ForegroundColor Cyan
Write-Host "Connection string updated in Program.cs" -ForegroundColor Green