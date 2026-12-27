param(
    [string]$TestAccount = '000000123456',
    [string]$TestAccountName = 'KTX TEST ONLY',
    [ValidateSet('ApiKey','Hmac')][string]$AuthenticationMode = 'Hmac',
    [ValidateRange(1024,65535)][int]$Port = 5303,
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
if ($TestAccount -notmatch '\A[0-9]{6,30}\z') { throw 'Use the account number created in SePay TEST mode.' }
$database = 'QuanLyKTX_SePayTest_Acceptance34'
Write-Host "Database: $database (isolated sandbox only)"
Write-Host "Web: http://localhost:$Port"
Write-Host "Webhook path: /api/payments/sepay/test; authentication: $AuthenticationMode; JSON body; incoming transfers."
Write-Host 'No real transfer or original database migration is performed by this launcher.'
if ($CheckOnly) { return }
$secureKey = Read-Host 'Enter webhook secret configured in SePay TEST mode (hidden)' -AsSecureString
$pointer = [IntPtr]::Zero
$previous = @{}
$values = @{
    'ConnectionStrings__DefaultConnection' = "Server=TAIKONN\SQLEXPRESS;Database=$database;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
    'ASPNETCORE_ENVIRONMENT' = 'Development'
    'Gemini__Enabled' = 'false'
    'SePay__Enabled' = 'true'
    'SePay__Mode' = 'Test'
    'SePay__AuthenticationMode' = $AuthenticationMode
    'SePay__LiveConfirmed' = 'false'
    'SePay__AllowedDatabase' = $database
    'SePay__BankCode' = 'TPB'
    'SePay__Gateway' = 'TPBank'
    'SePay__AccountNumber' = $TestAccount
    'SePay__AccountName' = $TestAccountName
    'SePay__WebhookKey' = ''
}
try {
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureKey)
    $values['SePay__WebhookKey'] = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    if ($values['SePay__WebhookKey'].Length -lt 32 -or $values['SePay__WebhookKey'].Length -gt 200) { throw 'Use a random webhook key of 32-200 characters. No key value is printed.' }
    foreach ($name in $values.Keys) {
        $previous[$name] = [Environment]::GetEnvironmentVariable($name,'Process')
        [Environment]::SetEnvironmentVariable($name,$values[$name],'Process')
    }
    Push-Location $PSScriptRoot
    try { dotnet run --configuration Release --no-restore --no-launch-profile --urls "http://localhost:$Port" }
    finally { Pop-Location }
} finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name,$previous[$name],'Process') }
    if ($pointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer) }
    $values['SePay__WebhookKey'] = $null
    $secureKey.Dispose()
}
