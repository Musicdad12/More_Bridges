param(
    [Parameter(Mandatory = $true)][string]$GameDir
)

$ErrorActionPreference = 'Stop'
$managed = Join-Path (Resolve-Path -LiteralPath $GameDir).Path 'DerailValley_Data\Managed'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$names = @(
    'Assembly-CSharp.dll', 'DV.Utils.dll', 'DV.RailTrack.dll', 'DV.PointSet.dll',
    'DV.OriginShiftInfo.dll', 'DV.CharacterController.dll', 'net.smkd.vector3d.dll',
    'BezierCurves.dll', 'UnityModManager\UnityModManager.dll', 'UnityModManager\0Harmony.dll',
    'UnityEngine.CoreModule.dll', 'UnityEngine.AudioModule.dll',
    'UnityEngine.ImageConversionModule.dll', 'UnityEngine.IMGUIModule.dll',
    'UnityEngine.InputLegacyModule.dll', 'UnityEngine.TextRenderingModule.dll',
    'UnityEngine.PhysicsModule.dll', 'UnityEngine.TerrainPhysicsModule.dll',
    'Newtonsoft.Json.dll', 'netstandard.dll'
)
$references = foreach ($name in $names) {
    $reference = Join-Path $managed $name
    if (!(Test-Path -LiteralPath $reference -PathType Leaf)) {
        throw "Missing reference: $reference. Install Unity Mod Manager into Derail Valley first."
    }
    "/reference:$reference"
}
$sources = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | Select-Object -ExpandProperty FullName
$output = Join-Path $PSScriptRoot 'dist'
$mod = Join-Path $output 'More_Bridges'
New-Item -ItemType Directory -Force $mod | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'mod\*') $mod -Recurse -Force
& $compiler /nologo /target:library /optimize+ "/out:$mod\More_Bridges.dll" @references @sources
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE."
}
$version = (Get-Content -LiteralPath (Join-Path $mod 'Info.json') -Raw | ConvertFrom-Json).Version
$archive = Join-Path $output "More_Bridges_$version.zip"
Compress-Archive -LiteralPath $mod -DestinationPath $archive -Force
Write-Output $archive
