param(
    [string]$OutputDirectory = $PSScriptRoot + '\..'
)

$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$repo = (Resolve-Path -LiteralPath ($PSScriptRoot + '\..')).ProviderPath
$root = (Resolve-Path -LiteralPath $OutputDirectory).ProviderPath
$core = 'TimingShow\bin\Release'
$ui = 'TimingShow.UI\bin\Release\TimingShow.UI.dll'
# 1.9.5 updates still validate a non-empty lang.json; current runtime reads Lang/*.json.
$legacyLanguage = 'tools\LegacyLanguage.json'

function New-Package([string]$name, [array]$files) {
    $path = Join-Path $root $name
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

    $read = [System.IO.Compression.ZipFile]::OpenRead($temp)
    try {
        $written = $read.Entries | ForEach-Object { $_.FullName }
    }
    finally {
        $read.Dispose()
    }

    $expected = ($files | ForEach-Object { $_.Name } | Sort-Object) -join '|'
    $actual = ($written | Sort-Object) -join '|'
    if ($actual -ne $expected) {
        Remove-Item -LiteralPath $temp -Force
        throw "$name entries are $actual, expected $expected."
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

Push-Location -LiteralPath $repo
try {
    $languages = @(Get-ChildItem -LiteralPath "$core\Lang" -Filter '*.json' -File | Sort-Object Name)
    if ($languages.Count -eq 0) { throw "Language files not found: $core\Lang" }
    if (-not (Test-Path -LiteralPath $legacyLanguage -PathType Leaf)) { throw "Legacy language file not found: $legacyLanguage" }

    New-Package 'TimingShow.UMM.zip' (@(
        @{ Name = 'TimingShow.dll'; Source = "$core\TimingShow.dll" },
        @{ Name = 'TimingShow.UI.dll'; Source = $ui },
        @{ Name = 'TimingShow.Updater.dll'; Source = 'TimingShow.Updater\bin\Release\TimingShow.Updater.dll' },
        @{ Name = 'TimingShow.Loader.UMM.dll'; Source = 'TimingShow.Loader.UMM\bin\Release\TimingShow.Loader.UMM.dll' },
        @{ Name = 'Info.json'; Source = 'TimingShow.Loader.UMM\bin\Release\Info.json' },
        @{ Name = 'lang.json'; Source = $legacyLanguage }
    ) + @($languages | ForEach-Object { @{ Name = "Lang/$($_.Name)"; Source = $_.FullName } }))

    New-Package 'TimingShow.Melon.zip' (@(
        @{ Name = 'Mods/TimingShow.Loader.Melon.dll'; Source = 'TimingShow.Loader.Melon\bin\Release\TimingShow.Loader.Melon.dll' },
        @{ Name = 'UserLibs/TimingShow/TimingShow.dll'; Source = "$core\TimingShow.dll" },
        @{ Name = 'UserLibs/TimingShow/TimingShow.UI.dll'; Source = $ui },
        @{ Name = 'UserLibs/TimingShow/TimingShow.Updater.dll'; Source = 'TimingShow.Updater\bin\Release\TimingShow.Updater.dll' },
        @{ Name = 'Plugins/TimingShow.UpdateBootstrap.dll'; Source = 'TimingShow.UpdateBootstrap\bin\Release\TimingShow.UpdateBootstrap.dll' },
        @{ Name = 'UserLibs/TimingShow/lang.json'; Source = $legacyLanguage }
    ) + @($languages | ForEach-Object { @{ Name = "UserLibs/TimingShow/Lang/$($_.Name)"; Source = $_.FullName } }))
}
finally {
    Pop-Location
}
