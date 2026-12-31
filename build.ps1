<#
.SYNOPSIS
  Builds every mod in this repo into ready-to-install folders and release zips.

.EXAMPLE
  .\build.ps1                       # build all, output in .\dist
  .\build.ps1 -Install              # also copy the mods into the game's Mods folder
  .\build.ps1 -GameDir "D:\Games\7 Days To Die"
  .\build.ps1 -Only ClientTweaks    # just one mod (folder name)
#>
param(
    [string]$GameDir,
    [switch]$Install,
    [string[]]$Only
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

$root = $PSScriptRoot
$dist = Join-Path $root 'dist'

# Folder in repo -> folder name in Mods\ (and the .csproj, if the mod has code)
$mods = @(
    # Merged mods (2026-12-30): each holds several old mods as parts, switched in features.txt / Config/*.xml.
    # The old folders keep only mod.json + ModInfo.xml (deprecated, for the website redirect) and are not built.
    @{ Dir = 'ServerFixes';        Name = 'AzraelServerFixes';        Project = 'src/AzraelServerFixes.csproj' },
    @{ Dir = 'SpawnControl';       Name = 'AzraelSpawnControl';       Project = 'src/AzraelSpawnControl.csproj' },
    @{ Dir = 'BlockGuard';         Name = 'AzraelBlockGuard';         Project = 'src/AzraelBlockGuard.csproj' },
    @{ Dir = 'ClientTweaks';       Name = 'AzraelClientTweaks';       Project = 'src/AzraelClientTweaks.csproj'; Exclude = @('*.ogg', '*.wav', '*.mp3') },
    @{ Dir = 'SmartBoxes';         Name = 'AzraelSmartBoxes';         Project = 'src/AzraelSmartBoxes.csproj' },
    # ZZ_ prefix: must load after the "Project Z 3.4.2" / "ProjectZ" folder it patches
    @{ Dir = 'ProjectZFixes';      Name = 'ZZ_AzraelProjectZFixes' },
    @{ Dir = 'KeepBackpacks';      Name = 'AzraelKeepBackpacks';      Project = 'src/AzraelKeepBackpacks.csproj'; Exclude = @('password.txt') },
    @{ Dir = 'CraftFromChests';    Name = 'AzraelCraftFromChests';    Project = 'src/CraftFromChests.csproj' },
    @{ Dir = 'UpgradeBench';       Name = 'AzraelUpgradeBench';       Project = 'src/UpgradeBench.csproj' },
    @{ Dir = 'Bait';               Name = 'AzraelBait';               Project = 'src/AzraelBait.csproj' },
    @{ Dir = 'BaitUI';             Name = 'AzraelBaitUI';             Project = 'src/AzraelBaitUI.csproj' },
    @{ Dir = 'DroneLootFilter';    Name = 'AzraelDroneLootFilter';    Project = 'src/AzraelDroneLootFilter.csproj' },
    @{ Dir = 'StorageBackpack';    Name = 'AzraelStorageBackpack';    Project = 'src/AzraelStorageBackpack.csproj' },
    @{ Dir = 'RepairPad';          Name = 'AzraelRepairPad';          Project = 'src/AzraelRepairPad.csproj' },
    # Private: built for your own server, never released (not in the release matrix; mod.json says private, so the website skips it)
    @{ Dir = 'PoiRegistry';        Name = 'AzraelPoiRegistry';        Project = 'src/AzraelPoiRegistry.csproj' },
    @{ Dir = 'Craftables';         Name = 'AzraelCraftables' },
    # CraftableSigns/ and StainedGlass/ are deprecated (merged into Craftables) and not built: installing them next to
    # AzraelCraftables would define the same blocks twice. Stub mod.json + ModInfo.xml stay for the website redirect.
    # SlotLockFix/ is deprecated too: V3.5 fixed the slot lock bug in the game itself.
    @{ Dir = 'Paints';             Name = 'AzraelPaints' },
    @{ Dir = 'TameRabbits';        Name = 'AzraelTameRabbits';        Project = 'src/AzraelTameRabbits.csproj' },
    # ZZ_ prefix: loads after "Project Z 3.4.2" so its bag size and backpack window win (works without PROJECT Z too)
    @{ Dir = 'BackpackPlus';       Name = 'ZZ_AzraelBackpackPlus' },
    # ZZ_ prefix: loads after "Project Z 3.4.2" so its knuckles/driver values win (works without PROJECT Z too)
    @{ Dir = 'KnucklesDriverTweaks'; Name = 'ZZ_AzraelKnucklesDriverTweaks' },
    # Private = gitignored files (e.g. a copyrighted sound clip) kept OUT of the public zip.
    # If present, a second "-with-sound" zip is made and -Install uses that version.
    # Exclude = gitignored files kept out of EVERY zip (e.g. discord.txt holds a secret webhook URL).
    @{ Dir = 'HonkSounds';         Name = 'AzraelHonkSounds';         Project = 'src/AzraelHonkSounds.csproj'; Private = @('K9DeathSound/k9death.*') },
    @{ Dir = 'BloodMoonSound';     Name = 'AzraelBloodMoonSound';     Project = 'src/AzraelBloodMoonSound.csproj'; Private = @('bloodmoon*.ogg', 'bloodmoon*.wav', 'bloodmoon*.mp3', 'spawn*.ogg', 'spawn*.wav', 'spawn*.mp3', 'morning*.ogg', 'morning*.wav', 'morning*.mp3', 'night*.ogg', 'night*.wav', 'night*.mp3', 'survived*.ogg', 'survived*.wav', 'survived*.mp3'); Exclude = @('discord.txt') }
)
if ($Only) { $mods = $mods | Where-Object { $Only -contains $_.Dir -or $Only -contains $_.Name } }

# Same GameDir the build uses: -GameDir, else Directory.Build.local.props, else Directory.Build.props.
if ($Install -and -not $GameDir) {
    $localProps = Join-Path $root 'Directory.Build.local.props'
    if (Test-Path $localProps) {
        $n = ([xml](Get-Content $localProps -Raw)).SelectSingleNode('//GameDir')
        if ($n) { $GameDir = $n.InnerText.Trim() }
    }
    if (-not $GameDir) {
        $GameDir = ([xml](Get-Content (Join-Path $root 'Directory.Build.props') -Raw)).SelectSingleNode('//GameDir').InnerText.Trim()
    }
}

function New-ModZip([string]$sourceDir, [string]$zipPath, [string]$folderName) {
    # Forward-slash entry names so the zip unpacks correctly on Linux servers too.
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    $zip = [System.IO.Compression.ZipFile]::Open($zipPath, 'Create')
    try {
        Get-ChildItem $sourceDir -Recurse -File | ForEach-Object {
            $rel = $_.FullName.Substring($sourceDir.Length).TrimStart('\', '/').Replace('\', '/')
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, "$folderName/$rel")
        }
    } finally { $zip.Dispose() }
}

New-Item -ItemType Directory -Force $dist | Out-Null
foreach ($m in $mods) {
    $out = Join-Path $dist $m.Name
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    $modSrc = Join-Path $root "$($m.Dir)/mod"
    Copy-Item $modSrc $out -Recurse

    # Secrets (and players' own sound files) never ship, not even in the private zip. Searches subfolders too.
    if ($m.Exclude) {
        foreach ($p in $m.Exclude) { Get-ChildItem $out -File -Recurse -Filter $p | Remove-Item -Force }
    }

    # Pull private files out of the public copy (they stay in the repo folder, gitignored)
    # A pattern may start with a part's subfolder (K9DeathSound/k9death.*); files keep that relative path.
    $privFiles = @()
    if ($m.Private) {
        foreach ($p in $m.Private) {
            $sub = Split-Path $p -Parent
            $from = if ($sub) { Join-Path $modSrc $sub } else { $modSrc }
            if (Test-Path $from) {
                foreach ($f in Get-ChildItem $from -File -Filter (Split-Path $p -Leaf)) {
                    $privFiles += [pscustomobject]@{ FullName = $f.FullName; Rel = $(if ($sub) { Join-Path $sub $f.Name } else { $f.Name }) }
                }
            }
        }
        foreach ($f in $privFiles) { Remove-Item (Join-Path $out $f.Rel) -Force }
    }

    if ($m.Project) {
        $a = @('build', (Join-Path $root "$($m.Dir)/$($m.Project)"), '-c', 'Release', '-o', $out, '--nologo', '-v', 'quiet')
        if ($GameDir) { $a += "-p:GameDir=$GameDir" }
        Write-Host "Building $($m.Name)..." -ForegroundColor Cyan
        & dotnet @a
        if ($LASTEXITCODE -ne 0) { throw "Build failed: $($m.Name)" }
    }

    $version = ([xml](Get-Content (Join-Path $out 'ModInfo.xml') -Raw)).xml.Version.value
    $zipPath = Join-Path $dist "$($m.Name)-v$version.zip"
    New-ModZip $out $zipPath $m.Name
    Write-Host "  -> dist\$($m.Name)-v$version.zip" -ForegroundColor Green

    # Private build: public files + private files, for your own game / friends only
    $installFrom = $out
    $localOut = "$out-with-sound"
    if (Test-Path $localOut) { Remove-Item $localOut -Recurse -Force }
    if ($privFiles.Count -gt 0) {
        Copy-Item $out $localOut -Recurse
        foreach ($f in $privFiles) { Copy-Item $f.FullName (Join-Path $localOut $f.Rel) }
        $privZip = Join-Path $dist "$($m.Name)-v$version-with-sound.zip"
        New-ModZip $localOut $privZip $m.Name
        Write-Host "  -> dist\$($m.Name)-v$version-with-sound.zip (PRIVATE - do not upload)" -ForegroundColor Yellow
        $installFrom = $localOut
    }

    if ($Install) {
        $target = Join-Path $GameDir "Mods/$($m.Name)"
        if (Test-Path $target) { Remove-Item $target -Recurse -Force }
        Copy-Item $installFrom $target -Recurse
        Write-Host "  -> installed to $target" -ForegroundColor Green
    }
}
