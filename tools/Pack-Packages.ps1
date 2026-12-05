$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$core = 'TimingShow\bin\Release'
$ui = 'TimingShow.UI\bin\Release\TimingShow.UI.dll'

function New-Package([string]$path, [array]$files) {
    $temp = "$path.new"
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force }
    $archive = [System.IO.Compression.ZipFile]::Open($temp, 'Create')
    try {
        foreach ($file in $files) {
            if (-not (Test-Path $file.Source -PathType Leaf)) { throw "Build output not found: $($file.Source)" }
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Resolve-Path $file.Source).ProviderPath, $file.Name)
        }
    }
    finally {
        $archive.Dispose()
    }

    if (Test-Path -LiteralPath $path) {
        try {
            Remove-Item -LiteralPath $path -Force -ErrorAction Stop
        }
        catch {
            Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue
            throw "Cannot replace $path because another program is using it. Close the program that has the file open and run the packaging again."
        }
    }

    Move-Item -LiteralPath $temp -Destination $path
}

New-Package 'TimingShow.UMM.zip' @(
    @{ Name = 'TimingShow.dll'; Source = "$core\TimingShow.dll" },
    @{ Name = 'TimingShow.UI.dll'; Source = $ui },
    @{ Name = 'TimingShow.Updater.dll'; Source = 'TimingShow.Updater\bin\Release\TimingShow.Updater.dll' },
    @{ Name = 'TimingShow.Loader.UMM.dll'; Source = 'TimingShow.Loader.UMM\bin\Release\TimingShow.Loader.UMM.dll' },
    @{ Name = 'Info.json'; Source = 'TimingShow.Loader.UMM\bin\Release\Info.json' },
    @{ Name = 'lang.json'; Source = "$core\lang.json" }
)

New-Package 'TimingShow.Melon.zip' @(
    @{ Name = 'Mods/TimingShow.Loader.Melon.dll'; Source = 'TimingShow.Loader.Melon\bin\Release\TimingShow.Loader.Melon.dll' },
    @{ Name = 'UserLibs/TimingShow/TimingShow.dll'; Source = "$core\TimingShow.dll" },
    @{ Name = 'UserLibs/TimingShow/TimingShow.UI.dll'; Source = $ui },
    @{ Name = 'UserLibs/TimingShow/TimingShow.Updater.dll'; Source = 'TimingShow.Updater\bin\Release\TimingShow.Updater.dll' },
    @{ Name = 'UserLibs/TimingShow/lang.json'; Source = "$core\lang.json" },
    @{ Name = 'Plugins/TimingShow.UpdateBootstrap.dll'; Source = 'TimingShow.UpdateBootstrap\bin\Release\TimingShow.UpdateBootstrap.dll' }
)
