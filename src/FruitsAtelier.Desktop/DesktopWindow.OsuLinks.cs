using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.Desktop;

internal sealed partial class DesktopWindow
{
    private long nextOsuLinkCheck;
    private readonly Queue<string> pendingOsuForwards = new();
    private void ConfigureOsuLinks()
    {
        View.ReadOsuLinkSettings = () =>
        {
            var preferences = OsuLinkPreferences.Load();
            return (preferences.TargetId, DesktopOsuLinks.IsDefault,
                DesktopOsuLinks.TargetReady(preferences));
        };
        View.ReadOsuLinkApplications = () => DesktopOsuLinks.Discover();
        View.RequestBindOsuLinks = () => RunFile(() =>
        {
            DesktopOsuLinks.Bind(); View.RefreshOsuLinkSettings(); editor.Refresh();
            return Task.CompletedTask;
        });
        View.RequestClearOsuLinkBinding = () => RunFile(() =>
        {
            DesktopOsuLinks.ClearBinding(OsuLinkPreferences.Load().TargetId); View.RefreshOsuLinkSettings();
            return Task.CompletedTask;
        });
        View.RequestSelectOsuLinkFallback = id => RunFile(() =>
        {
            if (DesktopOsuLinks.Resolve(id) is null) throw new InvalidOperationException(L.Get("osuLinks.targetInvalid"));
            new OsuLinkPreferences { TargetId = id }.Save(); View.RefreshOsuLinkSettings(); editor.Refresh();
            return Task.CompletedTask;
        });
    }
    private void PollOsuLinks()
    {
        if (Environment.TickCount64 >= nextOsuLinkCheck)
        {
            bool wasRequired = View.OsuLinkFallbackRequired;
            bool wasDefault = View.IsOsuLinkDefault;
            View.RefreshOsuLinkSettings(); nextOsuLinkCheck = Environment.TickCount64 + 1000;
            if (wasRequired != View.OsuLinkFallbackRequired || wasDefault != View.IsOsuLinkDefault) editor.Refresh();
        }
        if (!View.OsuLinkFallbackRequired && pendingOsuForwards.TryDequeue(out string? waiting))
        { RunFile(() => { DesktopOsuLinks.Forward(waiting); return Task.CompletedTask; }); return; }
        if (!Program.OpenLinks.TryDequeue(out string? link)) return;
        Activate();
        if (EditorTimestamp.IsEditorLink(link)) View.HandleEditorLink(link);
        else if (View.OsuLinkFallbackRequired) pendingOsuForwards.Enqueue(link);
        else RunFile(() => { DesktopOsuLinks.Forward(link); return Task.CompletedTask; });
        editor.Refresh();
    }
}
