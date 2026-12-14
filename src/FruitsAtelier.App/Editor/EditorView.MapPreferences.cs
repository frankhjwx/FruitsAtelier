using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private MapEditingPreferences EditingPreferences => difficulties[activeDifficulty].EditingPreferences;

    private void RestoreMapEditingPreferences()
    {
        foreach (var difficulty in difficulties)
        {
            difficulty.EditingPreferences = LibrarySettings.MapEditingPreferences.GetValueOrDefault(difficulty.Id) ?? new();
            if (difficulty.EditingPreferences.SliderDrawing is { } options)
                difficulty.EditingPreferences.SliderDrawing = options.Validated();
        }
        RestoreSnapPreferences();
        RestoreMapPanel();
    }

    private void RestoreMapPanel()
    {
        TimingPageVisible = EditingPreferences.ActivePanel == "Timing";
        HitsoundingPageVisible = EditingPreferences.ActivePanel == "Hitsounding";
        if (HitsoundingPageVisible) RefreshHitsoundingLibrary();
    }
    private void SaveMapPanel()
    {
        string panel = HitsoundingPageVisible ? "Hitsounding" : TimingPageVisible ? "Timing" : "Mapping";
        bool changed = false;
        foreach (var difficulty in difficulties)
        {
            if (difficulty.EditingPreferences.ActivePanel == panel) continue;
            difficulty.EditingPreferences.ActivePanel = panel;
            LibrarySettings.MapEditingPreferences[difficulty.Id] = difficulty.EditingPreferences;
            changed = true;
        }
        if (changed) RequestViewPreference?.Invoke();
    }

    private void RestoreSnapPreferences()
        => currentSnapDivisor = LibrarySettings.ExperimentalSnapDivisions
            ? EditingPreferences.BeatSnapDivisor : Math.Min(EditingPreferences.BeatSnapDivisor, 16);

    private void SaveMapEditingPreferences()
    {
        LibrarySettings.MapEditingPreferences[difficulties[activeDifficulty].Id] = EditingPreferences;
        RequestViewPreference?.Invoke();
    }
}
