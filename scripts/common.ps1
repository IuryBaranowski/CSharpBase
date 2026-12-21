#requires -Version 7.1
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$env:DOTNET_CLI_UI_LANGUAGE = 'en-US'
$Root = Split-Path -Parent $PSScriptRoot

function Invoke-ProjectDotNet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "The dotnet command failed with exit code $LASTEXITCODE." }
}

function New-LocalSecret {
    [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
}
