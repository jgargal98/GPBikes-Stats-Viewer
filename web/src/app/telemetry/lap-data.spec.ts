import { decodeLap } from './lap-data';
import { encodeLap } from './telemetry-testing';

describe('decodeLap', () => {
  it('reads the header, the time and every channel in order', () => {
    const lap = decodeLap(
      encodeLap('a|1|2', [0, 0.5, 1.25], { speed: [100, 110, 120], gear: [3, 3, 4] }),
    );

    expect(lap.id).toBe('a|1|2');
    expect(lap.points).toBe(3);
    expect(lap.step).toBe(2);
    expect([...lap.time]).toEqual([0, 0.5, 1.25]);
    expect([...(lap.channels['speed'] ?? [])]).toEqual([100, 110, 120]);
    expect([...(lap.channels['gear'] ?? [])]).toEqual([3, 3, 4]);
  });
});
