param(
    [string]$GameRoot = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$PlayerSettlementRoot = 'C:\Program Files (x86)\Steam\steamapps\workshop\content\261550\3720376888',
    [string]$HarmonyRoot = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\Bannerlord.Harmony'
)
$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot
$binary = Join-Path $repo 'Module\bin\Win64_Shipping_Client\BLWarsailsInhabitableIslands.dll'
$harmony = Join-Path $HarmonyRoot 'bin\Win64_Shipping_Client\0Harmony.dll'
$player = Join-Path $PlayerSettlementRoot 'bin\Win64_Shipping_Client\PlayerSettlement.dll'
$fixes = Join-Path $PlayerSettlementRoot 'bin\Win64_Shipping_Client\PlayerSettlementFixes.dll'
$framework = 'C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.1'
$csc = 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe'
$tempParent = [IO.Path]::GetFullPath($env:TEMP).TrimEnd('\') + '\'
$temporary = [IO.Path]::GetFullPath((Join-Path $tempParent ('blwii157-probe-' + [guid]::NewGuid().ToString('N'))))
if (-not $temporary.StartsWith($tempParent, [StringComparison]::OrdinalIgnoreCase)) { throw 'Probe directory escaped temp root' }
[IO.Directory]::CreateDirectory($temporary) | Out-Null
try {
    $probe = Join-Path $temporary 'Compatibility157Probe.exe'
    $response = Join-Path $temporary 'compile.rsp'
    $arguments = @('/nologo','/target:exe','/platform:x64','/langversion:12.0','/warnaserror+','/nostdlib+',
        ('/out:"{0}"' -f $probe), ('/reference:"{0}"' -f $harmony))
    $arguments += @('mscorlib.dll','System.dll','System.Core.dll') | ForEach-Object { '/reference:"{0}"' -f (Join-Path $framework $_) }
    $arguments += '"' + (Join-Path $repo 'Tests\Compatibility157Probe.cs') + '"'
    $arguments | Set-Content -LiteralPath $response -Encoding ASCII
    & $csc ('@' + $response)
    if ($LASTEXITCODE) { throw '1.5.7 probe compilation failed' }
    $directories = @((Join-Path $GameRoot 'bin\Win64_Shipping_Client'), (Join-Path $HarmonyRoot 'bin\Win64_Shipping_Client'), (Join-Path $PlayerSettlementRoot 'bin\Win64_Shipping_Client'))
    foreach ($name in @('Native','SandBox','SandBoxCore','StoryMode','CustomBattle','BirthAndDeath','NavalDLC','Bannerlord.ButterLib','Bannerlord.UIExtenderEx','Bannerlord.MBOptionScreen')) {
        $directories += Join-Path $GameRoot "Modules\$name\bin\Win64_Shipping_Client"
    }
    $steamApps = Split-Path -Parent (Split-Path -Parent $GameRoot)
    foreach ($id in @('2859232415','2859222409','2859238197')) {
        $directories += Join-Path $steamApps "workshop\content\261550\$id\bin\Win64_Shipping_Client"
    }
    $paths = $directories -join '|'
    Write-Output ('Candidate SHA256: ' + (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash)
    Write-Output ('Player Settlement SHA256: ' + (Get-FileHash -LiteralPath $player -Algorithm SHA256).Hash)
    Write-Output ('Player Settlement Fixes SHA256: ' + (Get-FileHash -LiteralPath $fixes -Algorithm SHA256).Hash)
    & $probe valid $binary $paths $player $fixes
    if ($LASTEXITCODE) { throw '1.5.7 actual patch/algorithm probe failed' }
    foreach ($which in @('player','fixes')) {
        $source = if ($which -eq 'player') { $player } else { $fixes }
        $changed = Join-Path $temporary ([IO.Path]::GetFileName($source))
        [IO.File]::Copy($source, $changed)
        $stream = [IO.File]::Open($changed, [IO.FileMode]::Append)
        try { $stream.WriteByte(0) } finally { $stream.Dispose() }
        $fixturePlayer = if ($which -eq 'player') { $changed } else { $player }
        $fixtureFixes = if ($which -eq 'fixes') { $changed } else { $fixes }
        & $probe ('wrong-' + $which) $binary $paths $fixturePlayer $fixtureFixes
        if ($LASTEXITCODE) { throw "Modified $which binary was not safely rejected" }
    }
    Write-Output '1.5.7 production algorithm and actual caller patch verification passed; campaign gameplay is not covered.'
} finally {
    # Only this exact, previously checked temporary root is removed.
    Remove-Item -LiteralPath $temporary -Recurse -Force -ErrorAction SilentlyContinue
}
