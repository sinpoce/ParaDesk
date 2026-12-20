#Requires -Version 5.1
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:GITHUB_EVENT_NAME -ne 'push' -or $env:GITHUB_REF -ne 'refs/heads/main') {
    throw 'Release publishing requires a push to main in GitHub Actions.'
}
$releaseRoot = Split-Path -Parent $PSScriptRoot
[xml]$project = Get-Content -LiteralPath (Join-Path $releaseRoot 'src/ParaDesk.App/ParaDesk.App.csproj') -Raw
$version = [string]($project.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1)
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid release version: $version" }
$tag = "v$version"
$notes = Join-Path $releaseRoot 'RELEASE_NOTES.md'
if ((Get-Content -LiteralPath $notes -TotalCount 1).Trim() -ne "# $version") { throw 'Release notes version mismatch.' }
$existingJson = & gh release view $tag --repo $env:GITHUB_REPOSITORY --json isDraft,targetCommitish 2>$null
$exists = $LASTEXITCODE -eq 0
if ($exists) {
    $existing = $existingJson | ConvertFrom-Json
    if (-not $existing.isDraft) { Write-Host "$tag already published; skipping."; exit 0 }
    if ($existing.targetCommitish -ne $env:GITHUB_SHA) { throw 'Existing draft targets another commit.' }
}

# Pin both the installer version and its official GitHub asset digest.
$compilerInstaller = Join-Path $env:RUNNER_TEMP 'innosetup-7.1.1-x64.exe'
Invoke-WebRequest 'https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe' -OutFile $compilerInstaller
if ((Get-FileHash -LiteralPath $compilerInstaller -Algorithm SHA256).Hash -ne '8A5A6711C3766A6E5FB74F280BA0E3551E719CE94538D901FDBD1F8F9920B3F0') {
    throw 'Inno Setup checksum mismatch.'
}
$compilerDir = Join-Path $env:RUNNER_TEMP 'ParaDesk-InnoSetup'
$install = Start-Process -FilePath $compilerInstaller -ArgumentList @('/PORTABLE=1','/CURRENTUSER','/NOICONS','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',"/DIR=`"$compilerDir`"") -WindowStyle Hidden -Wait -PassThru
if ($install.ExitCode -ne 0) { throw "Inno Setup installation failed: $($install.ExitCode)" }
& (Join-Path $releaseRoot 'publish.ps1') -Version $version -IsccPath (Join-Path $compilerDir 'ISCC.exe') -SelfTest
if ($LASTEXITCODE -ne 0) { throw 'Packaging failed.' }

$name = "ParaDesk-$version-Setup.exe"
$installer = Join-Path $releaseRoot "dist/release/$name"
$local = Get-Item -LiteralPath $installer
if ($local.Length -eq 0) { throw 'Empty installer.' }
$digest = 'sha256:' + (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash

if (-not $exists) {
    & gh release create $tag --repo $env:GITHUB_REPOSITORY --target $env:GITHUB_SHA --title "ParaDesk $version" --notes-file $notes --draft
    if ($LASTEXITCODE -ne 0) { throw 'Creating release draft failed.' }
}
& gh release upload $tag $installer --repo $env:GITHUB_REPOSITORY --clobber
if ($LASTEXITCODE -ne 0) { throw 'Uploading release assets failed; draft retained.' }
$releaseId = & gh release view $tag --repo $env:GITHUB_REPOSITORY --json databaseId --jq '.databaseId'
if ($LASTEXITCODE -ne 0 -or $releaseId -notmatch '^\d+$') { throw 'Could not resolve draft ID.' }
$uploadedJson = & gh api "repos/$env:GITHUB_REPOSITORY/releases/$releaseId"
if ($LASTEXITCODE -ne 0) { throw 'Verifying uploaded assets failed.' }
$uploaded = $uploadedJson | ConvertFrom-Json
if (-not $uploaded.draft -or $uploaded.tag_name -ne $tag -or @($uploaded.assets).Count -ne 1) {
    throw 'Expected a draft containing only the universal installer. Check the draft before publishing.'
}
$remote = $uploaded.assets[0]
if ($remote.name -cne $name -or $remote.state -ne 'uploaded' -or
    $remote.size -ne $local.Length -or $remote.digest -ne $digest) {
    throw 'Installer verification failed. Draft retained.'
}
& gh release edit $tag --repo $env:GITHUB_REPOSITORY --draft=false --latest
if ($LASTEXITCODE -ne 0) { throw 'Publishing release failed; draft retained.' }
