param([switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
$settings = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'appsettings.json') -Raw | ConvertFrom-Json
$testDatabase = 'QuanLyKTX_Test_20261202_A7F3'
$originalConnection = $settings.ConnectionStrings.DefaultConnection
if ($originalConnection -notmatch '(?i)(Database|Initial Catalog)\s*=\s*[^;]+') { throw 'No database in connection.' }
$testConnection = [regex]::Replace($originalConnection, '(?i)(Database|Initial Catalog)\s*=\s*[^;]+', 'Database=QuanLyKTX_Test_20261202_A7F3')
# Validate the ACTUAL serialized string passed to EF, not the PowerShell object adapter.
$parsed = [System.Data.Common.DbConnectionStringBuilder]::new()
$parsed.ConnectionString = $testConnection
$serializedDatabase = [regex]::Match($parsed.ConnectionString, '(?i)(?:^|;)\s*(?:Database|Initial Catalog)\s*=\s*([^;]+)').Groups[1].Value
if (-not $testConnection.Contains('Database=QuanLyKTX_Test_20261202_A7F3;') -or
    $testConnection.Contains('Database=QuanLyKTX_Rebuild_DB') -or
    $serializedDatabase -cne $testDatabase) { throw 'Unexpected serialized database target.' }
Write-Host "Only updating TEST database: $testDatabase"
if ($CheckOnly) { Write-Host 'Serialized connection target validated; no database connection opened.'; return }
Push-Location $PSScriptRoot
try {
    dotnet ef database update 20261202150524_ManageKnowledgeContent --no-build --connection $testConnection
    if ($LASTEXITCODE -ne 0) { throw 'Test database migration failed.' }
} finally { Pop-Location }
