[CmdletBinding()]
param([switch]$Postgres)
. "$PSScriptRoot/common.ps1"
Push-Location $Root
try {
    Invoke-ProjectDotNet tool restore
    Invoke-ProjectDotNet restore
    Invoke-ProjectDotNet build --configuration Release --no-restore
    Invoke-ProjectDotNet format whitespace --verify-no-changes --no-restore
    Invoke-ProjectDotNet ef migrations has-pending-model-changes --project Repository --startup-project Api --configuration Release --no-build
    Invoke-ProjectDotNet run --file checks/Smoke.cs
    if ($Postgres) { Invoke-ProjectDotNet run --file checks/Postgres.cs }
}
finally { Pop-Location }
