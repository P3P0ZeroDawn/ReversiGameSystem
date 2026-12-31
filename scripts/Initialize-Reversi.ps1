#Requires -Version 5.1
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repositoryDirectory = Split-Path -Parent $PSScriptRoot
$serverSettingsPath = Join-Path $repositoryDirectory '.env.server'
$clientSettingsPath = Join-Path $repositoryDirectory '.env.client'

function Read-Setting {
    param([string]$Prompt, [string]$DefaultValue = '')

    $value = Read-Host "$Prompt [$DefaultValue]"
    if ([string]::IsNullOrWhiteSpace($value)) {
        $value = $DefaultValue
    }
    if ([string]::IsNullOrWhiteSpace($value) -or $value -match '[\r\n]') {
        throw "A nonempty single-line value is required for $Prompt."
    }
    return $value.Trim()
}

function Read-Secret {
    param([string]$Prompt)

    $secureValue = Read-Host $Prompt -AsSecureString
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureValue)
    try {
        $value = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
        if ([string]::IsNullOrWhiteSpace($value) -or $value -match '[\r\n]') {
            throw 'A nonempty single-line secret is required.'
        }
        return $value
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
        $secureValue.Dispose()
    }
}

function Write-PrivateSettings {
    param([string]$Path, [string[]]$Lines)

    $stream = [IO.File]::Open($Path, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
    try {
        $permissions = New-Object Security.AccessControl.FileSecurity
        $permissions.SetAccessRuleProtection($true, $false)
        $owner = [Security.Principal.WindowsIdentity]::GetCurrent().User
        $permissions.SetOwner($owner)
        foreach ($identity in @($owner.Value, 'S-1-5-18', 'S-1-5-32-544')) {
            $principal = New-Object Security.Principal.SecurityIdentifier($identity)
            $rule = New-Object Security.AccessControl.FileSystemAccessRule(
                $principal, 'FullControl', 'Allow')
            $permissions.AddAccessRule($rule)
        }
        Set-Acl -LiteralPath $Path -AclObject $permissions
        $encoding = New-Object Text.UTF8Encoding($false)
        $quotedLines = foreach ($line in $Lines) {
            $separator = $line.IndexOf('=')
            $line.Substring(0, $separator + 1) + '"' + $line.Substring($separator + 1) + '"'
        }
        $bytes = $encoding.GetBytes(($quotedLines -join [Environment]::NewLine))
        $stream.Write($bytes, 0, $bytes.Length)
    }
    finally {
        $stream.Dispose()
    }
}

function Set-ServerFirewallRule {
    param([string]$RepositoryDirectory)

    $configPath = Join-Path $RepositoryDirectory 'src/ReversiGameSystem.Server.Host/App.config'
    [xml]$configuration = [IO.File]::ReadAllText($configPath)
    $addressNodes = $configuration.SelectNodes(
        '/configuration/system.serviceModel/services/service/host/baseAddresses/add')
    $addresses = $addressNodes | ForEach-Object { $_.GetAttribute('baseAddress') }
    $ports = @($addresses | ForEach-Object { ([Uri]$_).Port } | Sort-Object -Unique)
    if ($ports.Count -eq 0 -or @($ports | Where-Object { $_ -lt 1 }).Count -ne 0) {
        throw 'No valid WCF listening ports were found in the server configuration.'
    }
    $programPath = Join-Path $RepositoryDirectory (
        'src/ReversiGameSystem.Server.Host/bin/Release/net472/' +
        'ReversiGameSystem.Server.Host.exe')
    $ruleName = 'ReversiGameSystem.Server.Lan'
    $existingRule = Get-NetFirewallRule -PolicyStore PersistentStore |
        Where-Object { $_.Name -eq $ruleName }
    $parameters = @{
        Name = $ruleName
        Direction = 'Inbound'
        Action = 'Allow'
        Enabled = 'True'
        Profile = @('Private', 'Domain')
        Protocol = 'TCP'
        LocalPort = @($ports | ForEach-Object { $_.ToString() })
        RemoteAddress = 'LocalSubnet'
        Program = $programPath
        EdgeTraversalPolicy = 'Block'
        PolicyStore = 'PersistentStore'
    }
    if ($existingRule) {
        $parameters.NewDisplayName = 'Reversi Game System - LAN server'
        Set-NetFirewallRule @parameters | Out-Null
    }
    else {
        $parameters.DisplayName = 'Reversi Game System - LAN server'
        New-NetFirewallRule @parameters | Out-Null
    }
    Write-Host "LAN firewall rule configured for TCP ports: $($ports -join ', ')."
}

if ((Test-Path -LiteralPath $serverSettingsPath) -or
    (Test-Path -LiteralPath $clientSettingsPath)) {
    throw 'Configuration already exists. Use a separate checkout for a fresh installation.'
}

$enableLan = Read-Setting 'Allow players from this local network? Y/N' 'N'
if ($enableLan -notin @('Y', 'N')) {
    throw 'Choose Y for LAN access or N for local-only play.'
}
if ($enableLan -eq 'Y') {
    $principal = New-Object Security.Principal.WindowsPrincipal(
        [Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'LAN setup requires running PowerShell as administrator. No changes were made.'
    }
    Get-Command New-NetFirewallRule -ErrorAction Stop | Out-Null
}

Get-Command dotnet -ErrorAction Stop | Out-Null
foreach ($solution in @('ReversiGameSystem.Server.slnx', 'ReversiGameSystem.Client.slnx')) {
    dotnet build (Join-Path $repositoryDirectory $solution) --configuration Release
    if ($LASTEXITCODE -ne 0) {
        throw ('Build failed. Install the SDK and .NET Framework targeting packs ' +
            'required by the project.')
    }
}

$sqlInstance = Read-Setting 'SQL Server instance' '.'
$databaseName = Read-Setting 'New database name' 'ReversiGameSystem'
$loginName = Read-Setting 'New application SQL login' 'reversi_app_login'
foreach ($identifier in @($databaseName, $loginName)) {
    if ($identifier -notmatch '^[A-Za-z][A-Za-z0-9_]{0,99}$') {
        throw ('Database and login names must use letters, digits and underscores, ' +
            'starting with a letter.')
    }
}
$applicationPassword = Read-Secret 'New application SQL password'
if ($applicationPassword -cne (Read-Secret 'Repeat application SQL password')) {
    throw 'The application passwords do not match.'
}
if ($applicationPassword.Length -gt 128) {
    throw 'SQL login passwords cannot exceed 128 characters.'
}
$serverHost = Read-Setting 'Game server hostname or IP' 'localhost'
if ([Uri]::CheckHostName($serverHost) -eq [UriHostNameType]::Unknown) {
    throw 'Supply a hostname or IP without a scheme, port or path.'
}
$mailHost = Read-Setting 'SMTP host'
if ([Uri]::CheckHostName($mailHost) -eq [UriHostNameType]::Unknown) {
    throw 'Supply an SMTP hostname or IP without a scheme, port or path.'
}
$mailPort = Read-Setting 'SMTP port' '587'
if ($mailPort -notmatch '^\d+$' -or [int]$mailPort -notin 1..65535) {
    throw 'SMTP port must be between 1 and 65535.'
}
$mailSecurity = Read-Setting 'SMTP security: StartTls or Tls' 'StartTls'
if ($mailSecurity -notin @('StartTls', 'Tls')) {
    throw 'SMTP security must be StartTls or Tls.'
}
$mailUsername = Read-Setting 'SMTP username'
$mailPassword = Read-Secret 'SMTP password or application password'
$mailAddress = Read-Setting 'Sender email address'
$parsedAddress = New-Object Net.Mail.MailAddress($mailAddress)
if ($parsedAddress.Address -ne $mailAddress) {
    throw 'Supply only the sender email address.'
}
$mailName = Read-Setting 'Sender display name' 'Reversi'

$adminConnection = New-Object Data.SqlClient.SqlConnectionStringBuilder
$adminConnection['Data Source'] = $sqlInstance
$adminConnection['Initial Catalog'] = 'master'
$adminConnection['Integrated Security'] = $true
$adminConnection['Application Name'] = 'Reversi installation'
$connection = New-Object Data.SqlClient.SqlConnection($adminConnection.ConnectionString)
try {
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandText = "SELECT CONVERT(int, SERVERPROPERTY('IsIntegratedSecurityOnly'))"
    if ([int]$command.ExecuteScalar() -ne 0) {
        throw 'Enable SQL Server mixed authentication and restart SQL Server before installing.'
    }
    $command.CommandTimeout = 120
    $scriptPath = Join-Path $repositoryDirectory 'database/CreateDatabaseSchema.sql'
    $sql = [IO.File]::ReadAllText($scriptPath)
    $passwordHex = [BitConverter]::ToString(
        [Text.Encoding]::Unicode.GetBytes($applicationPassword)).Replace('-', '')
    $sql = $sql.Replace('ReversiGameSystem', $databaseName)
    $sql = $sql.Replace('reversi_app_login', $loginName)
    $sql = $sql.Replace('$(ReversiLoginPasswordHex)', $passwordHex)
    $sql = $sql -replace '(?m)^:ON ERROR EXIT\s*$', ''
    foreach ($batch in [regex]::Split($sql, '(?im)^GO\s*$')) {
        if (-not [string]::IsNullOrWhiteSpace($batch)) {
            $command.CommandText = $batch
            $command.ExecuteNonQuery() | Out-Null
        }
    }

    $applicationConnection = New-Object Data.SqlClient.SqlConnectionStringBuilder
    $applicationConnection['Data Source'] = $sqlInstance
    $applicationConnection['Initial Catalog'] = $databaseName
    $applicationConnection['User ID'] = $loginName
    $applicationConnection['Password'] = $applicationPassword
    $applicationConnection['MultipleActiveResultSets'] = $true
    $probe = New-Object Data.SqlClient.SqlConnection($applicationConnection.ConnectionString)
    try {
        $probe.Open()
    }
    finally {
        $probe.Dispose()
    }
    $secretBytes = New-Object byte[] 32
    $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $generator.GetBytes($secretBytes)
    }
    finally {
        $generator.Dispose()
    }
    $serverSettings = @(
        "REVERSI_DB_CONNECTION_STRING=$($applicationConnection.ConnectionString)"
        "REVERSI_VERIFICATION_SECRET=$([Convert]::ToBase64String($secretBytes))"
        "REVERSI_MAIL_HOST=$mailHost"
        "REVERSI_MAIL_PORT=$mailPort"
        "REVERSI_MAIL_SECURITY=$mailSecurity"
        "REVERSI_MAIL_USERNAME=$mailUsername"
        "REVERSI_MAIL_PASSWORD=$mailPassword"
        "REVERSI_MAIL_FROM_ADDRESS=$mailAddress"
        "REVERSI_MAIL_FROM_NAME=$mailName"
    )
    Write-PrivateSettings $serverSettingsPath $serverSettings
    Write-PrivateSettings $clientSettingsPath @("REVERSI_SERVER_HOST=$serverHost")
    if ($enableLan -eq 'Y') {
        Set-ServerFirewallRule $repositoryDirectory
    }
    Write-Host ('Installation complete. Start the server, then the client, ' +
        'from Release output or Visual Studio.')
    Write-Host 'SMTP credentials are configured; verify delivery with account registration.'
}
finally {
    if ($command) {
        $command.Dispose()
    }
    $connection.Dispose()
    $applicationPassword = $null
    $mailPassword = $null
    $passwordHex = $null
    $sql = $null
    $serverSettings = $null
    if ($secretBytes) {
        [Array]::Clear($secretBytes, 0, $secretBytes.Length)
    }
}
