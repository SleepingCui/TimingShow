$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$core = 'TimingShow\bin\Release'
$calc = 'TimingShow.Calc\bin\Release\TS.Component.Calc.dll'
$ui = 'TimingShow.UI\bin\Release\TS.Component.UI.dll'

function New-Package([string]$path, [array]$files) {
    if (Test-Path $path) { Remove-Item -LiteralPath $path -Force }
    $archive = [System.IO.Compression.ZipFile]::Open($path, 'Create')
    try {
        foreach ($file in $files) {
            if (-not (Test-Path $file.Source -PathType Leaf)) { throw "Build output not found: $($file.Source)" }
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Resolve-Path $file.Source).ProviderPath, $file.Name)
        }
    }
    finally {
        $archive.Dispose()
    }
}

New-Package 'TimingShow.UMM.zip' @(
    @{ Name = 'TimingShow.dll'; Source = "$core\TimingShow.dll" },
    @{ Name = 'Components/TS.Component.Calc.dll'; Source = $calc },
    @{ Name = 'Components/TS.Component.UI.dll'; Source = $ui },
    @{ Name = 'TimingShow.Updater.dll'; Source = 'TimingShow.Updater\bin\Release\TimingShow.Updater.dll' },
    @{ Name = 'TimingShow.Loader.UMM.dll'; Source = 'TimingShow.Loader.UMM\bin\Release\TimingShow.Loader.UMM.dll' },
    @{ Name = 'Info.json'; Source = 'TimingShow.Loader.UMM\bin\Release\Info.json' },
    @{ Name = 'lang.json'; Source = "$core\lang.json" }
)

New-Package 'TimingShow.Melon.zip' @(
    @{ Name = 'Mods/TimingShow.dll'; Source = "$core\TimingShow.dll" },
    @{ Name = 'Mods/Components/TS.Component.Calc.dll'; Source = $calc },
    @{ Name = 'Mods/Components/TS.Component.UI.dll'; Source = $ui },
    @{ Name = 'Mods/TimingShow.Updater.dll'; Source = 'TimingShow.Updater\bin\Release\TimingShow.Updater.dll' },
    @{ Name = 'Mods/TimingShow.Loader.Melon.dll'; Source = 'TimingShow.Loader.Melon\bin\Release\TimingShow.Loader.Melon.dll' },
    @{ Name = 'Mods/lang.json'; Source = "$core\lang.json" },
    @{ Name = 'Plugins/TimingShow.UpdateBootstrap.dll'; Source = 'TimingShow.UpdateBootstrap\bin\Release\TimingShow.UpdateBootstrap.dll' }
)

New-Package 'TimingShow.Components.zip' @(
    @{ Name = 'TS.Component.Calc.dll'; Source = $calc },
    @{ Name = 'TS.Component.UI.dll'; Source = $ui }
)
