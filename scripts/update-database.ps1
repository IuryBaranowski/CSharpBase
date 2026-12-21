[CmdletBinding(SupportsShouldProcess, ConfirmImpact='High')]
param()
. "$PSScriptRoot/common.ps1"
Push-Location $Root
try {
    if ($PSCmdlet.ShouldProcess('PostgreSQL database for the current environment', 'Apply migrations')) {
        Invoke-ProjectDotNet ef database update --project Repository --startup-project Api
    }
}
finally { Pop-Location }
