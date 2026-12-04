import { ghostIds, lapEntries, lapLabel, pickerSessions, setups, withSetup } from './lap-list';
import { lapDto, monzaLaps } from './telemetry-testing';

describe('lap list', () => {
  const entries = lapEntries(monzaLaps);

  it('groups the laps by session with a heading per run', () => {
    const sessions = pickerSessions(entries);

    expect(sessions.map((s) => s.label)).toEqual([
      'R1 · 03/12/2026 12:00',
      'MGP_M1 · 02/12/2026 10:00',
    ]);
    expect(sessions[0].runs.map((r) => r.label)).toEqual([
      'Run 1 · testing · sunny, air 24 °C, track 31 °C · setup soft',
      'Run 2 · testing · sunny, air 24 °C, track 31 °C · setup hard',
    ]);
    expect(sessions[1].runs[0].label).toContain('setup Default');
  });

  it('filters the laps by setup', () => {
    expect(setups(entries)).toEqual(['soft', 'hard', 'Default']);
    expect(withSetup(entries, 'hard').map((e) => e.lap.id)).toEqual(['r1-3']);
    expect(withSetup(entries, null)).toHaveLength(5);
  });

  it('names what kept a lap from counting', () => {
    expect(lapLabel(lapDto('x', 4, 107.609, { invalid: true, crashed: true }))).toBe(
      'L4 · 1:47.609 · invalid · crash',
    );
  });

  it('draws the fastest laps without a crash, or the rest of A’s session, behind A and B', () => {
    const [a, b] = [
      entries.find((e) => e.lap.id === 'm1-1'),
      entries.find((e) => e.lap.id === 'r1-3'),
    ];

    expect(ghostIds(entries, 'best', a, b)).toEqual(['m1-2', 'r1-1']);
    expect(ghostIds(entries, 'session', a, b)).toEqual(['m1-2']);
    expect(ghostIds(entries, 'none', a, b)).toEqual([]);
  });
});
