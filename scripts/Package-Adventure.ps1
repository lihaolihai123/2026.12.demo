# Run -Full once to publish a base. Subsequent builds produce one cumulative patch.
[CmdletBinding()]
param([switch]$Full, [string]$PlayerPath, [switch]$PrepareOnly, [string]$SevenZipPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$PlayerPath) { $PlayerPath = Join-Path $root 'Builds\Adventure' }
$player = (Get-Item -LiteralPath $PlayerPath).FullName.TrimEnd('\')
$stage = Join-Path $root 'Builds\SingleFile'
$exe = Join-Path $root 'Builds\AI娘的奇妙冒险.exe'
$patch = [IO.Path]::ChangeExtension($exe, '.aipatch')
$baseIndex = Join-Path $stage 'Files.txt'
$state = Join-Path $stage 'LastPatch.txt'
$utf8 = [Text.UTF8Encoding]::new($false)
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Publish-AdventureFile([string]$Source, [string]$Destination) {
    # A just-verified file can remain open briefly. Never remove the old release first.
    for ($attempt = 0; ; $attempt++) {
        try {
            if ([IO.File]::Exists($Destination)) {
                [IO.File]::Replace($Source, $Destination, [System.Management.Automation.Language.NullString]::Value)
            } else {
                [IO.File]::Move($Source, $Destination)
            }
            return
        } catch [IO.IOException] {
            if ($attempt -ge 5 -or ![IO.File]::Exists($Source)) { throw }
            Start-Sleep -Milliseconds (100 * ($attempt + 1))
        }
    }
}

function Add-AdventureEntry($Archive, [string]$Name, [byte[]]$Bytes) {
    $stream = $Archive.CreateEntry($Name).Open()
    try { $stream.Write($Bytes, 0, $Bytes.Length) } finally { $stream.Dispose() }
}

function Get-AdventureDigest([byte[]]$Bytes) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($Bytes)).Replace('-', '') }
    finally { $sha.Dispose() }
}

function Open-AdventurePublisher {
    $csp = [Security.Cryptography.CspParameters]::new(24)
    $csp.KeyContainerName = 'AINiangAdventure.Win64.Patch.v1'
    $mode = if ($Full) { [Security.Cryptography.CspProviderFlags]::UseNonExportableKey }
            else { [Security.Cryptography.CspProviderFlags]::UseExistingKey }
    $csp.Flags = $mode -bor [Security.Cryptography.CspProviderFlags]::NoPrompt
    $key = [Security.Cryptography.RSACryptoServiceProvider]::new(2048, $csp)
    $key.PersistKeyInCsp = $true
    return $key
}

function Get-AdventureSources([string]$GuidePath) {
    $sources = @{}
    foreach ($part in 'Adventure.exe','Adventure_Data','MonoBleedingEdge','D3D12','UnityPlayer.dll','UnityCrashHandler64.exe') {
        $item = Get-Item -LiteralPath (Join-Path $player $part)
        $items = if ($item.PSIsContainer) { Get-ChildItem -LiteralPath $item.FullName -Recurse -File } else { $item }
        foreach ($file in $items) {
            $name = $file.FullName.Substring($player.Length + 1).Replace('\', '/')
            $sources.Add($name, $file.FullName)
        }
    }
    foreach ($name in 'Adventure_Data/Managed/Assembly-CSharp.dll','Adventure_Data/globalgamemanagers') {
        if (!$sources.ContainsKey($name)) { throw "Incomplete Unity build. Missing $name" }
    }
    $credits = @{
        'BigFishSource.txt' = 'Assets\Models\Characters\BigFish\BigFishSource.txt'
        'Hitstop-LICENSE.txt' = 'Assets\Audio\Hitstop\LICENSE.txt'
    }
    foreach ($name in $credits.Keys) {
        $path = Join-Path $player $name
        if (![IO.File]::Exists($path)) { $path = Join-Path $root $credits[$name] }
        $sources[$name] = (Get-Item -LiteralPath $path).FullName
    }
    $path = Join-Path $player '使用说明.txt'
    if ([IO.File]::Exists($path)) {
        $guide = [IO.File]::ReadAllText($path, $utf8)
        $guide = $guide.Replace('请先解压全部文件，再双击 Adventure.exe。','双击 AI娘的奇妙冒险.exe 即可启动。首次打开时自动准备本地文件。')
    } else {
        $guide = [IO.File]::ReadAllText((Join-Path $root 'Docs\Adventure.md'), $utf8)
        $guide = $guide.Substring($guide.IndexOf('## 和好友对战'), $guide.IndexOf('## 工程与打包') - $guide.IndexOf('## 和好友对战'))
        $guide = "《AI娘的奇妙冒险》 Windows 64 位中国区测试版`r`n`r`n双击 AI娘的奇妙冒险.exe 即可启动。首次打开时自动准备本地文件。游戏需要使用中文系统字体。按 Enter 进入主菜单，Esc 返回。按 Alt + F4 退出。请核对所附 BigFishSource.txt 的模型使用限制，未经作者确认请勿对外发布。`r`n`r`n" + $guide + "`r`n"
    }
    [IO.File]::WriteAllText($GuidePath, $guide, [Text.UTF8Encoding]::new($true))
    $sources['使用说明.txt'] = $GuidePath
    return $sources
}

if (!$Full -and (!([IO.File]::Exists($exe)) -or !([IO.File]::Exists($baseIndex)))) {
    throw 'Missing launcher or base manifest. Restore the original base, or run -Full for a new game release.'
}
if (!$Full -and [version]([Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion) -lt [version]'1.1.0.0') {
    throw 'This launcher cannot install patches. Run -Full once and distribute the updated launcher.'
}
[IO.Directory]::CreateDirectory($stage) | Out-Null
# All temporary files are specific to this run. Leave the published release intact on failure.
$prefix = Join-Path $stage ('pending-' + [Guid]::NewGuid().ToString('N'))
$index = "$prefix.txt"
$guidePath = "$prefix-guide.txt"
$icon = "$prefix.ico"
$publicKey = "$prefix.bin"
$pending = if ($Full) { "$prefix.exe" } else { "$prefix.aipatch" }
$payload = if ($Full) { "$prefix.zip" } else { $pending }
$key = $null
try {
    $sources = Get-AdventureSources $guidePath
    $base = @{}
    $revision = [DateTime]::UtcNow.Ticks
    if (!$Full) {
        $baseID = (Get-FileHash -LiteralPath $baseIndex -Algorithm SHA256).Hash
        foreach ($line in [IO.File]::ReadAllLines($baseIndex, $utf8)) {
            if ($line -cnotmatch '^([0-9A-F]{64}) (.+)$') { throw 'Invalid base manifest.' }
            $base.Add($Matches[2], $Matches[1])
        }
    }
    $changed = [Collections.Generic.List[string]]::new()
    $lines = foreach ($name in ($sources.Keys | Sort-Object)) {
        $hash = (Get-FileHash -LiteralPath $sources[$name] -Algorithm SHA256).Hash
        if ($Full -or $base[$name] -cne $hash) { $changed.Add($name) }
        "$hash $name"
    }
    $body = ($lines -join "`r`n") + "`r`n"
    $targetID = Get-AdventureDigest ($utf8.GetBytes($body))
    Write-Output ("{0} files in target, {1} files to include" -f $lines.Count, $changed.Count)
    if ($PrepareOnly) { return }
    if (!$Full) {
        $lastID = $baseID
        $lastHash = $null
        if ([IO.File]::Exists($state)) {
            $last = [IO.File]::ReadAllText($state, $utf8).Split(' ')
            if ($last.Length -eq 4 -and $last[0] -eq $baseID) {
                $lastID = $last[1]
                $revision = [Math]::Max($revision, ([long]$last[2] + 1L))
                $lastHash = $last[3]
            }
        }
        # Reverting to the base after a previous release still needs a newer, metadata-only patch.
        if ($targetID -eq $lastID) {
            if ($lastHash -and [IO.File]::Exists($patch) -and
                (Get-FileHash -LiteralPath $patch -Algorithm SHA256).Hash -eq $lastHash) {
                $check = Start-Process -FilePath $exe -ArgumentList '-batchmode','-verify-patch',('"' + $patch + '"') -WindowStyle Hidden -PassThru -Wait
                if ($check.ExitCode -eq 0 -and [IO.File]::Exists($state)) {
                    Write-Output 'Unchanged. Reusing the published patch.'
                    Get-Item -LiteralPath $patch | Select-Object FullName,Length
                    return
                }
            } elseif ($lastID -eq $baseID -and ![IO.File]::Exists($state) -and ![IO.File]::Exists($patch)) {
                Write-Output 'Unchanged from base. No patch needed.'
                return
            }
        }
    }
    $key = Open-AdventurePublisher
    # The S1 launcher reads ZIP Store/Deflate. Only hand large Unity assets to the
    # Editor's bundled encoder, leaving signatures, guides and custom paths intact.
    $highCompression = [Collections.Generic.List[string]]::new()
    $useEncoder = !$Full -and $SevenZipPath -and [IO.File]::Exists($SevenZipPath)
    if ($useEncoder) { $SevenZipPath = (Get-Item -LiteralPath $SevenZipPath).FullName }
    $fileStream = [IO.File]::Open($payload, [IO.FileMode]::CreateNew)
    try {
        $archive = [IO.Compression.ZipArchive]::new($fileStream,[IO.Compression.ZipArchiveMode]::Create,$true,$utf8)
        try {
            if (!$Full) {
                $manifest = $utf8.GetBytes("AINIANG-1 $baseID $revision`r`n" + $body)
                Add-AdventureEntry $archive 'Patch.txt' $manifest
                Add-AdventureEntry $archive 'Patch.sig' ($key.SignData($manifest, 'SHA256'))
            }
            foreach ($name in $changed) {
                if ($useEncoder -and $name.StartsWith('Adventure_Data/') -and
                    $name -cmatch '^[a-zA-Z0-9_./-]+$' -and
                    (Get-Item -LiteralPath $sources[$name]).Length -ge 16MB) {
                    $highCompression.Add($name)
                    continue
                }
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                    $archive, $sources[$name], $name, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
            }
        } finally { $archive.Dispose() }
    } finally { $fileStream.Dispose() }

    if ($highCompression.Count -gt 0) {
        $entries = $highCompression.ToArray()
        Push-Location -LiteralPath $player
        try {
            & $SevenZipPath a -tzip -sae -mm=Deflate -mx=7 -mfb=128 -mpass=2 -mmt=6 -bb1 -bd -y -- $payload @entries
            if ($LASTEXITCODE -ne 0) { throw "ZIP compression failed ($LASTEXITCODE)." }
        } finally { Pop-Location }
    }

    if ($Full) {
        Add-Type -AssemblyName System.Drawing
        $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
        $art = Join-Path $root 'Assets\Art\UI\Lobby\Title.png'
        $launcher = Join-Path $PSScriptRoot 'AdventureLauncher.cs'
        $updates = Join-Path $PSScriptRoot 'AdventureUpdates.cs'
        [IO.File]::WriteAllBytes($publicKey, $key.ExportCspBlob($false))
        [IO.File]::WriteAllText($index, $body, $utf8)
        $appIcon = [Drawing.Icon]::ExtractAssociatedIcon($sources['Adventure.exe'])
        $iconStream = [IO.File]::Create($icon)
        try { $appIcon.Save($iconStream) } finally { $iconStream.Dispose(); $appIcon.Dispose() }
        & $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.Core.dll "/win32icon:$icon" "/resource:$payload,Game.zip" "/resource:$index,Files.txt" "/resource:$art,Title.png" "/resource:$publicKey,PatchKey.bin" "/out:$pending" $launcher $updates
        if ($LASTEXITCODE) { throw 'Launcher compilation failed' }
        $check = Start-Process -FilePath $pending -ArgumentList '-batchmode','-verify-package' -WindowStyle Hidden -PassThru -Wait
        if ($check.ExitCode -ne 0) { throw 'Embedded game verification failed' }
        Publish-AdventureFile $pending $exe
        Publish-AdventureFile $index $baseIndex
        foreach ($obsolete in $patch, $state) {
            if ([IO.File]::Exists($obsolete)) { Remove-Item -LiteralPath $obsolete }
        }
        Get-Item -LiteralPath $exe | Select-Object FullName,Length
    } else {
        $check = Start-Process -FilePath $exe -ArgumentList '-batchmode','-verify-patch',('"' + $pending + '"') -WindowStyle Hidden -PassThru -Wait
        if ($check.ExitCode -ne 0) { throw 'Patch verification failed. Check the base EXE, manifest and publisher key.' }
        $patchHash = (Get-FileHash -LiteralPath $pending -Algorithm SHA256).Hash
        [IO.File]::WriteAllText($index, "$baseID $targetID $revision $patchHash", $utf8)
        Publish-AdventureFile $pending $patch
        Publish-AdventureFile $index $state
        Get-Item -LiteralPath $patch | Select-Object FullName,Length
    }
    foreach ($obsolete in (Join-Path $stage 'Game.zip'), (Join-Path $root 'Builds\Adventure-Win64.zip')) {
        if ([IO.File]::Exists($obsolete)) { Remove-Item -LiteralPath $obsolete }
    }
} finally {
    if ($key) { $key.Dispose() }
    foreach ($temp in $guidePath, $pending, $payload, $index, $icon, $publicKey) {
        if ([IO.File]::Exists($temp)) { Remove-Item -LiteralPath $temp -Force }
    }
}
