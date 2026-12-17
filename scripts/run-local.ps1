# Runs the Aegis API locally against a LOCAL SQL Server database.
#
# Why: .NET user secrets may contain the hosted (production) connection string,
# and they override appsettings.json. This script sets the connection string as
# a process-level environment variable, which takes precedence over user secrets
# for this run only. Nothing is written to user secrets or appsettings.
#
# Usage (from the repository root):
#   .\scripts\run-local.ps1                       # uses AegisDB on localhost\SQLEXPRESS
#   .\scripts\run-local.ps1 -Database AegisDB_UpgradeTest
#   .\scripts\run-local.ps1 -Migrate              # apply pending migrations to the LOCAL database first
param(
    [string]$Server = 'localhost\SQLEXPRESS',
    [string]$Database = 'AegisDB',
    [switch]$Migrate
)

$ErrorActionPreference = 'Stop'
$connection = "Server=$Server;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True;"
$env:ConnectionStrings__DefaultConnection = $connection

$apiDir = Join-Path $PSScriptRoot '..\Aegis.Api'
Push-Location $apiDir
try {
    if ($Migrate) {
        Write-Host "Applying migrations to $Database on $Server ..."
        dotnet ef database update --connection $connection
    }
    Write-Host "Starting Aegis API on http://localhost:5283 using $Database on $Server"
    dotnet run --launch-profile http
}
finally {
    Pop-Location
}
