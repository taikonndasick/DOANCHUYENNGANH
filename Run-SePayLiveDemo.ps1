param(
    [string]$PythonExe = 'python',
    [string]$CloudflaredExe = (Join-Path $PSScriptRoot '..\tools\cloudflared\cloudflared-live.exe'),
    [switch]$CheckOnly,
    [string]$ReceivingAccount,
    [string]$ReceivingAccountName,
    [switch]$GenerateWebhookSecret
)
$ErrorActionPreference = 'Stop'
$database = 'QuanLyKTX_SePayLiveDemo_20261214'
Write-Host "LIVE demo database: $database; local web: http://127.0.0.1:5299"
Write-Host 'Only /api/payments/sepay/live will be public. The portal stays local.'
Write-Host 'No migration, database creation, bank login or money transfer is performed by this launcher.'
if (!(Test-Path -LiteralPath $CloudflaredExe)) { throw 'Missing official cloudflared executable.' }
$expectedHash = 'd0e5ea55d46d0d28e5b55029f5a960b08751594634eb75e43652aeeb0082bcba'
if ((Get-FileHash -LiteralPath $CloudflaredExe -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expectedHash) { throw 'cloudflared must match the verified official 2026.12.0 Windows AMD64 release.' }
if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'bin\sepay-live-demo\QuanLyKTX.dll'))) { throw 'Build the Live demo first.' }
if (!(Get-Command $PythonExe -ErrorAction SilentlyContinue)) { throw 'Python not found; supply -PythonExe.' }
if ($CheckOnly) { Write-Host 'Check passed; no key read, no network calls, no database connection.'; return }
Write-Host 'Use a real TPBank account already connected to SePay Live. Do not enter bank passwords or OTP here.'
$account = if ($ReceivingAccount) { $ReceivingAccount.Trim() } else { (Read-Host 'TPBank receiving account number').Trim() }
$accountName = if ($ReceivingAccountName) { $ReceivingAccountName.Trim() } else { (Read-Host 'Receiving account holder name, exactly as bank shows').Trim() }
if ($account -notmatch '\A[0-9]{6,30}\z' -or $account -match '\A0+[01]\z' -or $account -eq '000000123456') { throw 'Enter a real receiving account number.' }
if (!$accountName -or $accountName.Length -gt 100 -or $accountName -match '[\r\n]') { throw 'Invalid account holder name.' }
$secureKey = $null
if (!$GenerateWebhookSecret) {
    $secureKey = Read-Host 'HMAC secret from your SePay LIVE webhook, 32-200 characters (hidden)' -AsSecureString
}
$pointer = [IntPtr]::Zero
$previous = @{}
$values = @{
    'ConnectionStrings__DefaultConnection' = "Server=TAIKONN\SQLEXPRESS;Database=$database;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
    'ASPNETCORE_ENVIRONMENT' = 'Development'
    'SePay__Enabled' = 'true'
    'SePay__Mode' = 'Live'
    'SePay__AuthenticationMode' = 'Hmac'
    'SePay__LiveConfirmed' = 'true'
    'SePay__AllowedDatabase' = $database
    'SePay__BankCode' = 'TPB'
    'SePay__Gateway' = 'TPBank'
    'SePay__AccountNumber' = $account
    'SePay__AccountName' = $accountName
    'SePay__WebhookKey' = ''
    'Gemini__Enabled' = 'false'
    'Logging__LogLevel__Default' = 'Warning'
    'Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command' = 'Warning'
    'KTX_CLOUDFLARED' = (Resolve-Path -LiteralPath $CloudflaredExe).Path
}
try {
    if ($GenerateWebhookSecret) {
        $values['SePay__WebhookKey'] = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
        Write-Host 'Copy the following key into SePay Live > HMAC-SHA256 > Secret Key:'
        Write-Host $values['SePay__WebhookKey']
    } else {
        $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureKey)
        $values['SePay__WebhookKey'] = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    }
    if ($values['SePay__WebhookKey'] -notmatch '\A[\x21-\x7E]{32,200}\z') { throw 'Use a 32-200 character ASCII secret without spaces. No key is printed.' }
    foreach ($name in $values.Keys) {
        $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
        [Environment]::SetEnvironmentVariable($name, $values[$name], 'Process')
    }
    & $PythonExe -X utf8 (Join-Path $PSScriptRoot 'tools\payments\run_live_demo.py')
    if ($LASTEXITCODE -ne 0) { throw 'Live demo stopped before completion; see the local status above.' }
} finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
    if ($pointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer) }
    $values['SePay__WebhookKey'] = $null
    if ($secureKey) { $secureKey.Dispose() }
}
