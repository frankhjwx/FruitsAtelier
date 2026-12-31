using System.Buffers;
using System.Buffers.Binary;
using NAudio.Vorbis;

namespace FruitsAtelier.App.Audio;

internal sealed class VorbisMusicReader(string path) : VorbisWaveReader(path)
{
    private readonly long lastPageFrame = LastPageFrame(path);

    public override long Position
    {
        get => base.Position;
        set
        {
            // NVorbis 0.10.4 seeks backwards from the trimmed final granule. Decode across
            // that page boundary to keep the same samples as the continuous waveform read.
            int align = WaveFormat.BlockAlign;
            long frame = Math.Clamp(value, 0, Length) / align;
            long start = Math.Min(frame, Math.Max(0, lastPageFrame - 1));
            base.Position = start * align;
            if (start == frame) return;
            var scratch = ArrayPool<byte>.Shared.Rent(16384);
            try
            {
                long remaining = (frame - start) * align;
                while (remaining > 0)
                {
                    int read = base.Read(scratch, 0, (int)Math.Min(remaining, scratch.Length));
                    if (read == 0) throw new EndOfStreamException();
                    remaining -= read;
                }
            }
            finally { ArrayPool<byte>.Shared.Return(scratch); }
        }
    }

    private static long LastPageFrame(string path)
    {
        const int maxPageBytes = 27 + 255 + 255 * 255;
        using var file = File.OpenRead(path);
        int count = (int)Math.Min(file.Length, 2 * maxPageBytes);
        var buffer = ArrayPool<byte>.Shared.Rent(count);
        try
        {
            file.Position = file.Length - count;
            var tail = buffer.AsSpan(0, count);
            file.ReadExactly(tail);
            int end = tail.LastIndexOf("OggS\0"u8);
            if (end < 27 || end + 27 > count || (tail[end + 5] & 4) == 0) return long.MaxValue;
            int previous = tail[..end].LastIndexOf("OggS\0"u8);
            if (previous < 0 || previous + 27 > end ||
                !tail.Slice(previous + 14, 4).SequenceEqual(tail.Slice(end + 14, 4))) return long.MaxValue;
            long frame = BinaryPrimitives.ReadInt64LittleEndian(tail[(previous + 6)..]);
            long total = BinaryPrimitives.ReadInt64LittleEndian(tail[(end + 6)..]);
            // One page can finish at most 255 packets of at most half an 8192-sample block each.
            return frame >= 0 && total >= frame && total - frame <= 255 * 4096 ? frame : long.MaxValue;
        }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
    }
}
