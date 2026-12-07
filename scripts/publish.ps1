# Publie l'executable autonome (single-file, self-contained) pour les RID de l'ADR-0002.
# Usage : scripts/publish.ps1 [-Rids win-x64,linux-x64]
param([string[]]$Rids = @('osx-arm64', 'osx-x64', 'linux-x64', 'linux-arm64', 'win-x64'))
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

Push-Location src/DataDico.Web
try {
    npm ci; if ($LASTEXITCODE) { throw 'npm ci a echoue' }
    npm run build; if ($LASTEXITCODE) { throw 'npm run build a echoue' }
} finally { Pop-Location }

foreach ($rid in $Rids) {
    Write-Host "==> $rid"
    dotnet publish src/DataDico/DataDico.csproj -c Release -r $rid -p:BuildWeb=false -o "artifacts/publish/$rid"
    if ($LASTEXITCODE) { throw "dotnet publish $rid a echoue" }
}
