# Fails if any log fixture contains a value that is not one of the documented
# redaction placeholders (tests/fixtures/logs/*/README.md, "Redaction").
# Prints only the file, line number and kind of finding, never the value itself.
# Works on Windows PowerShell 5.1 and PowerShell 7.
[CmdletBinding()]
param(
    [string]$Root
)
$ErrorActionPreference = 'Stop'
if (-not $Root) {
    # $PSScriptRoot is empty inside param defaults on Windows PowerShell 5.1.
    $Root = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..\tests\fixtures\logs'
}

$rules = @(
    @{ Kind = 'MAC address';  Pattern = '(?i)\b(?:[0-9a-f]{2}:){5}[0-9a-f]{2}\b';                         Allowed = '^02:00:00:00:00:0[1-9]$' },
    @{ Kind = 'IPv4 address'; Pattern = '\b(?:\d{1,3}\.){3}\d{1,3}\b';                                      Allowed = '^(?:192\.0\.2\.\d{1,3}|127\.0\.0\.1|0\.0\.0\.0)$' },
    @{ Kind = 'UUID';         Pattern = '(?i)\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b'; Allowed = '^00000000-0000-4000-8000-0000000000[0-9]{2}$' },
    @{ Kind = 'DACP-ID';      Pattern = '(?<=DACP-ID: )[0-9A-Fa-f]+';                                       Allowed = '^0{15}[1-9]$' },
    @{ Kind = 'Windows user'; Pattern = '(?i)(?<=[a-z]:\\{1,2}users\\{1,2})[^\\\s"]+';                       Allowed = '^(?i:user|public)$' }
)

# Plist values that identify a pairing or a session. Each must decode to the
# documented filler bytes, or equal the documented placeholder integer.
$plist = @(
    @{ Key = 'pk';  Bytes = 32; Fill = 1 },
    @{ Key = 'eiv'; Bytes = 16; Fill = 2 }
)
$connectionIdPlaceholder = '1111111111111111111'

$failures = New-Object System.Collections.Generic.List[string]
$files = Get-ChildItem -LiteralPath $Root -Recurse -File -Filter '*.txt'
if (-not $files) { throw "No fixtures found under $Root" }

foreach ($file in $files) {
    $relative = $file.FullName.Substring((Resolve-Path $Root).Path.Length).TrimStart('\', '/')
    $text = [IO.File]::ReadAllText($file.FullName, [Text.Encoding]::UTF8)
    $lines = $text -split "`r?`n"

    for ($i = 0; $i -lt $lines.Count; $i++) {
        foreach ($rule in $rules) {
            foreach ($m in [regex]::Matches($lines[$i], $rule.Pattern)) {
                if ($m.Value -notmatch $rule.Allowed) {
                    $failures.Add("${relative}:$($i + 1): $($rule.Kind) is not a placeholder")
                }
            }
        }
    }

    foreach ($p in $plist) {
        $pattern = '<key>' + $p.Key + '</key>\s*<data>(?<v>[^<]*)</data>'
        foreach ($m in [regex]::Matches($text, $pattern)) {
            $line = ($text.Substring(0, $m.Index) -split "`n").Count
            try { $bytes = [Convert]::FromBase64String(($m.Groups['v'].Value -replace '\s', '')) }
            catch { $failures.Add("${relative}:${line}: $($p.Key) is not valid base64"); continue }
            $isFiller = ($bytes.Length -eq $p.Bytes) -and (@($bytes | Where-Object { $_ -ne $p.Fill }).Count -eq 0)
            if (-not $isFiller) {
                $failures.Add("${relative}:${line}: $($p.Key) must be $($p.Bytes) bytes of 0x0$($p.Fill)")
            }
        }
    }

    $idPattern = '(?:<key>streamConnectionID</key>\s*<integer>|streamConnectionID \(needed for AES-CTR video decryption key and iv\): )(?<v>-?\d+)'
    foreach ($m in [regex]::Matches($text, $idPattern)) {
        if ($m.Groups['v'].Value -ne $connectionIdPlaceholder) {
            $line = ($text.Substring(0, $m.Index) -split "`n").Count
            $failures.Add("${relative}:${line}: streamConnectionID is not the placeholder")
        }
    }
}

if ($failures.Count) {
    $failures | ForEach-Object { Write-Output $_ }
    [Console]::Error.WriteLine("FAIL: $($failures.Count) unredacted value(s) in $($files.Count) fixture file(s).")
    exit 1
}
Write-Output "OK: $($files.Count) fixture file(s) contain only documented placeholders."
