using FruitsAtelier.Core;

namespace FruitsAtelier.App.Audio;

internal interface ILibraryMusicPlayer : IDisposable
{
    float Volume { set; }
    Task PrepareLoopAsync(Hitsound sound);
    void SetMenuLoop(Hitsound? sound);
    void SetLoopPaused(bool paused);
}

internal sealed class LibraryMusic(Func<ILibraryMusicPlayer> create, Action<string> log) : IDisposable
{
    internal static readonly Hitsound Track = new(CatchObjectKind.Fruit,
        Path.Combine(AppContext.BaseDirectory, "assets", "audio", "jingle-bells.ogg"), .65f, "jingle-bells");
    private ILibraryMusicPlayer? player;
    private Task? loading;
    private bool active, minimized;
    private float volume;
    public float Volume
    {
        set { volume = value; if (player is not null) player.Volume = value; }
    }

    public void SetMinimized(bool value)
    {
        if (minimized == value) return;
        minimized = value;
        if (loading is null) player?.SetLoopPaused(value);
    }

    public void Update(bool requested)
    {
        if (requested && minimized) return;
        if (requested == active && loading is not { IsCompleted: true }) return;
        active = requested;
        if (!active) { Release(); return; }
        try
        {
            if (player is null)
            {
                player = create();
                player.Volume = volume;
                loading = player.PrepareLoopAsync(Track);
            }
            // Only the current Library session may start playback after the worker finishes.
            if (loading is not { IsCompleted: true } ready) return;
            loading = null;
            ready.GetAwaiter().GetResult();
            player.SetMenuLoop(Track);
        }
        catch (Exception error)
        {
            log(error.ToString());
            Release();
        }
    }

    private void Release()
    {
        if (player is not { } previous) return;
        var pending = loading;
        player = null;
        loading = null;
        if (pending is { IsCompleted: false })
            _ = pending.ContinueWith(_ => previous.Dispose(), TaskScheduler.Default);
        else previous.Dispose();
    }

    public void Dispose() => Release();
}
