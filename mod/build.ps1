param([string]$GameRoot = "C:\Program Files (x86)\Steam\steamapps\common\Captain of Industry", [switch]$Install)

$ErrorActionPreference = "Stop"
$here = $PSScriptRoot
$libs = "C:\work\COI_mods\BucketWheelExcavator\Libs"             # only read
$managed = Join-Path $GameRoot "Captain of Industry_Data\Managed"
$csc = (Get-ChildItem "C:\Program Files (x86)\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe" | Select-Object -Last 1).FullName
$dist = Join-Path $here "dist\IntegratedWorks"
if (Test-Path $dist) { Remove-Item -Recurse -Force $dist }
New-Item -ItemType Directory -Force -Path "$dist\AssetBundles" | Out-Null

$references = @("Mafi.dll", "Mafi.Core.dll", "Mafi.Base.dll", "Mafi.Unity.dll", "UnityEngine.CoreModule.dll", "UnityEngine.ParticleSystemModule.dll", "UnityEngine.PhysicsModule.dll", "netstandard.dll", "System.dll", "System.Core.dll") |
    ForEach-Object { "-reference:$(Join-Path $managed $_)" }
& $csc (@("-nologo", "-target:library", "-langversion:latest", "-optimize+", "-preferreduilang:en-US", "-out:$dist\IntegratedWorks.dll") + $references +
    "-reference:$libs\0Harmony.dll" + (Get-ChildItem $here -Filter *.cs | ForEach-Object { $_.FullName }))
if ($LASTEXITCODE -ne 0) { throw "Compilation failed" }
Copy-Item "$here\Translations" $dist -Recurse
Copy-Item "$libs\0Harmony.dll", "$libs\0Harmony.LICENSE.txt", "$here\manifest.json" $dist

$bundles = Get-ChildItem "$here\AssetBundles" -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -ne ".manifest" } | Sort-Object Name
if (-not $bundles) { if ($Install) { throw "No asset bundles" } else { Write-Warning "No asset bundles yet" } }
$bundles | ForEach-Object { Copy-Item $_.FullName "$dist\AssetBundles" }
Set-Content "$dist\AssetBundles\mafi_bundles.manifest" ($bundles | ForEach-Object { $_.Name }) -Encoding ascii
Write-Host "Built: $dist"

if ($Install) {
    if (Get-Process | Where-Object { $_.ProcessName -like "Captain*" }) { throw "Close the game first" }
    $target = Join-Path $env:APPDATA "Captain of Industry\Mods\IntegratedWorks"
    if (Test-Path "$target\AssetBundles") { Remove-Item -Recurse -Force "$target\AssetBundles" }      # an old bundle must not stay
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Copy-Item "$dist\*" $target -Recurse -Force
    Write-Host "Installed: $target"
}
