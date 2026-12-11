param(
    [int[]]$PublicKnowledgeIds = @(),
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
$model = 'gemini-3.1-flash-lite'
if (@($PublicKnowledgeIds | Where-Object { $_ -le 0 }).Count -gt 0) { throw 'Article IDs must be positive.' }
$ids = @($PublicKnowledgeIds | Sort-Object -Unique)
if ($ids.Count -gt 30) { throw 'Select at most 30 reviewed public articles for this demo.' }
if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'Run-Test.ps1'))) { throw 'Missing TEST launcher.' }
Write-Host "Model: $model"
Write-Host 'Database: QuanLyKTX_Test_20261202_A7F3 (via Run-Test.ps1)'
Write-Host 'Application limits: 3 requests/minute, 30 requests/day; no automatic retries or model switching.'
Write-Host "Public article IDs selected: $($ids.Count). Each article must also be approved and marked public in the editor."
if ($CheckOnly) { Write-Host 'Check only: no key read, no network calls, no database connection.'; return }

Write-Host 'Check your AI Studio project is on Free tier before continuing.'
Write-Host 'The application cannot verify billing status or guarantee zero charges on a paid project.'
if ((Read-Host 'Type FREE after checking, or press Enter to cancel') -cne 'FREE') { Write-Host 'Cancelled.'; return }
$secureKey = Read-Host 'Paste Gemini API key (hidden; do not send it to chat)' -AsSecureString
$pointer = [IntPtr]::Zero
$previous = @{}
$names = @('Gemini__ApiKey','Gemini__Model','Gemini__Enabled','Gemini__FreeTierConfirmed',
    'Gemini__RequestsPerMinute','Gemini__RequestsPerDay','Gemini__PublicKnowledgeIds')
$existingIds = @(Get-ChildItem Env: | Where-Object { $_.Name -like 'Gemini__PublicKnowledgeIds__*' })
$names += @($existingIds | ForEach-Object Name)
for ($i=0; $i -lt $ids.Count; $i++) { $names += "Gemini__PublicKnowledgeIds__$i" }
$names = @($names | Sort-Object -Unique)
foreach ($name in $names) { $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
try {
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureKey)
    $apiKey = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer).Trim()
    if ($apiKey -cnotmatch '\A[a-zA-Z0-9._-]{1,300}\z') { throw 'Key format invalid; no key value will be printed.' }
    foreach ($name in @($names | Where-Object { $_ -like 'Gemini__PublicKnowledgeIds*' })) {
        [Environment]::SetEnvironmentVariable($name, $null, 'Process')
    }
    $env:Gemini__ApiKey = $apiKey
    $env:Gemini__Model = $model
    $env:Gemini__Enabled = 'true'
    $env:Gemini__FreeTierConfirmed = 'true'
    $env:Gemini__RequestsPerMinute = '3'
    $env:Gemini__RequestsPerDay = '30'
    for ($i=0; $i -lt $ids.Count; $i++) {
        [Environment]::SetEnvironmentVariable("Gemini__PublicKnowledgeIds__$i", [string]$ids[$i], 'Process')
    }
    Write-Host 'Starting TEST app. The key is only passed through this process environment; no key file is written.'
    & (Join-Path $PSScriptRoot 'Run-Test.ps1')
} finally {
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
    if ($pointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer) }
    $apiKey = $null
    $secureKey.Dispose()
}
