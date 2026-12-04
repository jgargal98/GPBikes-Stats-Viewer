"""Export the reference results of the current web viewer (index.html).

The desktop rewrite has to give the same answers as the web it replaces. This script
loads the real sessions in reference/fixtures into index.html, the way update_records.ps1
hands them over, runs it in headless Chrome and writes what it computes to
reference/expected:

  records.json         records.ini as the Track tab reads it
  sessions.json        every session (one per run) and its laps: times, splits, crashes...
  venues.json          per track: length, sector boundaries, and per lap its sector times,
                       the sectors that cannot set a best, and whether the lap counts
  ideals.json          the two ideal laps per track and bike, with the lap behind each part
  corners.json         corners of each lap, and every lap through the fastest lap's corners
  crashes.json         each crash: snapshot, laps without a crash there, values that stand out
  resampled.json.gz    every lap resampled every 2 m of track: time and speed

Usage (from the repository root):
  python reference/tools/export_reference.py           rewrite reference/expected
  python reference/tools/export_reference.py --check   compare with it instead (CI)

Needs Python 3.10+ and Playwright for Python with Chrome or Playwright's Chromium.
"""

import argparse
import gzip
import json
import tempfile
from pathlib import Path

from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[2]
FIXTURES = ROOT / "reference" / "fixtures"
EXPECTED = ROOT / "reference" / "expected"

# The telemetry module keeps its state in a closure: this line, added to a temporary copy
# of the page right before the module publishes its API, lets the export reach it
HOOK_ANCHOR = "window.GPBTele={render,pickTrack};"
HOOK = ("window.__gpbReference={T,allLaps,trackLength,resample,sectorFr,officialSplits,"
        "sectorTimes,badSectors,lapCounts,idealLaps,resampleIdeal,corners,cornerOf,"
        "crashInfo,cleanAt,crashFlags,offMetres,STEP};")

# Runs in the page: collects every result the reference keeps
EXPORT_JS = r"""
() => {
  const R = window.__gpbReference;
  const num = v => (Number.isFinite(v) ? v : null);
  const nums = a => (a ? Array.from(a, num) : null);
  const round = (a, d) => Array.from(a, v => (Number.isFinite(v) ? +v.toFixed(d) : null));

  const sessions = R.T.sessions.map(s => ({
    name: s.name, event: s.event, run: s.run, venue: s.venue, vehicle: s.vehicle,
    evDate: s.evDate, evTime: s.evTime, date: s.date, time: s.time, rate: s.rate,
    official: !!s.official, samples: s.col.Time.length,
    laps: s.laps.map(l => ({
      id: l.id, n: l.n, time: num(l.time), t0: num(l.t0), t1: num(l.t1), i0: l.i0, i1: l.i1,
      invalid: !!l.invalid, crash: !!l.crash, crashes: l.crashes || [],
      splits: nums(l.splits), splitD: nums(l.splitD), trap: l.trap || null,
      short: !!l.short, cover: nums(l.cover), ecu: l.ecu || null,
    })),
  }));

  const venueNames = [...new Set(R.allLaps().map(l => l.s.venue))].sort();
  const venues = venueNames.map(venue => {
    const len = R.trackLength(venue), fr = R.sectorFr(venue);
    return {
      venue, length: len, sectorFr: fr, officialSplits: R.officialSplits(venue),
      laps: R.allLaps().filter(l => l.s.venue === venue).map(l => ({
        id: l.id, sectorTimes: nums(R.sectorTimes(l, len, fr)),
        badSectors: R.badSectors(l, len, fr), counts: R.lapCounts(l, len),
        offMetres: R.offMetres(l, len),
      })),
    };
  });

  const ideals = R.idealLaps().map(l => ({
    id: l.id, venue: l.s.venue, vehicle: l.s.vehicle, micro: !!l.micro, time: l.time,
    fr: l.fr, src: l.src.map(x => ({ lap: x.l.id, v: x.v })),
    t: round(R.resampleIdeal(l, R.trackLength(l.s.venue)).t, 4),
  }));

  // Corners of each lap, and how every lap rides the corners of the track's fastest lap
  const corners = venueNames.map(venue => {
    const len = R.trackLength(venue), laps = R.allLaps().filter(l => l.s.venue === venue);
    const own = {};
    laps.forEach(l => { own[l.id] = R.corners(R.resample(l, len)).map(c => ({ ...c })); });
    const fastest = [...laps].sort((x, y) => x.time - y.time)[0];
    const cs = R.corners(R.resample(fastest, len));
    const rides = {};
    laps.forEach(l => { rides[l.id] = cs.map(c => R.cornerOf(l, len, c)); });
    return { venue, own, reference: fastest.id, rides };
  });

  // Each crash with its snapshot, the laps without a crash there, and what stands out
  const crashes = venueNames.flatMap(venue => {
    const len = R.trackLength(venue);
    return R.allLaps().filter(l => l.s.venue === venue && l.crashes && l.crashes.length)
      .flatMap(l => l.crashes.map(c => {
        const info = R.crashInfo(l, c), clean = R.cleanAt(venue, len, info);
        return { lap: l.id, crash: c, info, clean, flags: R.crashFlags(info, clean) };
      }));
  });

  const resampled = venueNames.map(venue => {
    const len = R.trackLength(venue);
    const laps = {};
    R.allLaps().filter(l => l.s.venue === venue).forEach(l => {
      const r = R.resample(l, len);
      laps[l.id] = { t: round(r.t, 4), speed: round(r.speed, 2), jumps: r.jumps };
    });
    return { venue, length: len, step: R.STEP, laps };
  });

  return { sessions, venues, ideals, resampled, corners, crashes };
}
"""


def read_gz(path: Path, encoding: str) -> str:
    with gzip.open(path, "rb") as f:
        return f.read().decode(encoding)


def telemetry_bundle() -> list[dict]:
    """The session list update_records.ps1 would hand the page, newest first.

    The app reads gpbstats 1.0 and 1.1 sessions only (docs/adr/0008), so only those are
    fixtures; a session needs both its files.
    """
    sessions = []
    for jsonl in sorted((FIXTURES / "gpbstats").glob("*.jsonl.gz")):
        stem = jsonl.name[: -len(".jsonl.gz")]
        csv = jsonl.with_name(stem + ".csv.gz")
        if csv.exists():
            sessions.append({"name": stem + ".jsonl", "events": read_gz(jsonl, "utf-8"),
                             "text": read_gz(csv, "ascii")})
    sessions.sort(key=lambda s: s["name"], reverse=True)
    return sessions


def launch(p):
    """Installed Chrome first, Playwright's own Chromium otherwise."""
    try:
        return p.chromium.launch(channel="chrome")
    except Exception:
        return p.chromium.launch()


def write_json(path: Path, data) -> None:
    text = json.dumps(data, indent=1, ensure_ascii=False) + "\n"
    if path.suffix == ".gz":
        # mtime=0 keeps the archive byte-identical between exports of the same data
        with gzip.GzipFile(path, "wb", compresslevel=9, mtime=0) as f:
            f.write(text.encode("utf-8"))
    else:
        path.write_text(text, encoding="utf-8")


def read_json(path: Path):
    opener = gzip.open if path.suffix == ".gz" else open
    with opener(path, "rt", encoding="utf-8") as f:
        return json.load(f)


def differences(a, b, where="", tol=1e-9, out=None, limit=20):
    """Paths where two JSON values differ; numbers within tol (absolute or relative) match.

    The tolerance absorbs last-bit differences between Chrome versions, not real changes.
    """
    out = [] if out is None else out
    if len(out) >= limit:
        return out
    if isinstance(a, dict) and isinstance(b, dict):
        for k in sorted(set(a) | set(b)):
            if k not in a or k not in b:
                out.append(f"{where}/{k}: only in {'committed' if k in a else 'new'}")
            else:
                differences(a[k], b[k], f"{where}/{k}", tol, out, limit)
    elif isinstance(a, list) and isinstance(b, list):
        if len(a) != len(b):
            out.append(f"{where}: {len(a)} items committed, {len(b)} new")
        for i, (x, y) in enumerate(zip(a, b)):
            differences(x, y, f"{where}[{i}]", tol, out, limit)
    elif isinstance(a, (int, float)) and isinstance(b, (int, float)) and not isinstance(a, bool):
        if abs(a - b) > tol * max(1.0, abs(a), abs(b)):
            out.append(f"{where}: {a} committed, {b} new")
    elif a != b:
        out.append(f"{where}: {a!r} committed, {b!r} new")
    return out


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--page", type=Path, default=ROOT / "index.html")
    parser.add_argument("--out", type=Path, default=EXPECTED)
    parser.add_argument("--check", action="store_true",
                        help="compare with the files in --out instead of writing them")
    args = parser.parse_args()

    page_src = args.page.read_text(encoding="utf-8")
    if page_src.count(HOOK_ANCHOR) != 1:
        raise SystemExit(f"index.html changed: '{HOOK_ANCHOR}' not found exactly once")
    records_ini = (FIXTURES / "records.ini").read_bytes().decode("cp1252")

    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        (tmp / "index.html").write_text(page_src.replace(HOOK_ANCHOR, HOOK + HOOK_ANCHOR), encoding="utf-8")
        # Records come from records.ini through the page's own parser below
        (tmp / "records_data.js").write_text("window.GPB_RECORDS=[];\n", encoding="utf-8")
        (tmp / "telemetry_data.js").write_text(
            "window.GPB_TELEMETRY=" + json.dumps(telemetry_bundle()) + ";\n", encoding="utf-8")

        with sync_playwright() as p:
            browser = launch(p)
            page = browser.new_page()
            errors = []
            page.on("pageerror", lambda e: errors.append(str(e)))
            page.goto((tmp / "index.html").as_uri())
            page.wait_for_function("window.__gpbReference && window.__gpbReference.T.sessions.length > 0")
            records = page.evaluate("text => parseIni(text)", records_ini)
            result = page.evaluate(EXPORT_JS)
            browser.close()
        if errors:
            raise SystemExit("index.html raised errors:\n" + "\n".join(errors))

    files = {"records.json": records, "sessions.json": result["sessions"],
             "venues.json": result["venues"], "ideals.json": result["ideals"],
             "resampled.json.gz": result["resampled"], "corners.json": result["corners"],
             "crashes.json": result["crashes"]}

    if args.check:
        # Round-trip through JSON so both sides hold the same types
        failed = False
        for name, data in files.items():
            path = args.out / name
            found = differences(read_json(path), json.loads(json.dumps(data))) if path.exists() else ["missing"]
            if found:
                failed = True
                print(f"{name} differs:\n  " + "\n  ".join(found))
        if failed:
            raise SystemExit("The reference no longer matches index.html: rebuild it and commit the result.")
        print("Reference matches index.html")
        return

    args.out.mkdir(parents=True, exist_ok=True)
    for name, data in files.items():
        write_json(args.out / name, data)

    laps = sum(len(s["laps"]) for s in result["sessions"])
    print(f"{len(records)} records, {len(result['sessions'])} sessions, {laps} laps, "
          f"{len(result['ideals'])} ideal laps -> {args.out.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
