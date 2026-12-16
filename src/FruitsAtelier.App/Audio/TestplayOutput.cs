using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace FruitsAtelier.App.Audio;

/// <summary>Owns a shared, event-driven endpoint for sounds which cannot be predicted before judgement.</summary>
internal sealed class TestplayOutput : IDisposable
{
    private readonly ManualResetEventSlim ready = new();
    private readonly AutoResetEvent wake = new(false);
    private readonly Thread worker;
    private volatile bool stopping;
    private volatile Exception? failure;
    internal Exception? Failure => failure;
    internal double PeriodMs { get; private set; }
    internal double BufferMs { get; private set; }
    internal long Writes { get; private set; }
    internal bool Running => !stopping && failure is null && ready.IsSet;

    internal TestplayOutput(HitsoundPlayer mixer, Action<string>? log, bool silent = false)
    {
        worker = new Thread(() =>
        {
            try { Run(mixer, silent); }
            catch (Exception error)
            {
                failure = error;
                log?.Invoke($"Testplay endpoint unavailable: {error.Message}");
            }
            finally { ready.Set(); }
        }) { IsBackground = true, Name = "Testplay hitsounds", Priority = ThreadPriority.AboveNormal };
        worker.Start();
        if (!ready.Wait(1000))
        {
            stopping = true;
            failure = new TimeoutException("Testplay endpoint startup timed out.");
            log?.Invoke(failure.Message);
        }
    }

    internal static int SelectPeriod(int rate, int step, int minimum, int maximum)
    {
        if (rate is < 8000 or > 192000 || step <= 0 || minimum <= 0 || maximum < minimum || step > maximum || maximum > rate)
            return 0;
        int target = Math.Clamp(rate / 200, minimum, maximum);
        int frames = Math.Min((target + step - 1) / step, maximum / step) * step;
        return frames >= minimum && frames <= rate / 100 ? frames : 0;
    }

    private void Run(HitsoundPlayer mixer, bool silent)
    {
        // NAudio can already have registered this CLSID under its own internal coclass.
        var enumerator = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), true)!;
        var devices = (IDevices)Activator.CreateInstance(enumerator)!;
        try
        {
            devices.DefaultEndpoint(DataFlow.Render, Role.Console, out var endpoint);
            try
            {
                Guid iid = typeof(IClient3).GUID;
                endpoint.Activate(ref iid, 23, 0, out var native);
                using var client = new AudioClient((IAudioClient)native);
                var extended = (IClient3)native;
                var format = client.MixFormat;
                if (format.BitsPerSample != 32 || format.Channels is < 1 or > 2 ||
                    (format.Encoding != WaveFormatEncoding.IeeeFloat &&
                     (format is not WaveFormatExtensible ext || ext.SubFormat != new Guid("00000003-0000-0010-8000-00aa00389b71"))))
                    throw new NotSupportedException($"Unsupported testplay format: {format}");
                int period;
                var ptr = WaveFormat.MarshalToPtr(format);
                try
                {
                    extended.Period(ptr, out _, out int step, out int min, out int max);
                    period = SelectPeriod(format.SampleRate, step, min, max);
                    if (period == 0) throw new NotSupportedException("No suitable shared audio period.");
                    extended.Open(AudioClientStreamFlags.EventCallback, period, ptr, 0);
                    PeriodMs = period * 1000d / format.SampleRate;
                }
                finally { Marshal.FreeHGlobal(ptr); }
                client.SetEventHandle(wake.SafeWaitHandle.DangerousGetHandle());
                int capacity = client.BufferSize;
                BufferMs = capacity * 1000d / format.SampleRate;
                if (capacity <= 0 || BufferMs > 30) throw new NotSupportedException("Large shared audio buffer.");
                // Keep one engine period and a small scheduling margin writable on each wake.
                int target = Math.Min(capacity, period + format.SampleRate / 500);
                var buffer = new float[target * format.Channels];
                var render = client.AudioRenderClient;
                void Fill(int frames)
                {
                    int count = frames * format.Channels;
                    Array.Clear(buffer, 0, count);
                    mixer.MixLive(buffer, 0, frames, format.Channels, format.SampleRate, target - frames);
                    for (int i = 0; i < count; i++) buffer[i] = Math.Clamp(buffer[i], -1, 1);
                    var destination = render.GetBuffer(frames);
                    if (!silent) Marshal.Copy(buffer, 0, destination, count);
                    render.ReleaseBuffer(frames, silent ? AudioClientBufferFlags.Silent : AudioClientBufferFlags.None);
                    Writes++;
                }
                Fill(target);
                client.Start();
                try
                {
                    while (!stopping)
                    {
                        if (!wake.WaitOne(500)) throw new TimeoutException("No shared audio callback.");
                        if (stopping) break;
                        int available = target - client.CurrentPadding;
                        if (available <= 0) continue;
                        Fill(available);
                        if (!ready.IsSet) ready.Set();
                    }
                }
                finally { client.Stop(); }
            }
            finally { Marshal.ReleaseComObject(endpoint); }
        }
        finally { Marshal.ReleaseComObject(devices); }
    }

    public void Dispose()
    {
        stopping = true;
        wake.Set();
        if (worker.Join(500)) { ready.Dispose(); wake.Dispose(); }
    }

    // Keep the inherited COM slots in native order. NAudio 2.2 exposes IAudioClient through v2.
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices
    {
        void EnumEndpoints();
        void DefaultEndpoint(DataFlow flow, Role role, out IEndpoint endpoint);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEndpoint
    {
        void Activate(ref Guid iid, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object client);
    }
    [ComImport, Guid("7ED4EE07-8E67-4CD4-8C1A-2B7A5987AD42"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IClient3
    {
        void Initialize();
        void BufferSize();
        void StreamLatency();
        void Padding();
        void FormatSupported();
        void MixFormat();
        void DevicePeriod();
        void Start();
        void Stop();
        void Reset();
        void EventHandle();
        void Service();
        void OffloadCapable();
        void Properties();
        void BufferLimits();
        void Period(nint format, out int normal, out int step, out int min, out int max);
        void CurrentPeriod();
        void Open(AudioClientStreamFlags flags, int period, nint format, nint session);
    }
}
