$ErrorActionPreference = 'Stop'
$settings = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'appsettings.json') -Raw | ConvertFrom-Json
$connection = $settings.ConnectionStrings.DefaultConnection
if ($connection -notmatch '(?i)(Database|Initial Catalog)\s*=\s*[^;]+') { throw 'Database name not found in connection string.' }
$testConnection = [regex]::Replace($connection, '(?i)(Database|Initial Catalog)\s*=\s*[^;]+', 'Database=QuanLyKTX_Test_20261202_A7F3')
$previous = $env:ConnectionStrings__DefaultConnection
try {
    $env:ConnectionStrings__DefaultConnection = $testConnection
    Write-Host 'TEST DATABASE: QuanLyKTX_Test_20261202_A7F3'
    Push-Location $PSScriptRoot
    try { dotnet run --no-restore --launch-profile http }
    finally { Pop-Location }
} finally {
    $env:ConnectionStrings__DefaultConnection = $previous
}
