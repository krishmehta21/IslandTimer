param([Parameter(Mandatory=$true)][string]$OutDir)

$OutDir = $OutDir.TrimEnd('\', '/')
$makepri = Get-ChildItem (Join-Path $env:USERPROFILE '.nuget\packages\microsoft.windows.sdk.buildtools') -Recurse -Filter 'makepri.exe' -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\' } |
    Select-Object -First 1 -ExpandProperty FullName

if (-not $makepri) {
    Write-Warning "makepri.exe not found; skipping resources.pri generation."
    exit 0
}

$tmpPriRoot = Join-Path $env:TEMP ('IslandDeskPri_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tmpPriRoot | Out-Null

try {
    Copy-Item (Join-Path $OutDir '*.pri') $tmpPriRoot -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $tmpPriRoot 'resources.pri') -ErrorAction SilentlyContinue
    Get-ChildItem $OutDir -Recurse -File | Where-Object {
        ($_.Extension -in '.xbf', '.xaml', '.png', '.ico') -and
        ($_.FullName -notmatch '\\Microsoft\.UI\.Xaml\\')
    } | ForEach-Object {
        $rel = $_.FullName.Substring($OutDir.Length + 1)
        $dest = Join-Path $tmpPriRoot $rel
        New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
        Copy-Item $_.FullName $dest -Force
    }

    # Include all compiled XBF files from IslandDesk.Widgets.* and IslandDesk.Theming
    # so ms-appx:///IslandDesk.Widgets.<Name>/<View>.xaml resolves in resources.pri.
    $srcRoot = Join-Path (Split-Path $PSScriptRoot -Parent) 'src'
    $cfgName = if ($OutDir -match '\\Debug\\') { 'Debug' } else { 'Release' }
    Get-ChildItem $srcRoot -Directory | Where-Object { $_.Name -like 'IslandDesk.Widgets.*' -or $_.Name -eq 'IslandDesk.Theming' } | ForEach-Object {
        $projName = $_.Name
        $projBin = Join-Path $_.FullName "bin\x64\$cfgName\net8.0-windows10.0.22621.0"
        if (-not (Test-Path $projBin)) { return }
        Get-ChildItem $projBin -Recurse -File -Filter '*.xbf' | ForEach-Object {
            $relInside = $_.FullName.Substring($projBin.Length + 1)
            $destPri = Join-Path (Join-Path $tmpPriRoot $projName) $relInside
            New-Item -ItemType Directory -Force -Path (Split-Path $destPri) | Out-Null
            Copy-Item $_.FullName $destPri -Force

            $destOut = Join-Path (Join-Path $OutDir $projName) $relInside
            New-Item -ItemType Directory -Force -Path (Split-Path $destOut) | Out-Null
            Copy-Item $_.FullName $destOut -Force
        }
    }

    $cfg = Join-Path $env:TEMP ('priconfig_' + [guid]::NewGuid().ToString('N') + '.xml')
    $pri = Join-Path $OutDir 'resources.pri'
    & $makepri createconfig /cf $cfg /dq en-US /o | Out-Null
    & $makepri new /pr $tmpPriRoot /cf $cfg /in IslandDesk.App /of $pri /o | Out-Null
    Remove-Item $cfg -Force -ErrorAction SilentlyContinue

    # Keep Desktop shortcut always linked to the latest built executable
    $exePath = Join-Path $OutDir 'IslandDesk.App.exe'
    $icoPath = Join-Path $OutDir 'Assets\AppIcon.ico'
    $srcIco = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\IslandDesk.App\Assets\AppIcon.ico'
    if (-not (Test-Path $icoPath) -and (Test-Path $srcIco)) {
        New-Item -ItemType Directory -Force -Path (Split-Path $icoPath) | Out-Null
        Copy-Item $srcIco $icoPath -Force
    }
    if (Test-Path $exePath) {
        $desktop = [Environment]::GetFolderPath('Desktop')
        $lnkPath = Join-Path $desktop 'Tessera.lnk'
        $wsh = New-Object -ComObject WScript.Shell
        $sc = $wsh.CreateShortcut($lnkPath)
        $sc.TargetPath = $exePath
        $sc.WorkingDirectory = $OutDir
        if (Test-Path $icoPath) { $sc.IconLocation = "$icoPath,0" }
        $sc.Description = 'Tessera — Floating Island, Hub & Desktop Widgets'
        $sc.Save()
    }
}
finally {
    Remove-Item $tmpPriRoot -Recurse -Force -ErrorAction SilentlyContinue
}
