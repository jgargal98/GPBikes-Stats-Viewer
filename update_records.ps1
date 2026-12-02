# Reads the GP Bikes records.ini and the latest telemetry sessions (gpbstats plugin
# and built-in plugin), writes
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

function Read-Shared([string]$path, [Text.Encoding]$enc) {
    # The game may still be writing the current session; open it without locking
    $fs = New-Object IO.FileStream($path, 'Open', 'Read', 'ReadWrite')
    $reader = New-Object IO.StreamReader($fs, $enc)
    try { return $reader.ReadToEnd() } finally { $reader.Close() }
}

# Sessions from the gpbstats plugin: <stamp>.jsonl (official times) + <stamp>.csv (telemetry)
$statsDir = Join-Path $gpbDocs 'gpbstats'
# A custom output_folder in gpbstats.ini is honoured when the viewer sits inside the
# GP Bikes folder (next to "plugins"), as the README suggests
$pluginIni = Join-Path (Split-Path $here -Parent) 'plugins\gpbstats.ini'
if (Test-Path $pluginIni) {
    $m = Select-String -Path $pluginIni -Pattern '^\s*output_folder\s*=\s*(.+?)\s*$' | Select-Object -First 1
    if ($m) { $statsDir = $m.Matches[0].Groups[1].Value }
}
$candidates = New-Object System.Collections.Generic.List[object]
$runStarts = New-Object System.Collections.Generic.List[datetime]
foreach ($jsonl in (Get-ChildItem -Path $statsDir -Filter '*.jsonl' -File -ErrorAction SilentlyContinue)) {
    $csvPath = [IO.Path]::ChangeExtension($jsonl.FullName, '.csv')
    if (-not (Test-Path $csvPath)) { continue }
    try { $events = Read-Shared $jsonl.FullName (New-Object Text.UTF8Encoding $false) } catch { continue }
    # Each run start matches the file name the built-in plugin gives the same run
    foreach ($m in [regex]::Matches($events, '"type":"run","at":"([0-9T:-]+)"')) {
        $runStarts.Add([datetime]::ParseExact($m.Groups[1].Value, "yyyy-MM-dd'T'HH:mm:ss", $inv))
    }
    $candidates.Add([pscustomobject]@{ Time = $jsonl.LastWriteTime; Size = (Get-Item $csvPath).Length; Name = $jsonl.Name; Events = $events; Csv = $csvPath })
}

# The built-in telemetry plugin writes PiBoSo CSV files to the GP Bikes documents folder.
# Runs also recorded by gpbstats are skipped: its times are official.
foreach ($csv in (Get-ChildItem -Path $gpbDocs -Filter '*.csv' -File -ErrorAction SilentlyContinue)) {
    $started = [datetime]::MinValue
    if ([datetime]::TryParseExact($csv.BaseName, 'yyyy-MM-dd_HH-mm-ss', $inv, 'None', [ref]$started) -and
        ($runStarts | Where-Object { [Math]::Abs(($_ - $started).TotalSeconds) -le 3 })) { continue }
    $candidates.Add([pscustomobject]@{ Time = $csv.LastWriteTime; Size = $csv.Length; Name = $csv.Name; Events = $null; Csv = $csv.FullName })
}

$sessions = New-Object System.Collections.Generic.List[string]
$total = 0
foreach ($c in ($candidates | Sort-Object Time -Descending)) {
    if ($sessions.Count -ge $maxSessions -or ($total + $c.Size) -gt $maxBytes) { break }
    if ($c.Events -ne $null) {
        try { $text = Read-Shared $c.Csv ([Text.Encoding]::ASCII) } catch { continue }
        $sessions.Add('{"name":' + (ConvertTo-JsonString $c.Name) + ',"events":' + (ConvertTo-JsonText $c.Events) + ',"text":' + (ConvertTo-JsonText $text) + '}')
    }
    else {
        try { $text = Read-Shared $c.Csv ([Text.Encoding]::GetEncoding(1252)) } catch { continue }
        if (-not $text.StartsWith('"Format","PiBoSo CSV File"')) { continue }
        $sessions.Add('{"name":' + (ConvertTo-JsonString $c.Name) + ',"text":' + (ConvertTo-JsonText $text) + '}')
    }
    $total += $c.Size
}
$tele = "window.GPB_TELEMETRY=[" + ($sessions -join ',') + "];`r`n"
[IO.File]::WriteAllText($teleOut, $tele, (New-Object Text.UTF8Encoding $false))

Start-Process $page
