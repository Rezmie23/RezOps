[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[A-Za-z0-9_]{1,100}$')]
    [string]$Database,

    [ValidatePattern('^[^;=]+$')]
    [string]$Server = '(localdb)\MSSQLLocalDB',

    [ValidateRange(1024, 65535)]
    [int]$Port = 5281
)

$ErrorActionPreference = 'Stop'
$web = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\EmployeeLeaveManagement.Web'
$url = "http://127.0.0.1:$Port"
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    throw "Port $Port already has a listener. If RezOps is running there, reopen $url. To replace a running development session, stop it with Ctrl+C in the terminal that started it."
}

$connection = "Server=$Server;Database=$Database;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
Write-Host "Opening the RezOps workspace at $url using database $Database."
dotnet run --project $web --launch-profile EmployeeLeaveManagement -- --urls $url "--ConnectionStrings:FlowERP=$connection"
if ($LASTEXITCODE -ne 0) {
    throw 'The web application could not start. Check the error above.'
}
