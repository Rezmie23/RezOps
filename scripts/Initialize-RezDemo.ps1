[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[A-Za-z0-9_]{1,100}$')]
    [string]$Database
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$web = Join-Path $root 'src\EmployeeLeaveManagement.Web'
$infra = Join-Path $root 'src\EmployeeLeaveManagement.Infrastructure'
$store = Join-Path $root '.local\portfolio'
$file = Join-Path $store "$Database.clixml"
$connection = "Server=(localdb)\MSSQLLocalDB;Database=$Database;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
$people = [ordered]@{
    'RPO-101' = 'jiawei.lim'
    'RPO-102' = 'aina.rahman'
    'RPO-103' = 'ravi.subramaniam'
    'RPO-104' = 'farah.ismail'
    'RPO-105' = 'daniel.tan'
    'RPO-106' = 'harith.omar'
    'RPO-107' = 'kavitha.nair'
    'RPO-108' = 'alyssa.janting'
}

Push-Location $root
$prior = @{}
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'EF tool restore failed.' }
    dotnet ef database update --project $infra --startup-project $web --connection $connection -- --environment Development
    if ($LASTEXITCODE -ne 0) { throw 'Demo database migration failed.' }

    if (Test-Path -LiteralPath $file) {
        $accounts = Import-Clixml -LiteralPath $file
        foreach ($number in $people.Keys) {
            if ($accounts[$number] -isnot [pscredential] -or $accounts[$number].UserName -ne "$($people[$number])@rezpeopleops.example") {
                throw "The protected credential file has an unexpected account for $number."
            }
        }
    }
    else {
        $accounts = @{}
        foreach ($number in $people.Keys) {
            $value = 'Aa1!' + [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
            $accounts[$number] = [pscredential]::new("$($people[$number])@rezpeopleops.example",
                (ConvertTo-SecureString $value -AsPlainText -Force))
        }

        New-Item -ItemType Directory -Path $store -Force | Out-Null
        $accounts | Export-Clixml -LiteralPath $file -NoClobber
    }

    foreach ($number in $people.Keys) {
        $key = "PortfolioDemo__Passwords__$number"
        $prior[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
        [Environment]::SetEnvironmentVariable($key, $accounts[$number].GetNetworkCredential().Password, 'Process')
    }

    dotnet run --project $web --no-launch-profile -- --environment Development "--ConnectionStrings:FlowERP=$connection" --seed-portfolio-demo
    if ($LASTEXITCODE -ne 0) { throw 'Portfolio accounts could not be initialized.' }

    Write-Host "Protected portfolio credentials: $file"
}
finally {
    foreach ($key in $prior.Keys) {
        [Environment]::SetEnvironmentVariable($key, $prior[$key], 'Process')
    }

    Pop-Location
}
