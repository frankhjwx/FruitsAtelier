using System.Text;
using System.Threading.Channels;

namespace FruitsAtelier.App.Audio;

internal sealed class AsyncDiagnosticTextLog : IDisposable
{
    private readonly Channel<string> entries = Channel.CreateBounded<string>(new BoundedChannelOptions(2048)
    {
        SingleReader = true, FullMode = BoundedChannelFullMode.Wait
    });
    private readonly Task writer;
    private long dropped;
    internal long Dropped => Interlocked.Read(ref dropped);
    internal Task Completion => writer;
    internal volatile bool Failed;
    internal volatile bool LimitReached;

    internal AsyncDiagnosticTextLog(string path, long maximumBytes = long.MaxValue, Task? writerGate = null, bool rotate = false)
    {
        writer = Task.Run(async () =>
        {
            if (writerGate is not null) await writerGate;
            long written = 0;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await foreach (string entry in entries.Reader.ReadAllAsync())
                {
                    if (rotate && entry.Length > maximumBytes / 3 && Encoding.UTF8.GetByteCount(entry) > maximumBytes)
                    {
                        Interlocked.Increment(ref dropped);
                        continue;
                    }
                    byte[] data = Encoding.UTF8.GetBytes(entry);
                    if (rotate)
                    {
                        try { AppendRolling(path, maximumBytes, data); }
                        catch (IOException error) when ((error.HResult & 0xffff) is 32 or 33 or 80 or 183)
                        {
                            // Another instance or a log viewer can briefly prevent an append or rename.
                            Interlocked.Increment(ref dropped);
                        }
                        continue;
                    }
                    if (written + data.Length > maximumBytes)
                    {
                        LimitReached = true;
                        entries.Writer.TryComplete();
                        return;
                    }
                    // Sharing failures and slow storage affect only this bounded background writer.
                    using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                    await stream.WriteAsync(data);
                    written += data.Length;
                }
            }
            catch (Exception)
            {
                Failed = true;
                entries.Writer.TryComplete();
            }
        });
    }

    private static void AppendRolling(string path, long maximumBytes, byte[] data)
    {
        // Keep the size check and rename under the same exclusive writer handle across instances.
        using var current = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read | FileShare.Delete);
        long length = current.Seek(0, SeekOrigin.End);
        if (length + data.Length <= maximumBytes)
        {
            current.Write(data);
            return;
        }

        string previous = path + ".1";
        if (File.Exists(previous)) File.Move(previous, path + ".2", overwrite: true);
        if (length > maximumBytes)
        {
            // Older installations may have an unbounded log. Keep only complete UTF-8 lines from its tail.
            current.Position = length - maximumBytes - 1;
            while (current.ReadByte() is not (-1 or '\n')) { }
            using (var archive = new FileStream(previous, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                current.CopyTo(archive);
            current.SetLength(0);
            current.Position = 0;
            current.Write(data);
            return;
        }

        File.Move(path, previous);
        using var next = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        next.Write(data);
    }

    internal void Write(string entry)
    {
        if (!entries.Writer.TryWrite(entry)) Interlocked.Increment(ref dropped);
    }

    public void Dispose()
    {
        entries.Writer.TryComplete();
        writer.Wait(TimeSpan.FromMilliseconds(250));
    }
}
