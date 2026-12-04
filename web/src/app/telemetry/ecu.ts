import { EcuDto } from '../api/types';

/** ECU settings a lap ran with, a change during the lap as "3 → 4"; null when not recorded. */
export function ecuSettings(
  start: EcuDto | null,
  end: EcuDto | null,
): { name: string; value: string }[] | null {
  if (!start) {
    return null;
  }
  const names: [keyof EcuDto, string][] = [
    ['map', 'Map'],
    ['tc', 'TC'],
    ['eb', 'EB'],
    ['aw', 'AW'],
  ];
  return names.map(([key, name]) => {
    const [from, to] = [String(start[key] ?? '—'), String((end ?? start)[key] ?? '—')];
    return { name, value: from === to ? from : `${from} → ${to}` };
  });
}
