[CmdletBinding()]
param([switch]$Docker)
. "$PSScriptRoot/common.ps1"

Push-Location $Root
try {
    if ($Docker) {
        if (Test-Path -LiteralPath .env) { throw "The .env file already exists. No values were changed." }
        $password = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
        $content = "POSTGRES_PASSWORD=$password`nJWT_KEY=$(New-LocalSecret)"
        New-Item -Path .env -ItemType File -Value $content | Out-Null
        if (!$IsWindows) { chmod 600 .env }
        Write-Host "Created the local .env file. Run docker compose up -d --build."
        return
    }
    $version = Invoke-ProjectDotNet --version
    if ($version -notmatch '^11\.0\.') { throw "Install the .NET 11 SDK." }
    Invoke-ProjectDotNet tool restore
    if (!(Test-Path -LiteralPath Local.Secrets.props)) {
        $id = [guid]::NewGuid()
        New-Item -ItemType File -Path Local.Secrets.props -Value "<Project><PropertyGroup><UserSecretsId>$id</UserSecretsId></PropertyGroup></Project>" | Out-Null
        Write-Host "Created a unique local secrets ID. Existing secrets remain in their original store."
    }
    Invoke-ProjectDotNet restore
    $keys = @(Invoke-ProjectDotNet user-secrets list --project Api | ForEach-Object { ($_ -split ' = ', 2)[0] })
    $values = @{}
    if ('ConnectionStrings:Default' -notin $keys) {
        $conn = Read-Host 'Development PostgreSQL connection string' -MaskInput
        if ([string]::IsNullOrWhiteSpace($conn)) { throw "Enter a connection string." }
        $values['ConnectionStrings:Default'] = $conn
    }
    if ('Jwt:Key' -notin $keys) { $values['Jwt:Key'] = New-LocalSecret }
    if ($values.Count) {
        $values | ConvertTo-Json -Compress | dotnet user-secrets set --project Api
        if ($LASTEXITCODE) { throw "Could not save user secrets." }
    }
    Invoke-ProjectDotNet build --no-restore
    Write-Host 'Setup complete. No migrations were applied.'
}
finally { Pop-Location }
