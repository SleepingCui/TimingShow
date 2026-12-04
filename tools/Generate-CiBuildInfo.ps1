param(
    [Parameter(Mandatory = $true)]
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'

$commit = $env:GITHUB_SHA
if (-not $commit -and (Get-Command git -ErrorAction SilentlyContinue)) {
    $commit = & git -C (Split-Path -Parent $PSScriptRoot) rev-parse --short=7 HEAD 2>$null
}
if ($commit) { $commit = $commit.Trim() }
if ($commit -and $commit.Length -gt 7) { $commit = $commit.Substring(0, 7) }
if (-not $commit -or $commit -notmatch '^[0-9a-fA-F]{7}$') {
    $commit = 'unknown'
    Write-Warning 'Unable to determine the commit hash for the CI build.'
}

$buildTime = [DateTime]::UtcNow.ToString('yyyy-MM-dd HH:mm:ss', [Globalization.CultureInfo]::InvariantCulture) + ' UTC'

$content = @"
namespace TimingShow.Options
{
    internal static class CiBuildInfo
    {
        internal const string CommitHash = "$commit";
        internal const string BuildTime = "$buildTime";
    }
}
"@

$directory = [IO.Path]::GetDirectoryName($OutputPath)
if ($directory -and -not (Test-Path -LiteralPath $directory)) { New-Item -ItemType Directory -Force -Path $directory | Out-Null }

[IO.File]::WriteAllText($OutputPath, $content, (New-Object Text.UTF8Encoding($false)))
