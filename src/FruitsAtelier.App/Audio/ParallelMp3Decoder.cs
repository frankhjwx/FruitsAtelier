using System.IO.MemoryMappedFiles;
using NAudio.Wave;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Audio;

internal static class ParallelMp3Decoder
{
    private const int samplesPerFrame = 1152;
    private const int framesPerChunk = 16;
    private const int decoderDelay = 528;

    internal static byte[][]? TryDecode(string path, WaveFormat format, long limit, Func<bool>? cancelled)
    {
        int workers = Math.Min(12, Environment.ProcessorCount / 2);
        if (workers < 2 || format.BitsPerSample != 16 || format.Channels is < 1 or > 2) return null;
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length is < 512 * 1024 or > 128 * 1024 * 1024) return null;
            using var mapping = MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.Read,
                HandleInheritability.None, leaveOpen: true);
            using var input = mapping.CreateViewStream(0, file.Length, MemoryMappedFileAccess.Read);
            var offsets = IndexFrames(input, format, cancelled);
            if (offsets is null) return null;
            // Keep decoder startup and the overlap small relative to each range.
            workers = Math.Min(workers, offsets.Count / 1024);
            long bytes = ((long)offsets.Count * samplesPerFrame - decoderDelay) * format.BlockAlign;
            if (workers < 2 || bytes > limit) return null;

            int size = framesPerChunk * samplesPerFrame * format.BlockAlign;
            var chunks = new byte[(bytes + size - 1) / size][];
            var overlaps = new byte[workers][];
            var result = Parallel.For(0, workers, (part, loop) =>
            {
                if (loop.IsStopped || cancelled?.Invoke() == true) { loop.Stop(); return; }
                int begin = chunks.Length * part / workers;
                int end = chunks.Length * (part + 1) / workers;
                // Warm up the MP3 bit reservoir and synthesis filter, then verify a duplicate chunk.
                int start = part == 0 ? 0 : offsets[(begin - 2) * framesPerChunk];
                long stop = part == workers - 1 ? input.Length : offsets[end * framesPerChunk + 1];
                using var slice = mapping.CreateViewStream(start, stop - start, MemoryMappedFileAccess.Read);
                using var decoder = new StreamMediaFoundationReader(slice, new() { SingleReaderObject = true });
                if (!decoder.WaveFormat.Equals(format)) { loop.Stop(); return; }
                byte[] scratch = new byte[size];
                if (part > 0)
                {
                    decoder.ReadExactly(scratch, 0, size);
                    overlaps[part] = new byte[size];
                    decoder.ReadExactly(overlaps[part], 0, size);
                }
                for (int i = begin; i < end; i++)
                {
                    if (loop.IsStopped || cancelled?.Invoke() == true) { loop.Stop(); return; }
                    var chunk = new byte[Math.Min(size, bytes - (long)i * size)];
                    decoder.ReadExactly(chunk, 0, chunk.Length);
                    chunks[i] = chunk;
                }
                // A lookahead frame covers Media Foundation's missing 528 samples at each split.
                int tail = part == workers - 1 ? 0 : (samplesPerFrame - decoderDelay) * format.BlockAlign;
                if (decoder.Read(scratch, 0, size) != tail) loop.Stop();
            });
            CheckCancellation(cancelled);
            if (!result.IsCompleted) return null;
            for (int part = 1; part < workers; part++)
                if (!overlaps[part].AsSpan().SequenceEqual(chunks[chunks.Length * part / workers - 1])) return null;
            return chunks;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException
            or ArgumentException or AggregateException)
        {
            // A file that Media Foundation can play may not be independently decodable in slices.
            CheckCancellation(cancelled);
            return null;
        }
    }

    private static List<int>? IndexFrames(Stream input, WaveFormat format, Func<bool>? cancelled)
    {
        var first = Mp3Timeline.ReadFirstFrame(input);
        if (first is null || !Compatible(first)) return null;
        var offsets = new List<int>();
        // Media Foundation skips the Xing header but decodes an Info header as one frame.
        if (!first.RawData.AsSpan(format.Channels == 1 ? 21 : 36, 4).SequenceEqual("Xing"u8))
            offsets.Add((int)first.FileOffset);
        while (input.Position < input.Length)
        {
            if (offsets.Count % 128 == 0) CheckCancellation(cancelled);
            long start = input.Position;
            if (input.Length - start == 128)
            {
                if (input.ReadByte() == 'T' && input.ReadByte() == 'A' && input.ReadByte() == 'G') break;
                input.Position = start;
            }
            var frame = Mp3Frame.LoadFromStream(input, false);
            if (frame is null || frame.FileOffset != start || !Compatible(frame) || input.Position > input.Length) return null;
            offsets.Add((int)start);
        }
        return offsets;

        bool Compatible(Mp3Frame frame) => frame.MpegVersion == MpegVersion.Version1 && frame.MpegLayer == MpegLayer.Layer3
            && frame.SampleRate == format.SampleRate && (frame.ChannelMode == ChannelMode.Mono) == (format.Channels == 1);
    }

    private static void CheckCancellation(Func<bool>? cancelled)
    {
        if (cancelled?.Invoke() == true) throw new OperationCanceledException(L.Get("audio.cancelled"));
    }
}
