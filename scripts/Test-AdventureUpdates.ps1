# Windows PowerShell 5.1+. Uses the built Unity player's icon, never starts the game.
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$id = 'UpdateTest-' + [Guid]::NewGuid().ToString('N')
$qa = Join-Path $repo "Builds\$id"
$tools = "$qa\scripts"
$out = "$qa\Builds"
$game = "$out\Adventure"
$launcher = "$out\AI娘的奇妙冒险.exe"
$patch = [IO.Path]::ChangeExtension($launcher, '.aipatch')
$utf8 = [Text.UTF8Encoding]::new($true)
$publisher = "$tools\Package-Adventure.ps1"
$managed = 'Adventure_Data\Managed\Assembly-CSharp.dll'
$old = 'Adventure_Data\old.txt'
$added = 'Adventure_Data\新增.txt'

function Test-PreparedVersion([string]$Expected) {
    $proc = Start-Process -FilePath $launcher -WindowStyle Hidden -ArgumentList '-batchmode','-prepare-game' -PassThru -Wait
    if ($proc.ExitCode) { throw "Prepare failed for $Expected" }
    $selected = [IO.File]::ReadAllText("$out\Selected.txt")
    $actual = [IO.File]::ReadAllText("$selected\$managed")
    if ($actual -ne $Expected) { throw "Expected $Expected but selected $actual at $selected" }
    if ([IO.File]::ReadAllText("$selected\UnityPlayer.dll") -ne 'base') { throw 'Unchanged file lost' }
    if ($Expected -ne 'base' -and ([IO.File]::Exists("$selected\$old") -or
        [IO.File]::ReadAllText("$selected\$added") -ne 'from-first')) { throw 'Cumulative file set failed' }
}

# Clone into a unique workspace. Test key, launcher cache and publishing output are all isolated.
if (Test-Path -LiteralPath $qa) { throw 'Unexpected test directory' }
try {
    foreach ($path in $tools, "$qa\Assets\Art\UI\Lobby", "$game\Adventure_Data\Managed", "$game\MonoBleedingEdge", "$game\D3D12") {
        [IO.Directory]::CreateDirectory($path) | Out-Null
    }
    Copy-Item -LiteralPath "$repo\Assets\Art\UI\Lobby\Title.png" -Destination "$qa\Assets\Art\UI\Lobby"
    Copy-Item -LiteralPath "$repo\Builds\Adventure\Adventure.exe" -Destination $game
    Copy-Item -LiteralPath "$PSScriptRoot\AdventureLauncher.cs" -Destination $tools
    $ps = [IO.File]::ReadAllText("$PSScriptRoot\Package-Adventure.ps1")
    $cs = [IO.File]::ReadAllText("$PSScriptRoot\AdventureUpdates.cs")
    $local = 'Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)'
    $selection = 'string root = app.SelectGame();'
    if (!$cs.Contains($local) -or !$cs.Contains($selection) -or !$cs.Contains('"-prepare-game"') -or
        !$ps.Contains('AINiangAdventure.Win64.Patch.v1')) { throw 'Update test isolation hooks before running.' }
    $cs = $cs.Replace($local,'Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)')
    $cs = $cs.Replace($selection, $selection + ' File.WriteAllText(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Selected.txt"), root);')
    [IO.File]::WriteAllText("$tools\AdventureUpdates.cs", $cs, $utf8)
    [IO.File]::WriteAllText($publisher, $ps.Replace('AINiangAdventure.Win64.Patch.v1', $id), $utf8)
    foreach ($name in $managed,$old,'Adventure_Data\globalgamemanagers','UnityPlayer.dll','UnityCrashHandler64.exe','BigFishSource.txt','Hitstop-LICENSE.txt','使用说明.txt') {
        [IO.File]::WriteAllText("$game\$name", 'base')
    }
    & $publisher -Full | Out-Null
    $initial = (Get-FileHash -LiteralPath $launcher).Hash
    Test-PreparedVersion 'base'

    [IO.File]::WriteAllText("$game\$managed", 'first')
    [IO.File]::WriteAllText("$game\$added", 'from-first')
    Remove-Item -LiteralPath "$game\$old"
    & $publisher | Out-Null
    Copy-Item -LiteralPath $patch -Destination "$qa\first.aipatch"
    [IO.File]::WriteAllText("$game\$managed", 'second')
    & $publisher | Out-Null
    Test-PreparedVersion 'second'  # Skip the first release entirely.
    Remove-Item -LiteralPath $patch
    Test-PreparedVersion 'second'
    Copy-Item -LiteralPath "$qa\first.aipatch" -Destination $patch
    Test-PreparedVersion 'second'  # A valid older patch must not downgrade the install.

    [IO.File]::WriteAllText("$game\$managed", 'third')
    & $publisher | Out-Null
    Copy-Item -LiteralPath $patch -Destination "$qa\third.aipatch"
    $zip = [IO.Compression.ZipFile]::Open($patch, [IO.Compression.ZipArchiveMode]::Update)
    try {
        if ($zip.Entries.Count -ne 4) { throw 'Expected only two metadata entries and two changed files' }
        $entry = $zip.GetEntry($managed.Replace('\','/')).Open()
        try { $entry.WriteByte(0) } finally { $entry.Dispose() }
    } finally { $zip.Dispose() }
    $check = Start-Process -FilePath $launcher -WindowStyle Hidden -ArgumentList '-batchmode','-verify-patch',('"' + $patch + '"') -Wait -PassThru
    if (!$check.ExitCode) { throw 'Corrupt payload accepted' }
    Test-PreparedVersion 'second'
    Copy-Item -LiteralPath "$qa\third.aipatch" -Destination $patch -Force
    $zip = [IO.Compression.ZipFile]::Open($patch, [IO.Compression.ZipArchiveMode]::Update)
    try {
        $signature = $zip.GetEntry('Patch.sig').Open()
        try {
            $first = $signature.ReadByte()
            $signature.Position = 0
            $signature.WriteByte($first -bxor 1)
        } finally { $signature.Dispose() }
    } finally { $zip.Dispose() }
    Test-PreparedVersion 'second'
    Copy-Item -LiteralPath "$qa\third.aipatch" -Destination $patch -Force
    Test-PreparedVersion 'third'
    Remove-Item -LiteralPath $patch
    Test-PreparedVersion 'third'
    [IO.File]::WriteAllText("$game\$managed", 'base')
    [IO.File]::WriteAllText("$game\$old", 'base')
    Remove-Item -LiteralPath "$game\$added"
    & $publisher
    Test-PreparedVersion 'base'
    if ((Get-FileHash -LiteralPath $launcher).Hash -ne $initial) { throw 'Base EXE changed' }
    'PASS: cumulative updates, skip, restore, downgrade guard, corrupt payload, bad signature, return to base and unchanged EXE'
} finally {
    $csp = [Security.Cryptography.CspParameters]::new(24)
    $csp.KeyContainerName = $id
    $csp.Flags = [Security.Cryptography.CspProviderFlags]::UseExistingKey
    try {
        $testKey = [Security.Cryptography.RSACryptoServiceProvider]::new($csp)
        $testKey.PersistKeyInCsp = $false
        $testKey.Clear()
    } catch [Security.Cryptography.CryptographicException] { }
    if (Test-Path -LiteralPath $qa) {
        $dir = Get-Item -LiteralPath $qa
        if ($dir.FullName -ne "$repo\Builds\$id" -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Unexpected cleanup path' }
        Remove-Item -LiteralPath $dir.FullName -Recurse -Force
    }
}
