# GPBikes Stats Viewer

A small offline page to browse and compare your personal best laps in [GP Bikes](https://www.gp-bikes.com/).

GP Bikes stores your best lap for every track and bike in `records.ini`. This page reads that file and lets you:

- **Track view**: pick a track and see the best lap in each category, sorted by time with the gap to the fastest, plus the full list of bikes you have ridden there.
- **Compare bikes**: pick two bikes and see every track where you have a lap with both, the gap on each one, how many tracks each bike wins and the average difference.

Bikes are grouped into categories from their folder name (MotoGP, Classic MotoGP, Moto2, WorldSBK, stock superbikes, supersport and middleweight, minibikes). You can reassign any bike from the page; the choice is kept in your browser.

## Usage

### Automatic (Windows)

Double-click **`Open records.bat`**. It runs `update_records.ps1`, which:

1. Finds `records.ini` under `Documents\PiBoSo\GP Bikes\profiles` (the most recently played profile if there are several).
2. Writes the records to `records_data.js` next to the page.
3. Opens `index.html` in your default browser with the fresh data.

Tip: right-click the `.bat` file and choose *Send to > Desktop (create shortcut)*.

### Manual

Open `index.html` and use **Load records.ini** to pick the file from your profile folder.

## Files

| File | Purpose |
| --- | --- |
| `index.html` | The page. Self-contained: no build step, no server. |
| `update_records.ps1` | Converts `records.ini` into `records_data.js` and opens the page. |
| `Open records.bat` | Double-click launcher for the script. |
| `records_data.js` | Generated locally, ignored by Git. |

## Limitations

- `records.ini` only stores the total lap time, so sector times are not available.
- Category detection is name based; bikes with unusual folder names fall into *Other* until you reassign them.
