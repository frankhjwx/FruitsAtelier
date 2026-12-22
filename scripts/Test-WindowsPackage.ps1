[CmdletBinding()]
param([Parameter(Mandatory)][string]$Archive)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (!$IsWindows) { throw 'This check requires PowerShell 7 on Windows.' }
$repo = Split-Path $PSScriptRoot -Parent
$Archive = [IO.Path]::GetFullPath($Archive)
$expectedHash = ((Get-Content -LiteralPath "$Archive.sha256" -Raw).Trim() -split '\s+')[0]
if ((Get-FileHash -LiteralPath $Archive -Algorithm SHA256).Hash -ne $expectedHash) { throw 'Package checksum mismatch.' }
$destination = Join-Path $repo "artifacts/package-check/用户 Release $([Guid]::NewGuid().ToString('N'))"
Expand-Archive -LiteralPath $Archive -DestinationPath $destination
$current = Join-Path $destination 'current'
$manifest = Get-Content -LiteralPath (Join-Path $current 'build-info.json') -Raw | ConvertFrom-Json
$encoder = Join-Path $current 'ffmpeg.exe'
$codecs = & $encoder -hide_banner -encoders
if ($LASTEXITCODE -ne 0 -or !($codecs -match ' libx264 ') -or !($codecs -match ' aac ')) {
    throw 'Bundled FFmpeg recording codecs missing.'
}
foreach ($name in @('ffmpeg', 'x264')) {
    if (!(Test-Path -LiteralPath (Join-Path $current "Licenses/$name-license.txt"))) { throw "Missing $name license." }
}
$encoderSource = Join-Path (Split-Path $Archive -Parent) 'FruitsAtelier-FFmpeg-source.zip'
if ((Get-FileHash -LiteralPath $encoderSource).Hash -ne ((Get-Content "$encoderSource.sha256" -Raw) -split '\s+')[0]) {
    throw 'Recording encoder source checksum mismatch.'
}
$verifierPin = Get-Content -LiteralPath (Join-Path $current 'mapset-verifier/upstream.json') -Raw | ConvertFrom-Json
$sourceName = "FruitsAtelier-MapsetVerifier-$($verifierPin.tag)-source.zip"
$sourceArchive = Join-Path (Split-Path $Archive -Parent) $sourceName
$sourceHash = ((Get-Content -LiteralPath "$sourceArchive.sha256" -Raw).Trim() -split '\s+')[0]
if ((Get-FileHash -LiteralPath $sourceArchive -Algorithm SHA256).Hash -ne $sourceHash) { throw 'MV source attachment checksum mismatch.' }
$sourceZip = [IO.Compression.ZipFile]::OpenRead($sourceArchive)
try {
    foreach ($sourceFile in @('eng/mapset-verifier.json', 'global.json', 'Directory.Build.props', 'scripts/Build-MapsetVerifier.py', 'tools/MapsetVerifier.Host/Program.cs', 'tools/MapsetVerifier.Host/Upstream.Build.targets', 'tools/MapsetVerifier.Launcher/Program.cs', "artifacts/upstream/mapset-verifier-$($verifierPin.commit).zip")) {
        if (!$sourceZip.GetEntry($sourceFile)) { throw "MV source attachment missing: $sourceFile" }
    }
} finally { $sourceZip.Dispose() }
Write-Host 'PASS: separate Mapset Verifier corresponding-source attachment and checksum.'
$diagnosticsEnabled = $manifest.PSObject.Properties.Name -contains 'audioDiagnostics' -and [bool]$manifest.audioDiagnostics
$diagnosticMarker = Test-Path -LiteralPath (Join-Path $current 'audio-diagnostics.enabled')
if ($diagnosticMarker -ne $diagnosticsEnabled) { throw 'Audio diagnostic marker does not match the package manifest.' }
if ($diagnosticsEnabled -and !(Test-Path -LiteralPath (Join-Path $current 'AUDIO-DIAGNOSTICS.txt'))) {
    throw 'Audio diagnostic capture instructions are missing.'
}
if ($diagnosticsEnabled) {
    foreach ($file in @('Start-AudioDiagnostic.ps1', '1-Test-event-10.cmd', '2-Test-event-50.cmd', '3-Test-poll-10.cmd', '4-Test-poll-50.cmd', '5-Test-display-vsync.cmd', '6-Test-display-immediate.cmd')) {
        if (!(Test-Path -LiteralPath (Join-Path $current $file))) { throw "Diagnostic launcher missing: $file" }
    }
    $processCapture = Join-Path $destination 'diagnostic-check'
}
foreach ($required in @('FruitsAtelier.exe', 'Update.exe', '.portable', 'current/sq.version', 'current/FruitsAtelier.App.exe')) {
    if (!(Test-Path -LiteralPath (Join-Path $destination $required))) { throw "Portable updater file missing: $required" }
}
$exe = Join-Path $destination 'FruitsAtelier.exe'
$report = Join-Path $destination 'package-check.json'
$processInfo = [Diagnostics.ProcessStartInfo]::new($exe)
$processInfo.UseShellExecute = $false
$processInfo.WorkingDirectory = $destination
$processInfo.CreateNoWindow = $true
$processInfo.ArgumentList.Add('--package-check')
$processInfo.ArgumentList.Add($report)
$processInfo.Environment['DOTNET_ROOT'] = Join-Path $destination 'no-installed-runtime'
$processInfo.Environment['DOTNET_ROOT_X64'] = $processInfo.Environment['DOTNET_ROOT']
$processInfo.Environment['DOTNET_MULTILEVEL_LOOKUP'] = '0'
if ($diagnosticsEnabled) { $processInfo.Environment['FRUITSATELIER_AUDIO_LOG_DIRECTORY'] = $processCapture }
$process = [Diagnostics.Process]::Start($processInfo)
try {
    if (!$process.WaitForExit(120000)) { $process.Kill(); throw 'Packaged executable timed out.' }
    $deadline = [DateTime]::UtcNow.AddSeconds(120)
    while (!(Test-Path -LiteralPath $report) -and [DateTime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 250 }
    if (!(Test-Path -LiteralPath $report)) { throw "No package report; exit code $($process.ExitCode)." }
    $result = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    if ($process.ExitCode -ne 0 -or !$result.success) { throw "Package check failed: $($result.error)" }
    if ($result.architecture -ne 'X64' -or $result.version -ne "$($manifest.version)+$($manifest.commit)") { throw 'Package version, source commit or architecture mismatch.' }
    Write-Host "PASS: $($result.checks -join ', ')"
    Write-Host "Report: $report"
    if ($diagnosticsEnabled -and !(Get-ChildItem -LiteralPath $processCapture -Filter 'audio-*.jsonl')) {
        throw 'Packaged diagnostic logger did not create an audio log.'
    }
}
finally { $process.Dispose() }
