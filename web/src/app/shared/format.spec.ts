import { dateTime, lapTime } from './format';

describe('lapTime', () => {
  it('shows minutes, seconds and milliseconds', () => {
    expect(lapTime(100.417)).toBe('1:40.417');
    expect(lapTime(59.5)).toBe('0:59.500');
  });

  it('shows a dash with no lap', () => {
    expect(lapTime(null)).toBe('—');
  });
});

describe('dateTime', () => {
  it('shows the plugin time as day/month/year hours:minutes', () => {
    expect(dateTime('2026-12-03T12:11:17')).toBe('03/12/2026 12:11');
  });

  it('shows a dash for a missing or odd time', () => {
    expect(dateTime(null)).toBe('—');
    expect(dateTime('yesterday')).toBe('—');
  });
});
