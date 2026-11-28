# Reads the GP Bikes records.ini and the latest telemetry sessions, writes
# records_data.js and telemetry_data.js next to this script and opens the page.
# Compatible with Windows PowerShell 5.1.

$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture

$here = $PSScriptRoot
$page = Join-Path $here 'index.html'
$out  = Join-Path $here 'records_data.js'
$teleOut = Join-Path $here 'telemetry_data.js'

# Telemetry sessions handed to the page: newest first, capped so the page stays responsive
$maxSessions = 6
$maxBytes = 80MB

# Documents may be redirected (e.g. OneDrive), so ask Windows for the real path
$docs = [Environment]::GetFolderPath('MyDocuments')
$gpbDocs = Join-Path $docs 'PiBoSo\GP Bikes'
$profiles = Join-Path $gpbDocs 'profiles'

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

function ConvertTo-JsonText([string]$s) {
    # Fast escaping for large CSV texts (no per-character callbacks)
    $s = $s.Replace('\', '\\').Replace('"', '\"').Replace("`r", '').Replace("`n", '\n').Replace("`t", '\t')
    return '"' + $s.Replace('</', '<\/') + '"'
}

# The built-in telemetry plugin writes PiBoSo CSV files to the GP Bikes documents folder
$csvs = Get-ChildItem -Path $gpbDocs -Filter '*.csv' -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending
$sessions = New-Object System.Collections.Generic.List[string]
$total = 0
foreach ($csv in $csvs) {
    if ($sessions.Count -ge $maxSessions -or ($total + $csv.Length) -gt $maxBytes) { break }
    try {
        # The game may still be writing the current session; open it without locking
        $fs = New-Object IO.FileStream($csv.FullName, 'Open', 'Read', 'ReadWrite')
        $reader = New-Object IO.StreamReader($fs, [Text.Encoding]::GetEncoding(1252))
        $text = $reader.ReadToEnd()
        $reader.Close()
    }
    catch { continue }
    if (-not $text.StartsWith('"Format","PiBoSo CSV File"')) { continue }
    $sessions.Add('{"name":' + (ConvertTo-JsonString $csv.Name) + ',"text":' + (ConvertTo-JsonText $text) + '}')
    $total += $csv.Length
}
$tele = "window.GPB_TELEMETRY=[" + ($sessions -join ',') + "];`r`n"
[IO.File]::WriteAllText($teleOut, $tele, (New-Object Text.UTF8Encoding $false))

Start-Process $page
