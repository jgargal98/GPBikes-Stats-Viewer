# Reads the GP Bikes records.ini, writes records_data.js next to this script
# and opens the records comparison page with the fresh data.
# Compatible with Windows PowerShell 5.1.

$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture

$here = $PSScriptRoot
$page = Join-Path $here 'index.html'
$out  = Join-Path $here 'records_data.js'

# Documents may be redirected (e.g. OneDrive), so ask Windows for the real path
$docs = [Environment]::GetFolderPath('MyDocuments')
$profiles = Join-Path $docs 'PiBoSo\GP Bikes\profiles'

# With several profiles, use the one played most recently
$ini = Get-ChildItem -Path $profiles -Filter 'records.ini' -Recurse -ErrorAction SilentlyContinue |
       Sort-Object LastWriteTime -Descending | Select-Object -First 1

function ConvertTo-JsonString([string]$s) {
    # Minimal JSON string escaping for track and bike names
    $s = $s.Replace('\', '\\').Replace('"', '\"')
    $s = [regex]::Replace($s, '[\x00-\x1f]', { param($m) '\u{0:x4}' -f [int][char]$m.Value })
    # Keep the output safe inside a <script> element
    return '"' + $s.Replace('</', '<\/') + '"'
}

if ($ini) {
    # GP Bikes writes the file in the Windows ANSI code page
    $lines = [IO.File]::ReadAllLines($ini.FullName, [Text.Encoding]::GetEncoding(1252))
    $section = $null
    $items = New-Object System.Collections.Generic.List[string]

    foreach ($raw in $lines) {
        $line = $raw.Trim()
        if ($line -eq '' -or $line.StartsWith(';')) { continue }
        if ($line -match '^\[(.+)\]$') { $section = $Matches[1]; continue }
        # Record line: Bike_Id=<seconds> <unix timestamp>
        if ($section -and $line -match '^([^=]+)=\s*([\d.]+)\s+(\d+)') {
            $bike = $Matches[1].Trim()
            $time = [double]::Parse($Matches[2], $inv).ToString('0.###', $inv)
            $items.Add('[' + (ConvertTo-JsonString $section) + ',' + (ConvertTo-JsonString $bike) + ',' + $time + ',' + $Matches[3] + ']')
        }
    }

    $stamp = $ini.LastWriteTime.ToString('yyyy-MM-dd HH:mm')
    $js = "window.GPB_STAMP=" + (ConvertTo-JsonString $stamp) + ";`r`n" +
          "window.GPB_RECORDS=[" + ($items -join ',') + "];`r`n"
    # UTF-8 without BOM, matching the page's charset
    [IO.File]::WriteAllText($out, $js, (New-Object Text.UTF8Encoding $false))
}
else {
    # No records found: the page falls back to the data it already has
    Write-Warning "records.ini not found under $profiles"
}

Start-Process $page
