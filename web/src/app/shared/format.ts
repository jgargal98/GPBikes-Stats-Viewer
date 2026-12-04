/** Lap time as m:ss.mmm, e.g. 100.417 -> "1:40.417". */
export function lapTime(seconds: number | null): string {
  if (seconds === null) {
    return '—';
  }
  const minutes = Math.floor(seconds / 60);
  return `${minutes}:${(seconds - minutes * 60).toFixed(3).padStart(6, '0')}`;
}

/** A time difference with its sign, e.g. 1.2 -> "+1.200", -0.5 -> "−0.500". */
export function gap(seconds: number): string {
  return `${seconds >= 0 ? '+' : '−'}${Math.abs(seconds).toFixed(3)}`;
}

/** The plugin's local ISO time as dd/mm/yyyy hh:mm, e.g. "2026-12-03T12:11:17" -> "03/12/2026 12:11". */
export function dateTime(iso: string | null): string {
  const m = iso?.match(/^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/);
  return m ? `${m[3]}/${m[2]}/${m[1]} ${m[4]}:${m[5]}` : '—';
}

/** A Unix time as dd/mm/yyyy in local time. */
export function day(unixSeconds: number): string {
  const d = new Date(unixSeconds * 1000);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${pad(d.getDate())}/${pad(d.getMonth() + 1)}/${d.getFullYear()}`;
}

/** The value picked in a select, from its change event. */
export function selected(event: Event): string {
  return (event.target as HTMLSelectElement).value;
}
