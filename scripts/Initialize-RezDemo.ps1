[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[A-Za-z0-9_]{1,100}$')]
    [string]$Database,

    [ValidatePattern('^[^;=]+$')]
    [string]$Server = '(localdb)\MSSQLLocalDB'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$web = Join-Path $root 'src\EmployeeLeaveManagement.Web'
$infra = Join-Path $root 'src\EmployeeLeaveManagement.Infrastructure'
$store = Join-Path $root '.local\portfolio'
$file = Join-Path $store "$Database.clixml"
$pendingFile = "$file.pending"
$connection = "Server=$Server;Database=$Database;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
$people = [ordered]@{
    'RPO-101' = 'jiawei.lim'
    'RPO-102' = 'aina.rahman'
    'RPO-103' = 'ravi.subramaniam'
    'RPO-104' = 'farah.ismail'
    'RPO-105' = 'daniel.tan'
    'RPO-106' = 'harith.omar'
    'RPO-107' = 'kavitha.nair'
    'RPO-108' = 'alyssa.janting'
    'RPO-109' = 'meilin.wong'
    'RPO-110' = 'izzat.azman'
    'RPO-111' = 'nithya.krishnan'
    'RPO-112' = 'hakim.yusof'
    'RPO-113' = 'izzati.awang'
}

Push-Location $root
$prior = @{}
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'EF tool restore failed.' }
    dotnet restore $web
    if ($LASTEXITCODE -ne 0) { throw 'Project dependency restore failed.' }
    dotnet ef database update --project $infra --startup-project $web --connection $connection -- --environment Development
    if ($LASTEXITCODE -ne 0) { throw 'Demo database migration failed.' }

    $savedAccounts = if (Test-Path -LiteralPath $pendingFile) { $pendingFile } else { $file }
    $accounts = if (Test-Path -LiteralPath $savedAccounts) { Import-Clixml -LiteralPath $savedAccounts } else { @{} }
    $added = $false
    foreach ($number in $people.Keys) {
        if (!$accounts.ContainsKey($number)) {
            $added = $true
            $value = 'Aa1!' + [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
            $accounts[$number] = [pscredential]::new("$($people[$number])@rezpeopleops.example",
                (ConvertTo-SecureString $value -AsPlainText -Force))
        }
        elseif ($accounts[$number] -isnot [pscredential] -or $accounts[$number].UserName -ne "$($people[$number])@rezpeopleops.example") {
            throw "The protected credential file has an unexpected account for $number."
        }
    }

    if ($added) {
        New-Item -ItemType Directory -Path $store -Force | Out-Null
        $candidate = "$pendingFile.$([guid]::NewGuid().ToString('N'))"
        $accounts | Export-Clixml -LiteralPath $candidate -NoClobber
        if (Test-Path -LiteralPath $pendingFile) {
            [IO.File]::Replace($candidate, $pendingFile, [NullString]::Value)
        }
        else {
            [IO.File]::Move($candidate, $pendingFile)
        }
    }

    foreach ($number in $people.Keys) {
        $key = "PortfolioDemo__Passwords__$number"
        $prior[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
        [Environment]::SetEnvironmentVariable($key, $accounts[$number].GetNetworkCredential().Password, 'Process')
    }

    dotnet run --project $web --no-launch-profile -- --environment Development "--ConnectionStrings:FlowERP=$connection" --seed-portfolio-demo
    if ($LASTEXITCODE -ne 0) { throw 'Portfolio accounts could not be initialized.' }

    if (Test-Path -LiteralPath $pendingFile) {
        if (Test-Path -LiteralPath $file) {
            [IO.File]::Replace($pendingFile, $file, [NullString]::Value)
        }
        else {
            [IO.File]::Move($pendingFile, $file)
        }
    }

    Write-Host "Protected portfolio credentials: $file"
}
finally {
    foreach ($key in $prior.Keys) {
        [Environment]::SetEnvironmentVariable($key, $prior[$key], 'Process')
    }

    Pop-Location
}
