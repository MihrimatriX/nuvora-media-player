<#
.SYNOPSIS
  Downloads the pinned libmpv build into lib/ and verifies its SHA-256.

.DESCRIPTION
  The pin lives in scripts/libmpv.json. It points at an LGPL build (mpv -Dgpl=false, FFmpeg without
  --enable-gpl/--enable-nonfree), so the same DLL is fine for development, CI and releases.
  With an empty "tag" the latest matching release is resolved and the values to pin are printed;
  use that only to bump the pin, never in a release build.
  Because zhongfly/mpv-winbuild prunes releases older than ~30 days, an HTTP 404 on the pinned
  release falls back to the latest LGPL release and verifies its SHA-256 against GitHub's asset digest.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts/get-libmpv.ps1
#>
param(
    [string]$Destination = (Join-Path (Split-Path $PSScriptRoot) 'lib'),
    [switch]$Force,
    # Release builds: refuse to resolve "latest" when the pin is missing.
    [switch]$RequirePin
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue' # Invoke-WebRequest is many times slower with the progress bar

function Write-Notice([string]$Message) {
    if ($env:GITHUB_ACTIONS) { Write-Host "::warning::$Message" } else { Write-Warning $Message }
}

function Resolve-LatestRelease($Pin) {
    $headers = @{ 'User-Agent' = 'nuvora-build' }
    if ($env:GH_TOKEN) { $headers.Authorization = "Bearer $env:GH_TOKEN" }
    $releases = @(Invoke-RestMethod "https://api.github.com/repos/$($Pin.repo)/releases?per_page=5" -Headers $headers)
    foreach ($release in $releases) {
        if ($release.draft -or $release.prerelease) { continue }
        $match = $release.assets | Where-Object { $_.name -match $Pin.assetPattern } | Select-Object -First 1
        if ($match) {
            $apiSha = if ($match.digest -and $match.digest -match '^sha256:([0-9a-fA-F]{64})$') { $Matches[1].ToLowerInvariant() } else { '' }
            return [pscustomobject]@{ Tag = $release.tag_name; Asset = $match.name; Sha256 = $apiSha }
        }
    }
    throw "No asset matching '$($Pin.assetPattern)' in recent releases of $($Pin.repo)"
}

function Get-HttpStatusCode($ErrorRecord) {
    $resp = $ErrorRecord.Exception.Response
    if ($null -eq $resp) { return $null }
    try { return [int]$resp.StatusCode } catch { return $null }
}

$pin = Get-Content (Join-Path $PSScriptRoot 'libmpv.json') -Raw | ConvertFrom-Json
$dll = Join-Path $Destination 'libmpv-2.dll'
$buildInfoPath = Join-Path $Destination 'libmpv-build.json'
if ((Test-Path $dll) -and -not $Force) { Write-Host "libmpv already present: $dll (use -Force to replace)"; return }

$tag = $pin.tag; $asset = $pin.asset; $expectedSha = $pin.sha256
$usedPin = [bool]($tag -and $asset -and $expectedSha)
if (-not $usedPin) {
    if ($RequirePin) { throw 'scripts/libmpv.json has no pinned tag/asset/sha256' }
    $latest = Resolve-LatestRelease $pin
    $tag = $latest.Tag; $asset = $latest.Asset; $expectedSha = $latest.Sha256
}

$tmp = Join-Path ([IO.Path]::GetTempPath()) "libmpv-$([guid]::NewGuid().ToString('n'))"
New-Item -ItemType Directory $tmp | Out-Null
try {
    $archive = Join-Path $tmp $asset
    $url = "https://github.com/$($pin.repo)/releases/download/$tag/$asset"
    Write-Host "Downloading $url"
    try {
        Invoke-WebRequest $url -OutFile $archive -UseBasicParsing
    } catch {
        if ($usedPin -and (Get-HttpStatusCode $_) -eq 404) {
            Write-Notice "Pinned libmpv release $tag was removed upstream (HTTP 404); falling back to latest LGPL release."
            $latest = Resolve-LatestRelease $pin
            $tag = $latest.Tag; $asset = $latest.Asset; $expectedSha = $latest.Sha256
            $usedPin = $false
            $archive = Join-Path $tmp $asset
            $url = "https://github.com/$($pin.repo)/releases/download/$tag/$asset"
            Write-Host "Downloading $url"
            Invoke-WebRequest $url -OutFile $archive -UseBasicParsing
        } else {
            throw
        }
    }

    $hash = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()

    if ($expectedSha) {
        if ($hash -ne $expectedSha.ToLowerInvariant()) {
            throw "SHA-256 mismatch for ${asset}: expected $expectedSha, got $hash"
        }
    }
    if (-not $usedPin) {
        Write-Notice "libmpv is not using the pinned build. Update scripts/libmpv.json: tag=$tag asset=$asset sha256=$hash"
    }

    # 7-Zip is on the GitHub runners; Windows 11's bsdtar reads .7z as well.
    $out = Join-Path $tmp 'x'
    if (Get-Command 7z -ErrorAction SilentlyContinue) { 7z e $archive libmpv-2.dll "-o$out" -y | Out-Null }
    else { New-Item -ItemType Directory $out | Out-Null; tar -xf $archive -C $out libmpv-2.dll }
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path (Join-Path $out 'libmpv-2.dll'))) { throw "libmpv-2.dll not found in $asset" }

    New-Item -ItemType Directory $Destination -Force | Out-Null
    Copy-Item (Join-Path $out 'libmpv-2.dll') $dll -Force
    [ordered]@{
        repo         = $pin.repo
        tag          = $tag
        asset        = $asset
        sha256       = $hash
        assetPattern = $pin.assetPattern
    } | ConvertTo-Json | Set-Content $buildInfoPath -Encoding utf8
    Write-Host "libmpv-2.dll ($tag) -> $dll"
} finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
