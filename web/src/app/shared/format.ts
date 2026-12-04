/** Lap time as m:ss.mmm, e.g. 100.417 -> "1:40.417". */
export function lapTime(seconds: number | null): string {
  if (seconds === null) {
    return '—';
  }
  const minutes = Math.floor(seconds / 60);
  return `${minutes}:${(seconds - minutes * 60).toFixed(3).padStart(6, '0')}`;
}

/** The plugin's local ISO time as dd/mm/yyyy hh:mm, e.g. "2026-12-03T12:11:17" -> "03/12/2026 12:11". */
export function dateTime(iso: string | null): string {
  const m = iso?.match(/^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/);
  return m ? `${m[3]}/${m[2]}/${m[1]} ${m[4]}:${m[5]}` : '—';
}
