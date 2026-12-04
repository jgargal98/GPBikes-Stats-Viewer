using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using GpbStats.Core.Laps;

namespace GpbStats.Api;

/// <summary>
/// A resampled lap as compact binary, since a lap holds about 3,000 points of 30 channels:
/// <list type="number">
/// <item>header length in bytes, int32 little-endian;</item>
/// <item>header, UTF-8 JSON <see cref="LapHeaderDto"/>, padded with spaces to a multiple of 4 bytes;</item>
/// <item>float32 little-endian arrays of <c>points</c> values: time from the lap start, then each channel in header order;
/// the last one, "off", is 1 where the lap was off track, when that is known.</item>
/// </list>
/// web/src/app/telemetry/lap-data.ts reads it.
/// </summary>
public static class LapBinary
{
    public const string ContentType = "application/octet-stream";

    public static byte[] Encode(string lapId, ResampledLap lap, bool[]? offTrack = null)
    {
        var values = lap.Channels.ToDictionary();
        if (offTrack is not null)
        {
            values["off"] = offTrack.Select(o => o ? 1.0 : 0).ToArray();
        }

        var channels = values.Keys.ToList();
        var header = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
            new LapHeaderDto(lapId, lap.Points, LapResampler.Step, lap.TrackLength, channels), ApiJson.Default.LapHeaderDto));
        var headerLength = (header.Length + 3) / 4 * 4;

        var bytes = new byte[4 + headerLength + (4 * lap.Points * (1 + channels.Count))];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, headerLength);
        bytes.AsSpan(4, headerLength).Fill((byte)' ');
        header.CopyTo(bytes, 4);

        var at = 4 + headerLength;
        foreach (var series in channels.Select(c => values[c]).Prepend(lap.Time))
        {
            foreach (var v in series)
            {
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), (float)v);
                at += 4;
            }
        }

        return bytes;
    }
}
