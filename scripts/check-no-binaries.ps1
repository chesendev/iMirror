# Run with pwsh ./scripts/check-no-binaries.ps1. Checks the index, not history.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
# Only the root engine directory is reserved. src/iMirror.Core/Engine contains C#.
$forbidden = @(
    ':(top,icase,glob)**/*.exe'
    ':(top,icase,glob)**/*.dll'
    ':(top,icase,glob)engine/**'
)
try {
    $hits = @(git -C $root ls-files --cached -- @forbidden)
    if ($LASTEXITCODE -ne 0) { throw 'Unable to read the Git index.' }
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 2
}
if ($hits.Count -gt 0) {
    [Console]::Error.WriteLine('Remove these files from the index before committing:')
    foreach ($hit in $hits) { [Console]::Error.WriteLine($hit) }
    exit 1
}
exit 0
