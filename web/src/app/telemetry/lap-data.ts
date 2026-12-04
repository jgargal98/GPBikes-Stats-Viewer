import { LapHeaderDto } from '../api/types';

/** A lap resampled every few metres: values at distance i * step from the finish line. */
export interface LapData {
  id: string;
  points: number;
  step: number;
  trackLength: number;
  /** Seconds from the start of the lap. */
  time: Float32Array;
  channels: Partial<Record<string, Float32Array>>;
}

/** Reads a lap in the binary format of the app's LapBinary (see its documentation). */
export function decodeLap(buffer: ArrayBuffer): LapData {
  const view = new DataView(buffer);
  const headerLength = view.getInt32(0, true);
  const header = JSON.parse(
    new TextDecoder().decode(new Uint8Array(buffer, 4, headerLength)),
  ) as LapHeaderDto;

  // Each array follows the previous one; the header is padded so they stay 4-byte aligned.
  // Float32Array views read the platform's byte order, little-endian on every PC the app runs on.
  let at = 4 + headerLength;
  const next = () => {
    const values = new Float32Array(buffer, at, header.points);
    at += 4 * header.points;
    return values;
  };

  const time = next();
  const channels: Partial<Record<string, Float32Array>> = {};
  for (const key of header.channels) {
    channels[key] = next();
  }
  return {
    id: header.id,
    points: header.points,
    step: header.step,
    trackLength: header.trackLength,
    time,
    channels,
  };
}
