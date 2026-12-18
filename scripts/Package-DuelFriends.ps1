$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root "Builds\DuelCombo2"
$out = Join-Path $root "Builds\DuelCombo2-Win64.zip"
$files = @('DuelCombo2.exe','DuelCombo2_Data','D3D12','MonoBleedingEdge','UnityPlayer.dll','UnityCrashHandler64.exe')
foreach ($file in $files) {
    if (!(Test-Path -LiteralPath (Join-Path $source $file))) { throw "Missing $file. Run Build Windows Combat first." }
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/out:$source\DuelLobby.exe" "$PSScriptRoot\DuelLobby.cs"
if ($LASTEXITCODE) { throw 'Launcher build failed' }
Copy-Item -LiteralPath "$PSScriptRoot\DuelFriends.txt" -Destination "$source\README.txt" -Force
# Only ship player runtime files. Omit previous rooms' logs and debug data.
tar.exe -a -c -f $out -C $source @files DuelLobby.exe README.txt
if ($LASTEXITCODE) { throw 'Archive creation failed' }
Get-Item $out | Select-Object FullName, Length
