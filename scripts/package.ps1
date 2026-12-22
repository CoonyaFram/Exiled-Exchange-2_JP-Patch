#requires -Version 7.0
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+$')]
    [string]$Tag
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$exe = Join-Path $root 'EE2-JP.exe'
$notes = Join-Path $root "docs/releases/$Tag.md"
if (-not (Test-Path -LiteralPath $notes -PathType Leaf)) { throw "Missing release notes for $Tag" }

& (Join-Path $root 'src/Build.cmd')
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$version = [System.Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString(3)
if ($Tag -cne "v$version") { throw "Tag $Tag does not match assembly version $version" }
$release = Get-Content -LiteralPath (Join-Path $root 'lib/release.json') -Raw | ConvertFrom-Json
if ($release.version -cne $version) { throw 'Patch and assembly versions do not match' }
[void][datetime]::ParseExact($release.published, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)

# Only package these files. Never include EE2, a user's backup or a test fixture.
$files = @(
    'EE2-JP.exe', 'LICENSE', 'labels.json', '使い方.txt',
    'lib/archive.cjs', 'lib/bridge.cjs', 'lib/direct.cjs', 'lib/display.cjs', 'lib/localize.cjs', 'lib/release.json',
    'src/Build.cmd', 'src/EE2-JP.ico', 'src/Engine.cs', 'src/Installations.cs', 'src/Portable.cs',
    'src/Status.cs', 'src/Window.cs', 'src/Window.xaml'
)
$name = "EE2-JP-Windows-$Tag.zip"
$zipPath = Join-Path $dist $name
$prefix = "EE2-JP-$Tag/"
[System.IO.Directory]::CreateDirectory($dist) | Out-Null
$stream = [System.IO.File]::Open($zipPath, 'Create', 'ReadWrite', 'None')
try {
    $archive = [System.IO.Compression.ZipArchive]::new($stream, 'Create')
    try {
        foreach ($file in $files) {
            $source = Join-Path $root $file
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, $source, ($prefix + $file), 'Optimal'
            ) | Out-Null
        }
    } finally { $archive.Dispose() }
} finally { $stream.Dispose() }

$archive = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    if ($archive.Entries.Count -ne $files.Count) { throw 'Unexpected ZIP contents' }
    foreach ($file in $files) {
        $entry = $archive.GetEntry($prefix + $file)
        if ($null -eq $entry) { throw "Missing ZIP entry $file" }
        $stream = $entry.Open()
        try { $actual = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
        finally { $stream.Dispose() }
        if ($actual -ne (Get-FileHash -LiteralPath (Join-Path $root $file) -Algorithm SHA256).Hash) {
            throw "ZIP verification failed for $file"
        }
    }
} finally { $archive.Dispose() }

$hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText("$zipPath.sha256", "$hash  $name`n", [System.Text.Encoding]::ASCII)
Write-Output "$Tag  $name  SHA-256 $hash"
