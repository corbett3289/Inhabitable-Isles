param(
    [string]$OutputRoot = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'
$release = '0.9.28'
$moduleId = 'BLWarsailsInhabitableIslands'
$binary = Join-Path $PSScriptRoot "Module\bin\Win64_Shipping_Client\$moduleId.dll"
$manifestPath = Join-Path $PSScriptRoot 'Module\SubModule.xml'
[xml]$manifest = Get-Content -LiteralPath $manifestPath -Raw
if ($manifest.Module.Id.value -ne $moduleId -or $manifest.Module.Version.value -ne 'v0.9.15') {
    throw 'Unexpected module identity; packaging stopped.'
}
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($binary)
if ($version.FileVersion -ne "$release.0" -or $version.ProductVersion -ne $release) {
    throw "Build v$release before packaging. Found $($version.FileVersion) / $($version.ProductVersion)."
}

# Explicit allowlist: dependency DLLs, saves, sidecars and source never enter the archive.
$files = [ordered]@{
    'SubModule.xml' = $manifestPath
    "bin/Win64_Shipping_Client/$moduleId.dll" = $binary
    "bin/Win64_Shipping_Client/$moduleId.pdb" = (Join-Path $PSScriptRoot "Module\bin\Win64_Shipping_Client\$moduleId.pdb")
    'ModuleData/island_hideouts.xml' = (Join-Path $PSScriptRoot 'Module\ModuleData\island_hideouts.xml')
    'ModuleData/IslandZones.xml' = (Join-Path $PSScriptRoot 'Module\ModuleData\IslandZones.xml')
}
$entries = @()
foreach ($file in $files.GetEnumerator()) {
    $entries += [pscustomobject]@{
        Entry = "Modules/$moduleId/$($file.Key)"
        Source = [IO.Path]::GetFullPath($file.Value)
    }
}
$entries += [pscustomobject]@{ Entry = 'README.txt'; Source = (Join-Path $PSScriptRoot 'RELEASE_README.txt') }
foreach ($entry in $entries) {
    if (-not (Test-Path -LiteralPath $entry.Source -PathType Leaf)) {
        throw "Missing release payload: $($entry.Source)"
    }
}

$output = [IO.Path]::GetFullPath($OutputRoot)
[IO.Directory]::CreateDirectory($output) | Out-Null
$archivePath = Join-Path $output "Inhabitable_Isles_BL-1.5.7_WS-1.3.7_v$release.zip"
if (Test-Path -LiteralPath $archivePath) {
    throw "Archive already exists; use a new OutputRoot to retain the earlier candidate: $archivePath"
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($archivePath, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($entry in $entries) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, $entry.Source, $entry.Entry, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally { $archive.Dispose() }

$archive = [IO.Compression.ZipFile]::OpenRead($archivePath)
$verified = @()
try {
    if ($archive.Entries.Count -ne $entries.Count) { throw 'Archive entry count does not match the release allowlist.' }
    foreach ($expected in $entries) {
        $entry = $archive.GetEntry($expected.Entry)
        if ($null -eq $entry) { throw "Missing archive entry: $($expected.Entry)" }
        $stream = $entry.Open()
        $sha = [Security.Cryptography.SHA256]::Create()
        try { $archiveHash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') }
        finally { $sha.Dispose(); $stream.Dispose() }
        $sourceHash = (Get-FileHash -LiteralPath $expected.Source -Algorithm SHA256).Hash
        if ($archiveHash -ne $sourceHash) { throw "Archive payload mismatch: $($expected.Entry)" }
        $verified += [pscustomobject]@{ Entry = $entry.FullName; Bytes = $entry.Length; SHA256 = $archiveHash }
    }
} finally { $archive.Dispose() }

$report = [pscustomobject]@{
    Release = $release
    Status = 'Main release artifact; hands-on campaign validation pending; publication recorded separately'
    Archive = $archivePath
    SHA256 = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
    Entries = $verified
}
$report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $output 'package-verification.json') -Encoding UTF8
$report | Select-Object Release, Status, Archive, SHA256
