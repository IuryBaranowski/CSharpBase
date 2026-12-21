param([Parameter(Mandatory)][ValidatePattern('^[A-Za-z][A-Za-z0-9_]*$')][string]$Name)
. "$PSScriptRoot/common.ps1"
Push-Location $Root
try {
    Invoke-ProjectDotNet ef migrations add $Name --project Repository --startup-project Api
}
finally { Pop-Location }
