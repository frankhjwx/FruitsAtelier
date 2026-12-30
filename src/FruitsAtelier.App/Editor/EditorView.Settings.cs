using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using System.Globalization;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private enum SettingsCategory { General, Workspace, Appearance, Audio, Testplay, MappingCanvas, Shortcuts, OsuLinks, Experimental, Updates }
    // New categories precede the fixed Experimental / Updates tail regardless of enum placement.
    private static readonly SettingsCategory[] SettingsNavigation = Enum.GetValues<SettingsCategory>()
        .Where(category => category is not (SettingsCategory.Experimental or SettingsCategory.Updates))
        .Concat([SettingsCategory.Experimental, SettingsCategory.Updates]).ToArray();
    private static string SettingsCategoryKey(SettingsCategory category) => category switch
    {
        SettingsCategory.OsuLinks => "osuLinks.webTitle",
        SettingsCategory.Updates => "update.title",
        _ => "settings." + char.ToLowerInvariant(category.ToString()[0]) + category.ToString()[1..]
    };
    private SettingsCategory settingsCategory;
    private bool draftAudioDiagnostics, draftAudioDiagnosticFrames;
    private bool draftVarispeed;
    private string draftAudioDiagnosticProfile = "event-10";
    private bool draftRomanisedMetadata;
    private string draftMapperUsernames = "";
    private bool draftScanStandardMaps;
    private bool draftCheckBeatmapUpdates;
    private ImportSliderConversionMode draftImportSliderConversion;
    private bool draftConfirmCompensatedImports;
    private bool draftWarnOnTimingOffsets;
    private bool draftDerandomizeDroplets;
    private bool draftDerandomizeNewProjects;
    public bool SupportsDisplayMode { get; set; }
    private TestplayLatencyMode draftTestplayLatency;
    private bool draftLowLatencyDisplay;
    private int draftUiScalePercent;
    private readonly record struct SeasonalEvent(DateOnly Today, DateOnly Holiday)
    {
        // Anchor both days to the holiday because the final lunar month can have 29 or 30 days.
        public bool Contains(DateOnly? date) => date is { } day && Holiday.DayNumber - day.DayNumber is 0 or 1;
    }

    private SeasonalEvent? seasonalEvent;
    private DateOnly chineseNewYear;
    private bool IsChineseNewYear => seasonalEvent is { Holiday.Month: 1 or 2 };
    private EditorThemePalette SeasonalPalette => IsChineseNewYear ? EditorThemePalette.ChineseNewYear : EditorThemePalette.Christmas;
    // The seasonal choice leaves the regular theme ID intact for automatic restoration.
    private EditorThemeId? CurrentEditorTheme => seasonalEvent is { } current && !current.Contains(LibrarySettings.SeasonalThemeDismissedOn)
        ? null : LibrarySettings.EditorTheme;
    private EditorThemeId? draftEditorTheme;
    private EditorThemePalette? draftCustomTheme;
    public float UiScaleFactor => StartupDialogVisible ? 1 : LibrarySettings.UiScalePercent / (float)FruitsAtelier.Core.LibrarySettings.DefaultUiScalePercent;
    public bool SupportsFullscreen { get; set; }
    public Action<bool>? RequestFullscreen { get; set; }
    private bool draftFullscreen, fullscreenShortcutHeld;
    private bool draftExperimentalSnapDivisions, draftAspireMapping;
    internal Rect ExperimentalSettingsBounds { get; private set; }
    internal Rect AspireMappingToggleBounds { get; private set; }
    private bool draftPreserveSameTimeObjects;
    public Rect PreserveSameTimeObjectsToggleBounds { get; private set; }
    private bool draftLazerEditing;
    private CatchHitLightingMode draftCatchHitLighting;
    private bool draftUseFixedHitLightingColour;
    private const int HitLightingColourIndex = 7;
    internal Rect HitLightingSettingsBounds => new(SettingsContentX, SettingsTop + 388, (SettingsContentWidth - 12) / 2, SettingsControlHeight);
    internal Rect TestplayFruitStackBounds => HitLightingSettingsBounds with { X = HitLightingSettingsBounds.Right + 12 };
    internal Rect FixedBeamColourBounds { get; private set; }
    internal Rect BeamColourPickerBounds => new(FixedBeamColourBounds.Right + 8, FixedBeamColourBounds.Y, 120, SettingsControlHeight);
    internal Rect LazerEditingToggleBounds { get; private set; }
    private bool draftReverseCanvasScroll;
    private double draftMovementLabelTimeThresholdMs;
    private double draftTestplayStartupDelaySeconds;
    private double draftTestplaySpeed;
    private bool draftShowTestplayCombo;
    private bool draftShowTestplayFruitStack;
    private int draftBackgroundDim, draftMappingCanvasBackgroundDim, draftCanvasGridOpacity;
    private bool draftForceBackgroundDim;
    private bool draftEnableVideoStoryboard;
    private readonly uint[] draftSettingsColours = new uint[8];
    private uint SelectionHighlightColour => LibrarySettings.SelectionHighlightColour;
    private int settingsColourIndex = -1;
    private uint settingsColourOriginal;
    private string settingsColourHex = "", settingsColourError = "";
    private double settingsHue, settingsSaturation, settingsValue;
    private Rect settingsPalette, settingsHueTrack;
    private int settingsColourDrag;
    internal Rect SettingsBounds => FirstRunSetupVisible ? new(0, 0, width, height) : new((width - Math.Min(1200, width - 24)) / 2,
        (height - Math.Min(800, height - 24)) / 2, Math.Min(1200, width - 24), Math.Min(800, height - 24));
    private float SettingsContentX => SettingsBounds.X + (FirstRunSetupVisible ? 32 : 230);
    private float SettingsTop => SettingsBounds.Y - (FirstRunSetupVisible ? workspaceScroll : 0);
    private float SettingsRight => SettingsBounds.Right;
    private const float SettingsTextSize = 13;
    private const float SettingsSectionSize = 16;
    private const float SettingsHintSize = 12;
    private const float SettingsControlHeight = 32;
    private const float SettingsControlPadding = 12;
    private float SettingsContentWidth => SettingsRight - SettingsContentX - 32 - (FirstRunSetupVisible && firstRunStep == 1 ? 300 : 0);
    private bool SettingsAudioVisible => librarySettingsOpen && (FirstRunSetupVisible ? firstRunStep == 2 : settingsCategory == SettingsCategory.Audio);
    internal Rect SettingsSkinSelectorBounds => new(SettingsContentX, SettingsTop + (FirstRunSetupVisible ? 320 : 264),
        SettingsContentWidth, SettingsControlHeight);

    private void SettingsButton(ICanvas c, Rect bounds, string label, Action action, bool active = false, bool enabled = true)
    {
        c.Fill(bounds, Surface, 4);
        c.Stroke(bounds, Grid, radius: 4);
        Button(c, bounds, label, action, active, enabled, SettingsTextSize, bold: false,
            textPadding: SettingsControlPadding, textRightPadding: SettingsControlPadding);
    }

    private float SettingsParagraph(ICanvas c, string text, float y, float size = SettingsHintSize)
    {
        while (text.Length > 0)
        {
            int low = 1, high = text.Length;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (c.MeasureText(text[..middle], size) <= SettingsContentWidth) low = middle;
                else high = middle - 1;
            }
            int count = low;
            if (count < text.Length)
            {
                int space = text.LastIndexOf(' ', count - 1, count);
                if (space > 0) count = space;
                if (count > 1 && char.IsHighSurrogate(text[count - 1])) count--;
            }
            c.Text(text[..count], SettingsContentX, y, size, Muted, SettingsContentWidth);
            text = text[count..].TrimStart();
            y += size + 6;
        }
        return y;
    }

    public void OpenSettings()
    {
        if (librarySettingsOpen || IsTestplaying || !MultiviewVisible && !PrepareFileOperation()) return;
        multiview?.Library.Refresh();
        if (AudioPlaying) RequestTogglePlayback?.Invoke();
        ResetSettingsDrafts();
        RefreshOsuLinkSettings();
        settingsCategory = SettingsCategory.General;
        librarySettingsOpen = true;
        updatesPage = exportPage = resourcePage = false;
        libraryField = bindingCapture = menu = -1;
        libraryError = "";
        languageMenuOpen = false;
        contextItems.Clear(); hits.Clear(); fields.Clear();
    }

    private void ResetSettingsDrafts()
    {
        ResetShortcutDraft();
        draftAudioDiagnostics = LibrarySettings.AudioDiagnostics;
        draftVarispeed = LibrarySettings.Varispeed;
        draftAudioDiagnosticFrames = LibrarySettings.AudioDiagnosticFrames;
        draftAudioDiagnosticProfile = LibrarySettings.AudioDiagnosticProfile;
        draftWorkspace = LibrarySettings.Workspace;
        draftOsuRoot = LibrarySettings.OsuRoot;
        draftDefaultSkin = LibrarySettings.DefaultSkin ?? "";
        draftRomanisedMetadata = LibrarySettings.RomanisedMetadata;
        draftMapperUsernames = string.Join("; ", LibrarySettings.MapperUsernames ?? []);
        draftScanStandardMaps = LibrarySettings.ScanStandardMaps;
        draftCheckBeatmapUpdates = LibrarySettings.CheckBeatmapUpdates;
        draftImportSliderConversion = LibrarySettings.ImportSliderConversion;
        draftConfirmCompensatedImports = LibrarySettings.ConfirmCompensatedImports;
        draftWarnOnTimingOffsets = LibrarySettings.WarnOnTimingOffsets;
        draftDerandomizeDroplets = LibrarySettings.DerandomizeDroplets;
        draftDerandomizeNewProjects = LibrarySettings.DerandomizeNewProjects;
        draftExperimentalSnapDivisions = LibrarySettings.ExperimentalSnapDivisions;
        draftAspireMapping = LibrarySettings.ExperimentalAspireMapping;
        draftPreserveSameTimeObjects = LibrarySettings.PreserveSameTimeObjects;
        draftLazerEditing = LibrarySettings.LazerEditing;
        draftCatchHitLighting = LibrarySettings.CatchHitLighting;
        draftUseFixedHitLightingColour = LibrarySettings.UseFixedHitLightingColour;
        draftSettingsColours[HitLightingColourIndex] = LibrarySettings.HitLightingColour;
        draftReverseCanvasScroll = LibrarySettings.ReverseCanvasScroll;
        draftFreehand = LibrarySettings.Freehand;
        drawingControl = -1;
        trialPoints.Clear();
        draftTestplayLatency = LibrarySettings.TestplayLatency;
        draftLowLatencyDisplay = LibrarySettings.LowLatencyDisplay;
        draftUiScalePercent = LibrarySettings.UiScalePercent;
        draftEditorTheme = CurrentEditorTheme;
        draftCustomTheme = LibrarySettings.CustomTheme;
        customThemePreview = null;
        draftFullscreen = LibrarySettings.Fullscreen;
        draftSettingsColours[0] = LibrarySettings.StandIndicatorColour;
        draftSettingsColours[1] = LibrarySettings.WalkIndicatorColour;
        draftSettingsColours[2] = LibrarySettings.DashIndicatorColour;
        draftSettingsColours[3] = LibrarySettings.HyperDashIndicatorColour;
        draftSettingsColours[4] = LibrarySettings.CanvasGridColour;
        draftSettingsColours[5] = LibrarySettings.CanvasCentreLineColour;
        draftSettingsColours[6] = LibrarySettings.SelectionHighlightColour;
        draftCanvasGridOpacity = LibrarySettings.CanvasGridOpacity;
        draftMovementLabelTimeThresholdMs = LibrarySettings.MovementLabelTimeThresholdMs;
        settingsColourIndex = -1; settingsColourDrag = 0; settingsColourHex = settingsColourError = "";
        draftTestplayKeys = [LibrarySettings.TestplayLeftKey, LibrarySettings.TestplayRightKey, LibrarySettings.TestplayDashKey];
        draftTestplayStartupDelaySeconds = LibrarySettings.TestplayStartupDelaySeconds;
        draftTestplaySpeed = LibrarySettings.TestplaySpeed;
        draftShowTestplayCombo = LibrarySettings.ShowTestplayCombo;
        draftShowTestplayFruitStack = LibrarySettings.ShowTestplayFruitStack;
        draftBackgroundDim = LibrarySettings.BackgroundDim;
        draftMappingCanvasBackgroundDim = LibrarySettings.MappingCanvasBackgroundDim;
        draftForceBackgroundDim = LibrarySettings.ForceBackgroundDim;
        draftEnableVideoStoryboard = LibrarySettings.EnableVideoStoryboard;
    }

    private bool SettingsRootsChanged => draftWorkspace != LibrarySettings.Workspace || draftOsuRoot != LibrarySettings.OsuRoot;

    private bool SettingsChanged => ShortcutsChanged || draftEnableVideoStoryboard != LibrarySettings.EnableVideoStoryboard || draftMapperUsernames != string.Join("; ", LibrarySettings.MapperUsernames ?? []) ||
        draftScanStandardMaps != LibrarySettings.ScanStandardMaps || draftCheckBeatmapUpdates != LibrarySettings.CheckBeatmapUpdates ||
        draftMappingCanvasBackgroundDim != LibrarySettings.MappingCanvasBackgroundDim ||
        draftSettingsColours[4] != LibrarySettings.CanvasGridColour ||
        draftSettingsColours[5] != LibrarySettings.CanvasCentreLineColour ||
        draftCanvasGridOpacity != LibrarySettings.CanvasGridOpacity ||
        draftMovementLabelTimeThresholdMs != LibrarySettings.MovementLabelTimeThresholdMs ||
        draftVarispeed != LibrarySettings.Varispeed ||
        draftAudioDiagnostics != LibrarySettings.AudioDiagnostics ||
        draftAudioDiagnosticFrames != LibrarySettings.AudioDiagnosticFrames ||
        draftAudioDiagnosticProfile != LibrarySettings.AudioDiagnosticProfile ||
        draftForceBackgroundDim != LibrarySettings.ForceBackgroundDim || draftBackgroundDim != LibrarySettings.BackgroundDim || draftShowTestplayCombo != LibrarySettings.ShowTestplayCombo || draftShowTestplayFruitStack != LibrarySettings.ShowTestplayFruitStack || draftWorkspace != LibrarySettings.Workspace ||
        draftOsuRoot != LibrarySettings.OsuRoot ||
        draftDefaultSkin != (LibrarySettings.DefaultSkin ?? "") ||
        draftRomanisedMetadata != LibrarySettings.RomanisedMetadata ||
        draftImportSliderConversion != LibrarySettings.ImportSliderConversion ||
        draftConfirmCompensatedImports != LibrarySettings.ConfirmCompensatedImports ||
        draftWarnOnTimingOffsets != LibrarySettings.WarnOnTimingOffsets ||
        FirstRunSetupVisible && (draftDerandomizeDroplets != LibrarySettings.DerandomizeDroplets ||
            draftDerandomizeNewProjects != LibrarySettings.DerandomizeNewProjects) ||
        draftTestplayLatency != LibrarySettings.TestplayLatency ||
        draftLowLatencyDisplay != LibrarySettings.LowLatencyDisplay ||
        draftUiScalePercent != LibrarySettings.UiScalePercent ||
        draftEditorTheme != CurrentEditorTheme || draftCustomTheme != LibrarySettings.CustomTheme ||
        draftSettingsColours[6] != LibrarySettings.SelectionHighlightColour ||
        draftFullscreen != LibrarySettings.Fullscreen ||
        draftExperimentalSnapDivisions != LibrarySettings.ExperimentalSnapDivisions ||
        draftAspireMapping != LibrarySettings.ExperimentalAspireMapping ||
        draftPreserveSameTimeObjects != LibrarySettings.PreserveSameTimeObjects ||
        draftLazerEditing != LibrarySettings.LazerEditing ||
        draftCatchHitLighting != LibrarySettings.CatchHitLighting ||
        draftUseFixedHitLightingColour != LibrarySettings.UseFixedHitLightingColour ||
        draftSettingsColours[HitLightingColourIndex] != LibrarySettings.HitLightingColour ||
        draftReverseCanvasScroll != LibrarySettings.ReverseCanvasScroll ||
        draftFreehand != LibrarySettings.Freehand ||
        draftSettingsColours[0] != LibrarySettings.StandIndicatorColour ||
        draftSettingsColours[1] != LibrarySettings.WalkIndicatorColour ||
        draftSettingsColours[2] != LibrarySettings.DashIndicatorColour ||
        draftSettingsColours[3] != LibrarySettings.HyperDashIndicatorColour ||
        draftTestplayKeys[0] != LibrarySettings.TestplayLeftKey ||
        draftTestplayKeys[1] != LibrarySettings.TestplayRightKey ||
        draftTestplayKeys[2] != LibrarySettings.TestplayDashKey ||
        draftTestplayStartupDelaySeconds != LibrarySettings.TestplayStartupDelaySeconds ||
        draftTestplaySpeed != LibrarySettings.TestplaySpeed;

    private void CloseSettings()
    {
        if (FirstRunSetupVisible) { ExitFirstRun(); return; }
        FinishBackgroundDimDrag();
        FinishVolumeDrag();
        workspaceScrollDragging = false;
        drawingControl = -1;
        trialPoints.Clear();
        librarySettingsOpen = false;
        CancelShortcutCapture(); shortcutResetMode = false; shortcutPhysicalKeys.Clear();
        customThemePreview = null;
        settingsColourIndex = -1;
        settingsColourDrag = 0;
        libraryField = bindingCapture = -1;
        languageMenuOpen = false;
        contextItems.Clear(); hits.Clear();
    }

    private void DrawSettings(ICanvas c)
    {
        if (!librarySettingsOpen) return;
        if (FirstRunSetupVisible) { DrawFirstRunSetup(c); return; }
        hits.Clear(); fields.Clear();
        if (customThemePreview is not { } preview) { DrawSettingsPage(c); return; }
        var pointer = (mouseX, mouseY);
        mouseX = mouseY = -1;
        try { DrawSettingsPage(c); }
        finally { (mouseX, mouseY) = pointer; }
        hits.Clear();
        DrawCustomTheme(c, preview);
    }

    private void DrawSettingsPage(ICanvas c)
    {
        var r = SettingsBounds;
        c.Fill(new(0, 0, width, height), Background, opacity: .8f);
        c.Fill(r, Panel, 8); c.Stroke(r, Grid, radius: 8);
        c.Text(L.Get("library.settings"), r.X + 20, r.Y + 16, 19, Foreground, r.Width - 80, true);
        SettingsButton(c, new(r.Right - 48, r.Y + 10, 32, 28), "×", CloseSettings);
        c.Line(r.X + 214, r.Y + 56, r.X + 214, r.Bottom - 20, Grid);
        for (int i = 0; i < SettingsNavigation.Length; i++)
        {
            var category = SettingsNavigation[i];
            if (category == SettingsCategory.Updates && RequestUpdateCheck is null) continue;
            var tab = new Rect(r.X + 16, r.Y + 78 + i * Math.Min(48, (r.Height - 108) / SettingsNavigation.Length), 182, 38);
            if (category == SettingsCategory.Experimental) ExperimentalSettingsBounds = tab;
            Button(c, tab, L.Get(SettingsCategoryKey(category)), () =>
            {
                FinishVolumeDrag(); FinishBackgroundDimDrag(); libraryField = bindingCapture = -1; contextItems.Clear();
                settingsCategory = category; workspaceScroll = 0; CancelShortcutCapture();
                if (category == SettingsCategory.OsuLinks) { RefreshOsuLinkSettings(); LoadOsuLinkApplications(); }
                if (category == SettingsCategory.Workspace) { workspaceScroll = 0; StartStorage(); }
                if (category == SettingsCategory.Updates && UpdateStatus.Phase is UpdatePhase.Idle or UpdatePhase.Current or UpdatePhase.Failed)
                    RequestUpdateCheck?.Invoke();
            }, settingsCategory == category, fontSize: SettingsTextSize);
        }
        c.Text(L.Get(SettingsCategoryKey(settingsCategory)), SettingsContentX, SettingsTop + 82, 24, Foreground, SettingsContentWidth, true);
        switch (settingsCategory)
        {
            case SettingsCategory.Shortcuts:
                DrawShortcutSettings(c);
                return;
            case SettingsCategory.OsuLinks:
                DrawOsuLinkSettings(c);
                float webTop = OsuLinkClearButtonBounds.Bottom + 32;
                c.Line(SettingsContentX, webTop, SettingsContentX + SettingsContentWidth, webTop, Grid);
                c.Text(L.Get("browser.settings"), SettingsContentX, webTop + 16, SettingsSectionSize, Foreground, SettingsContentWidth, true);
                DrawBrowserSettings(c, webTop + 48);
                break;
            case SettingsCategory.General:
                workspaceScrollBounds = new(SettingsContentX, SettingsTop + 116, SettingsContentWidth + 12, SettingsBounds.Height - 208);
                workspaceScroll = Math.Clamp(workspaceScroll, 0, Math.Max(0, GeneralContentHeight - workspaceScrollBounds.Height));
                float generalTop = SettingsTop - workspaceScroll;
                int generalFirstHit = hits.Count;
                c.Clip(workspaceScrollBounds);
                float rowWidth = SettingsContentWidth;
                float labelWidth = Math.Min(240, rowWidth / 2);
                float controlX = SettingsContentX + labelWidth + 16;
                float controlWidth = rowWidth - labelWidth - 16;
                c.Text(L.Get("settings.romanisedLabel"), SettingsContentX, generalTop + 138.5f, SettingsTextSize, Foreground, labelWidth, true);
                var romanisedBounds = new Rect(controlX, generalTop + 128, controlWidth, 32);
                c.Fill(romanisedBounds, Surface, 4); c.Stroke(romanisedBounds, Grid, radius: 4);
                SettingsButton(c, romanisedBounds,
                    L.Get(draftRomanisedMetadata ? "settings.romanisedOn" : "settings.romanisedOff"),
                    () => draftRomanisedMetadata = !draftRomanisedMetadata, draftRomanisedMetadata);
                c.Text(L.Get("ui.language"), SettingsContentX, generalTop + 186.5f, SettingsTextSize, Foreground, labelWidth, true);
                DrawLanguageButton(c, new(controlX, generalTop + 176, controlWidth, 32));
                if (SupportsDisplayMode)
                {
                    float displayWidth = SettingsContentWidth;
                    c.Text(L.Get("settings.displayMode"), SettingsContentX, generalTop + 232, SettingsTextSize, Foreground, displayWidth, true);
                    c.Fill(new(SettingsContentX, generalTop + 260, displayWidth, 44), Gold, 4, .12f);
                    c.Text(L.Get("settings.displayDelayHint"), SettingsContentX + 12, generalTop + 269, 12, Gold, displayWidth - 24);
                    c.Text(L.Get("settings.displayChangeHint"), SettingsContentX + 12, generalTop + 287, 12, Gold, displayWidth - 24);
                    var displayBounds = new Rect(SettingsContentX, generalTop + 320, displayWidth, 32);
                    SettingsButton(c, displayBounds,
                        L.Get(draftLowLatencyDisplay ? "settings.displayImmediate" : "settings.displayVsync") + " ▾",
                        () => OpenDisplayModeMenu(displayBounds));
                }
                float fullscreenTop = generalTop + (SupportsDisplayMode ? 376 : 232);
                if (SupportsFullscreen)
                {
                    c.Text(L.Get("settings.fullscreen"), SettingsContentX, fullscreenTop, SettingsTextSize, Foreground, SettingsContentWidth, true);
                    SettingsButton(c, new(SettingsContentX, fullscreenTop + 28, SettingsContentWidth, SettingsControlHeight),
                        L.Get(draftFullscreen ? "settings.fullscreenOn" : "settings.fullscreenOff"),
                        () => draftFullscreen = !draftFullscreen, draftFullscreen);
                    c.Text(L.Get("settings.fullscreenShortcut"), SettingsContentX, fullscreenTop + 72, SettingsHintSize, Muted, SettingsContentWidth);
                }
                float dropletsTop = fullscreenTop + (SupportsFullscreen ? 108 : 0);
                c.Line(SettingsContentX, dropletsTop, SettingsContentX + SettingsContentWidth, dropletsTop, Grid);
                c.Text(L.Get("randomize.title"), SettingsContentX, dropletsTop + 12, SettingsSectionSize, Foreground, SettingsContentWidth, true);
                var dropletHint = WrapSyncText(c, L.Get("settings.dropletManagementHint"), SettingsContentWidth);
                for (int i = 0; i < dropletHint.Length; i++)
                    c.Text(dropletHint[i].Text, SettingsContentX, dropletsTop + 40 + i * 18, SettingsHintSize, Muted, SettingsContentWidth);
                SettingsButton(c, new(SettingsContentX, dropletsTop + 46 + dropletHint.Length * 18, SettingsContentWidth, SettingsControlHeight),
                    L.Get("settings.openDropletSettings"), OpenDropletSettingsFromGeneral);
                float importBottom = DrawMapImportSettings(c, dropletsTop + 100 + dropletHint.Length * 18);
                LibraryTextField(c, 7, L.Get("settings.mapperUsernames"), draftMapperUsernames, importBottom + 16);
                float libraryBottom = SettingsParagraph(c, L.Get("settings.mapperUsernamesHint"), importBottom + 84);
                float scanTop = libraryBottom + 16;
                c.Line(SettingsContentX, scanTop, SettingsContentX + SettingsContentWidth, scanTop, Grid);
                c.Text(L.Get("settings.importSettings"), SettingsContentX, scanTop + 12, SettingsSectionSize, Foreground, SettingsContentWidth, true);
                TimingCheck(c, new(SettingsContentX, scanTop + 44, SettingsContentWidth, SettingsControlHeight),
                    "settings.scanStandardMaps", draftScanStandardMaps, () => draftScanStandardMaps = !draftScanStandardMaps);
                TimingCheck(c, new(SettingsContentX, scanTop + 82, SettingsContentWidth, SettingsControlHeight),
                    "settings.checkBeatmapUpdates", draftCheckBeatmapUpdates, () => draftCheckBeatmapUpdates = !draftCheckBeatmapUpdates);
                generalContentHeight = scanTop + 82 + SettingsControlHeight - generalTop - 116 + 12;
                c.Unclip();
                ClipSettingsHits(generalFirstHit);
                DrawSettingsScrollbar(c, GeneralContentHeight);
                break;
            case SettingsCategory.Workspace:
                DrawWorkspaceSettings(c);
                break;
            case SettingsCategory.Appearance:
                DrawEditorThemeSelector(c);
                var scaleBounds = EditorThemeSelectorBounds with { Y = EditorThemeSelectorBounds.Bottom + 8 };
                c.Text(L.Get("settings.uiScale"), SettingsContentX, scaleBounds.Y + 8, SettingsTextSize, Foreground, scaleBounds.X - SettingsContentX - 12, true);
                SettingsButton(c, scaleBounds, $"{draftUiScalePercent}% ▾", () => OpenUiScaleMenu(scaleBounds));
                var highlightBounds = new Rect(SettingsContentX, scaleBounds.Bottom + 8, SettingsContentWidth - 130, SettingsControlHeight);
                c.Fill(highlightBounds, Surface, 4); c.Stroke(highlightBounds, Grid, radius: 4);
                c.Fill(new(highlightBounds.X + 7, highlightBounds.Y + 6, 20, 20), draftSettingsColours[6], 3);
                c.Text(L.Get("settings.selectionHighlight"), highlightBounds.X + 36, highlightBounds.Y + 7.5f,
                    SettingsTextSize, Foreground, highlightBounds.Width - 124);
                c.Text($"#{draftSettingsColours[6]:X6}", highlightBounds.Right - 82, highlightBounds.Y + 7.5f, SettingsTextSize, Muted, 76);
                hits.Add(new(highlightBounds, () => OpenSettingsColourPicker(6), true));
                SettingsButton(c, new(highlightBounds.Right + 10, highlightBounds.Y, 120, SettingsControlHeight),
                    L.Get("settings.indicatorReset"), () => draftSettingsColours[6] = FruitsAtelier.Core.LibrarySettings.DefaultSelectionHighlightColour);
                c.Line(SettingsContentX, SettingsTop + 252, SettingsContentX + SettingsContentWidth, SettingsTop + 252, Grid);
                DrawSkinSelector(c, SettingsSkinSelectorBounds);
                LibraryTextField(c, 4, L.Get("skin.defaultArchive"), draftDefaultSkin, SettingsTop + 304);
                c.Line(SettingsContentX, SettingsTop + 376, SettingsContentX + SettingsContentWidth, SettingsTop + 376, Grid);
                SettingsButton(c, HitLightingSettingsBounds, L.Get(HitLightingKey(draftCatchHitLighting)) + " ▾",
                    () => OpenHitLightingMenu(HitLightingSettingsBounds));
                DrawTestplayCheckbox(c, TestplayFruitStackBounds, L.Get("testplay.showFruitStack"),
                    draftShowTestplayFruitStack, () => draftShowTestplayFruitStack = !draftShowTestplayFruitStack);
                string beamLabel = L.Get("skin.fixedBeamColour");
                FixedBeamColourBounds = new(SettingsContentX, HitLightingSettingsBounds.Bottom + 8,
                    Math.Max(172, c.MeasureText(beamLabel, SettingsTextSize) + 36), SettingsControlHeight);
                DrawTestplayCheckbox(c, FixedBeamColourBounds, beamLabel,
                    draftUseFixedHitLightingColour, () => draftUseFixedHitLightingColour = !draftUseFixedHitLightingColour);
                if (draftUseFixedHitLightingColour)
                {
                    var picker = BeamColourPickerBounds;
                    uint colour = draftSettingsColours[HitLightingColourIndex];
                    c.Fill(picker, Surface, 4); c.Stroke(picker, Grid, radius: 4);
                    var swatch = new Rect(picker.X + 7, picker.Y + 6, 20, 20);
                    c.Fill(swatch, colour, 3); c.Stroke(swatch, Grid, radius: 3);
                    c.Text($"#{colour:X6}", picker.X + 36, picker.Y + 7.5f, SettingsTextSize, Foreground, 76);
                    hits.Add(new(picker, () => OpenSettingsColourPicker(HitLightingColourIndex), true));
                }
                break;
            case SettingsCategory.Experimental:
                float snapToggleTop = SettingsParagraph(c, L.Get("settings.experimentalSnapDivisions"), SettingsTop + 128, SettingsTextSize);
                SettingsButton(c, new(SettingsContentX, snapToggleTop + 12, SettingsContentWidth, SettingsControlHeight),
                    L.Get(draftExperimentalSnapDivisions ? "settings.romanisedOn" : "settings.romanisedOff"),
                    () => draftExperimentalSnapDivisions = !draftExperimentalSnapDivisions, draftExperimentalSnapDivisions);
                LazerEditingToggleBounds = new(SettingsContentX, snapToggleTop + 76, SettingsContentWidth, SettingsControlHeight);
                SettingsButton(c, LazerEditingToggleBounds,
                    L.Get("settings.lazerEditing", L.Get(draftLazerEditing ? "settings.romanisedOn" : "settings.romanisedOff")),
                    () => draftLazerEditing = !draftLazerEditing, draftLazerEditing);
                AspireMappingToggleBounds = new(SettingsContentX, LazerEditingToggleBounds.Bottom + 12, SettingsContentWidth, SettingsControlHeight);
                SettingsButton(c, AspireMappingToggleBounds,
                    L.Get("settings.aspireMapping", L.Get(draftAspireMapping ? "settings.romanisedOn" : "settings.romanisedOff")),
                    () => draftAspireMapping = !draftAspireMapping, draftAspireMapping);
                float preserveToggleTop = SettingsParagraph(c, L.Get("settings.preserveSameTimeObjects"), AspireMappingToggleBounds.Bottom + 20, SettingsTextSize);
                PreserveSameTimeObjectsToggleBounds = new(SettingsContentX, preserveToggleTop + 12, SettingsContentWidth, SettingsControlHeight);
                SettingsButton(c, PreserveSameTimeObjectsToggleBounds,
                    L.Get(draftPreserveSameTimeObjects ? "settings.romanisedOn" : "settings.romanisedOff"),
                    () => draftPreserveSameTimeObjects = !draftPreserveSameTimeObjects, draftPreserveSameTimeObjects);
                break;
            case SettingsCategory.MappingCanvas:
                DrawMappingCanvasSettings(c);
                break;
            case SettingsCategory.Testplay:
                DrawTestplayBindings(c);
                break;
            case SettingsCategory.Updates:
                DrawUpdates(c, SettingsContentX, true);
                break;
            case SettingsCategory.Audio:
                DrawAudioSettings(c);
                break;
        }
        if (settingsCategory == SettingsCategory.OsuLinks) return;
        c.Line(SettingsContentX, r.Bottom - 86, r.Right - 24, r.Bottom - 86, Grid);
        c.Text(libraryError, SettingsContentX, r.Bottom - 116, 13, Error, SettingsContentWidth);
        bool canApply = SettingsChanged && (!SettingsRootsChanged || scanTask is null && searchTask is null);
        SettingsButton(c, new(SettingsContentX, r.Bottom - 64, 200, SettingsControlHeight), L.Get("library.apply"), () => ApplySettings(),
            active: canApply, enabled: canApply);
        if (settingsColourIndex >= 0 && customThemePreview is null) DrawSettingsColourPicker(c);
        if (settingsCategory == SettingsCategory.Workspace) DrawStorageTooltip(c);
        if (settingsCategory == SettingsCategory.Audio && workspaceScrollBounds.Contains(mouseX, mouseY)
            && VarispeedSettingsBounds.Contains(mouseX, mouseY))
            DrawPaletteTooltip(c, L.Get("settings.varispeedHint"), VarispeedSettingsBounds, left: false, above: true, centered: true);
    }

    private static string HitLightingKey(CatchHitLightingMode mode) => mode switch
    {
        CatchHitLightingMode.On => "skin.hitLightingOn",
        CatchHitLightingMode.Off => "skin.hitLightingOff",
        _ => "skin.hitLightingFollowMode"
    };

    private void OpenHitLightingMenu(Rect bounds)
    {
        contextItems.Clear();
        foreach (var mode in Enum.GetValues<CatchHitLightingMode>())
            contextItems.Add(new((draftCatchHitLighting == mode ? "✓ " : "") + L.Get(HitLightingKey(mode)),
                () => draftCatchHitLighting = mode));
        float menuHeight = 12 + contextItems.Count * 32;
        contextBounds = new(bounds.X, Math.Clamp(bounds.Bottom + 4, 0, Math.Max(0, height - menuHeight)), bounds.Width, menuHeight);
    }

    private void OpenUiScaleMenu(Rect bounds)
    {
        languageMenuOpen = false; menu = -1; contextItems.Clear();
        libraryField = bindingCapture = -1;
        for (int percent = FruitsAtelier.Core.LibrarySettings.MinimumUiScalePercent;
            percent <= FruitsAtelier.Core.LibrarySettings.MaximumUiScalePercent; percent += FruitsAtelier.Core.LibrarySettings.UiScaleStep)
        {
            int value = percent;
            contextItems.Add(new((draftUiScalePercent == value ? "✓ " : "") + $"{value}%", () => draftUiScalePercent = value));
        }
        float menuHeight = 12 + contextItems.Count * 32;
        contextBounds = new(bounds.X, Math.Clamp(bounds.Bottom + 4, 0, Math.Max(0, height - menuHeight)), bounds.Width, menuHeight);
    }

    internal Rect EditorThemeSelectorBounds => new(SettingsContentX + Math.Min(180, SettingsContentWidth * .4f),
        SettingsTop + 128, SettingsContentWidth - Math.Min(180, SettingsContentWidth * .4f), SettingsControlHeight);

    private SeasonalEvent? GetSeasonalEvent()
    {
        var now = timeProvider.GetLocalNow();
        var local = DateOnly.FromDateTime(now.DateTime);
        SeasonalEvent candidate;
        if (local.Month == 12)
            candidate = new(local, new DateOnly(local.Year, 12, 25));
        else
        {
            var china = DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(8)).DateTime);
            if (china is not { Month: 1 or 2, Year: >= 1901 and <= 2100 }) return null;
            if (chineseNewYear.Year != china.Year)
                chineseNewYear = DateOnly.FromDateTime(new ChineseLunisolarCalendar().ToDateTime(china.Year, 1, 1, 0, 0, 0, 0));
            candidate = new(china, chineseNewYear);
        }
        return candidate.Contains(candidate.Today) ? candidate : null;
    }

    private void RefreshSeasonalTheme()
    {
        var available = GetSeasonalEvent();
        if (available == seasonalEvent) return;
        bool previewing = draftEditorTheme != CurrentEditorTheme;
        seasonalEvent = available;
        if (!previewing || draftEditorTheme is null) draftEditorTheme = CurrentEditorTheme;
        if (librarySettingsOpen && settingsCategory == SettingsCategory.Appearance) contextItems.Clear();
        papaya = null;
    }

    private static string EditorThemeKey(EditorThemeId theme) => "settings.theme." + theme.ToString().ToLowerInvariant();

    private string EditorThemeKey(EditorThemeId? theme) => theme is { } id ? EditorThemeKey(id)
        : IsChineseNewYear ? "settings.theme.chineseNewYear" : "settings.theme.christmas";

    private void DrawEditorThemeSelector(ICanvas c)
    {
        var bounds = EditorThemeSelectorBounds;
        c.Text(L.Get("settings.editorTheme"), SettingsContentX, bounds.Y + 8, SettingsTextSize,
            Foreground, bounds.X - SettingsContentX - 12, true);
        if (draftEditorTheme == EditorThemeId.Custom)
        {
            float editWidth = Math.Min(120, bounds.Width * .4f);
            SettingsButton(c, new(bounds.Right - editWidth, bounds.Y, editWidth, bounds.Height), L.Get("ui.edit"), OpenCustomTheme);
            bounds = bounds with { Width = bounds.Width - editWidth - 10 };
        }
        SettingsButton(c, bounds, L.Get(EditorThemeKey(draftEditorTheme)) + " ▾", () =>
        {
            languageMenuOpen = false; menu = -1; contextItems.Clear();
            libraryField = bindingCapture = -1;
            void AddTheme(EditorThemeId? theme) => contextItems.Add(new(
                (draftEditorTheme == theme ? "✓ " : "") + L.Get(EditorThemeKey(theme)),
                theme == EditorThemeId.Custom ? OpenCustomTheme : () => draftEditorTheme = theme));
            foreach (var theme in Enum.GetValues<EditorThemeId>()) AddTheme(theme);
            if (seasonalEvent.HasValue) AddTheme(null);
            float menuHeight = 12 + contextItems.Count * 32;
            contextBounds = new(bounds.X, Math.Clamp(bounds.Bottom + 4, 0, Math.Max(0, height - menuHeight)), bounds.Width, menuHeight);
        });
    }

    private void OpenDisplayModeMenu(Rect bounds)
    {
        languageMenuOpen = false; menu = -1; contextItems.Clear();
        libraryField = bindingCapture = -1;
        foreach (bool lowLatency in new[] { false, true })
            contextItems.Add(new((draftLowLatencyDisplay == lowLatency ? "✓ " : "") +
                L.Get(lowLatency ? "settings.displayImmediate" : "settings.displayVsync"),
                () => draftLowLatencyDisplay = lowLatency));
        const float menuHeight = 12 + 2 * 32;
        contextBounds = new(bounds.X, Math.Clamp(bounds.Bottom + 4, 0, Math.Max(0, height - menuHeight)), bounds.Width, menuHeight);
    }

    internal void ApplySettings(string? settingsPath = null, bool force = false, bool persist = true)
    {
        FinishBackgroundDimDrag();
        if (!SettingsChanged && !force) return;
        if (draftWorkspace != LibrarySettings.Workspace && (PatternEditingActive || PatternEditingBusy))
        { libraryError = L.Get("gallery.finishEditing"); return; }
        try
        {
            bool restartAudio = persist && AudioDiagnosticSettingsChanged && RequestAudioDiagnosticRestart is not null;
            float audioScroll = workspaceScroll;
            var settings = LibrarySettings.ShallowCopy();
            settings.Workspace = draftWorkspace;
            // Assigning OsuRoot clears the legacy standalone Songs directory.
            if (draftOsuRoot != LibrarySettings.OsuRoot) settings.OsuRoot = draftOsuRoot;
            settings.DefaultSkin = string.IsNullOrWhiteSpace(draftDefaultSkin) ? null : Path.GetFullPath(draftDefaultSkin);
            settings.FirstRunSetupVersion = LibrarySettings.FirstRunSetupVersion;
            settings.ShortcutBindings = CopyBindings(draftShortcuts);
            settings.TestplayLeftKey = draftTestplayKeys[0]; settings.TestplayRightKey = draftTestplayKeys[1]; settings.TestplayDashKey = draftTestplayKeys[2];
            settings.TestplayStartupDelaySeconds = draftTestplayStartupDelaySeconds;
            settings.TestplaySpeed = draftTestplaySpeed;
            settings.TestplayMods = LibrarySettings.TestplayMods;
            settings.ShowTestplayCombo = draftShowTestplayCombo;
            settings.ShowTestplayFruitStack = draftShowTestplayFruitStack;
            settings.BackgroundDim = draftBackgroundDim;
            settings.MappingCanvasBackgroundDim = draftMappingCanvasBackgroundDim;
            settings.CanvasGridColour = draftSettingsColours[4];
            settings.CanvasCentreLineColour = draftSettingsColours[5];
            settings.CanvasGridOpacity = draftCanvasGridOpacity;
            settings.MovementLabelTimeThresholdMs = draftMovementLabelTimeThresholdMs;
            settings.ForceBackgroundDim = draftForceBackgroundDim;
            settings.EnableVideoStoryboard = draftEnableVideoStoryboard;
            settings.RomanisedMetadata = draftRomanisedMetadata;
            settings.MapperUsernames = draftMapperUsernames.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).ToList();
            settings.ScanStandardMaps = draftScanStandardMaps;
            settings.CheckBeatmapUpdates = draftCheckBeatmapUpdates;
            settings.ImportSliderConversion = draftImportSliderConversion;
            settings.ConfirmCompensatedImports = draftConfirmCompensatedImports;
            settings.WarnOnTimingOffsets = draftWarnOnTimingOffsets;
            settings.DerandomizeDroplets = FirstRunSetupVisible ? draftDerandomizeDroplets : LibrarySettings.DerandomizeDroplets;
            settings.DerandomizeNewProjects = FirstRunSetupVisible ? draftDerandomizeNewProjects : LibrarySettings.DerandomizeNewProjects;
            settings.DefaultDropletMode = LibrarySettings.DefaultDropletMode;
            settings.DefaultDropletHardRock = LibrarySettings.DefaultDropletHardRock;
            settings.DefaultDropletStrength = LibrarySettings.DefaultDropletStrength;
            settings.DefaultDropletSeed = LibrarySettings.DefaultDropletSeed;
            settings.TestplayLatency = draftTestplayLatency;
            settings.LowLatencyDisplay = draftLowLatencyDisplay;
            settings.UiScalePercent = draftUiScalePercent;
            if (draftEditorTheme is { } theme) settings.EditorTheme = theme;
            settings.CustomTheme = draftCustomTheme;
            if (seasonalEvent is { } current) settings.SeasonalThemeDismissedOn = draftEditorTheme.HasValue ? current.Today : null;
            settings.SelectionHighlightColour = draftSettingsColours[6];
            settings.Fullscreen = draftFullscreen;
            settings.ExperimentalSnapDivisions = draftExperimentalSnapDivisions;
            settings.ExperimentalAspireMapping = draftAspireMapping;
            settings.PreserveSameTimeObjects = draftPreserveSameTimeObjects;
            settings.LazerEditing = draftLazerEditing;
            settings.MappingSpeedDistanceSnap = LibrarySettings.MappingSpeedDistanceSnap;
            settings.LazerSpeedDistanceSnap = LibrarySettings.LazerSpeedDistanceSnap;
            settings.LazerDistanceCustomSpeeds = LibrarySettings.LazerDistanceCustomSpeeds;
            settings.ManualComboColour = LibrarySettings.ManualComboColour;
            settings.AutoComboColour = LibrarySettings.AutoComboColour;
            settings.LazerDistanceGuidesVisible = LibrarySettings.LazerDistanceGuidesVisible;
            settings.RotationSelectionCentre = LibrarySettings.RotationSelectionCentre;
            settings.RotationClockwise = LibrarySettings.RotationClockwise;
            settings.CatchHitLighting = draftCatchHitLighting;
            settings.UseFixedHitLightingColour = draftUseFixedHitLightingColour;
            settings.HitLightingColour = draftSettingsColours[HitLightingColourIndex];
            settings.ReverseCanvasScroll = draftReverseCanvasScroll;
            settings.Freehand = draftFreehand;
            settings.StandIndicatorColour = draftSettingsColours[0]; settings.WalkIndicatorColour = draftSettingsColours[1];
            settings.DashIndicatorColour = draftSettingsColours[2]; settings.HyperDashIndicatorColour = draftSettingsColours[3];
            settings.MasterVolume = LibrarySettings.MasterVolume; settings.SongVolume = LibrarySettings.SongVolume; settings.HitsoundVolume = LibrarySettings.HitsoundVolume;
            settings.UseSkinSounds = LibrarySettings.UseSkinSounds;
            settings.AudioDiagnostics = draftAudioDiagnostics;
            settings.Varispeed = draftVarispeed;
            settings.AudioDiagnosticFrames = draftAudioDiagnosticFrames;
            settings.AudioDiagnosticProfile = draftAudioDiagnosticProfile;
            settings.PlaybackLineFromBottom = LibrarySettings.PlaybackLineFromBottom;
            settings.CanvasZoom = LibrarySettings.CanvasZoom;
            settings.CanvasTimeZoom = LibrarySettings.CanvasTimeZoom;
            settings.UniformCanvasScale = LibrarySettings.UniformCanvasScale;
            settings.MapEditingPreferences = LibrarySettings.MapEditingPreferences;
            settings.MapTemplates = LibrarySettings.MapTemplates;
            settings.NewDifficultyUseSource = LibrarySettings.NewDifficultyUseSource;
            settings.ObjectTimelineScale = LibrarySettings.ObjectTimelineScale;
            settings.ObjectTimelineHeight = LibrarySettings.ObjectTimelineHeight;
            settings.OverviewTimelineHeight = LibrarySettings.OverviewTimelineHeight;
            settings.OverviewTimelineCollapsed = LibrarySettings.OverviewTimelineCollapsed;
            settings.WaveformSpanMs = LibrarySettings.WaveformSpanMs;
            if (settings.DefaultSkin is { } archive) settings.DefaultSkin = StoreSkinArchive(settings.Workspace, archive).Archive;
            bool workspaceChanged = settings.Workspace != LibrarySettings.Workspace;
            bool rootsChanged = workspaceChanged || settings.OsuRoot != LibrarySettings.OsuRoot;
            bool scanningChanged = settings.ScanStandardMaps != LibrarySettings.ScanStandardMaps;
            bool mappersChanged = !(LibrarySettings.MapperUsernames ?? []).SequenceEqual(settings.MapperUsernames);
            if (persist) settings.Save(settingsPath);
            else
            {
                settings.Workspace = Path.GetFullPath(settings.Workspace);
                if (!string.IsNullOrWhiteSpace(settings.OsuRoot)) settings.OsuRoot = Path.GetFullPath(settings.OsuRoot);
                WorkspaceProject.ValidateRoots(settings.Workspace, settings.Songs);
            }
            if (FirstRunSetupVisible)
            {
                LibrarySettings = settings; ResetSettingsDrafts();
                if (workspaceChanged) ConfigurePatternGallery(Path.Combine(settings.Workspace, "Patterns"));
                libraryField = bindingCapture = -1; libraryError = "";
                InitializeSkin(); return;
            }
            bool fullscreenChanged = settings.Fullscreen != LibrarySettings.Fullscreen;
            bool aspireChanged = settings.ExperimentalAspireMapping != LibrarySettings.ExperimentalAspireMapping;
            bool lazerEditingChanged = settings.LazerEditing != LibrarySettings.LazerEditing;
            if (lazerEditingChanged) CancelInteraction();
            bool mediaChanged = settings.EnableVideoStoryboard != LibrarySettings.EnableVideoStoryboard;
            SaveLibraryMemory(); LibrarySettings = settings;
            if (!settings.CheckBeatmapUpdates)
            {
                PauseVersionChecks();
                updateNoticeUntil = default;
            }
            SetPlaybackSpeed(PlaybackSpeed);
            if (mediaChanged) ApplyMediaPreference();
            if (workspaceChanged) ConfigurePatternGallery(Path.Combine(settings.Workspace, "Patterns"));
            if (lazerEditingChanged) ResetLazerPresentation();
            if (aspireChanged)
            {
                if (!settings.ExperimentalAspireMapping)
                {
                    if (aspireBrush != AspireBrush.None) ChangeTool(Tool.Select);
                    ResetAspireTools();
                    StatusMessage = "";
                }
                if (HasEditorProject && Document.EnableSliderBpmMultiplier) RefreshDisplayedTiming();
            }
            if (!settings.ExperimentalSnapDivisions)
            {
                RestoreTemporarySnap();
                divisor = Math.Min(divisor, 16);
                dsSnap = Math.Min(dsSnap, 16);
                timingSnap = Math.Min(timingSnap, 16);
            }
            ResetSettingsDrafts();
            if (fullscreenChanged) RequestFullscreen?.Invoke(settings.Fullscreen);
            libraryField = bindingCapture = -1;
            libraryError = "";
            InitializeSkin();
            if (restartAudio)
            {
                CloseSettings();
                RequestAudioDiagnosticRestart?.Invoke(audioScroll);
                return;
            }
            if (!rootsChanged)
            {
                if (mappersChanged) InvalidateLibraryOrganization();
                if (scanningChanged) { InvalidateLibraryOrganization(); StartLibraryScan(); }
                return;
            }
            EnableFileMonitoring();
            libraryTransition = null;
            InvalidateLibraryRatings(); libraryBrowser?.Retire(); libraryBrowser = null; libraryDatabase = null; libraryResultsReady = false;
            foreach (var cached in libraryCategoryBrowsers.Values) cached.Browser?.Retire();
            libraryCategoryBrowsers.Clear();
            LoadLibraryMemory(); StartLibraryScan();
        }
        catch (Exception e) { libraryError = e.Message; }
    }

    private bool FullscreenKeyDown(int virtualKey, bool ctrl, bool shift)
    {
        if (virtualKey != 13 || !altHeld || ctrl || shift || !SupportsFullscreen || CapturingTestplayKey || FirstRunSetupVisible) return false;
        if (!fullscreenShortcutHeld)
        {
            fullscreenShortcutHeld = true;
            LibrarySettings.Fullscreen = !LibrarySettings.Fullscreen;
            draftFullscreen = LibrarySettings.Fullscreen;
            RequestFullscreen?.Invoke(LibrarySettings.Fullscreen);
            RequestViewPreference?.Invoke();
        }
        return true;
    }

    public void UpdateFullscreenState(bool enabled)
    {
        if (LibrarySettings.Fullscreen == enabled) return;
        LibrarySettings.Fullscreen = draftFullscreen = enabled;
        RequestViewPreference?.Invoke();
    }

    private void DrawIndicatorColours(ICanvas c)
    {
        float available = SettingsContentWidth;
        float cellWidth = (available - 12) / 2;
        c.Text(L.Get("settings.indicatorColours"), SettingsContentX, MappingCanvasSettingsTop + 270, SettingsSectionSize, Foreground, available - 190, true);
        string[] names = ["movement.stand", "movement.walk", "movement.dash", "movement.hyperdash"];
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            var bounds = new Rect(SettingsContentX + i % 2 * (cellWidth + 12), MappingCanvasSettingsTop + 308 + i / 2 * 44, cellWidth, SettingsControlHeight);
            c.Fill(bounds, Surface, 4);
            c.Stroke(bounds, Grid, radius: 4);
            var swatch = new Rect(bounds.X + 7, bounds.Y + 6, 20, 20);
            c.Fill(swatch, draftSettingsColours[i], 3); c.Stroke(swatch, Grid, radius: 3);
            c.Text(L.Get(names[i]), bounds.X + 36, bounds.Y + 7.5f, SettingsTextSize, Foreground, cellWidth - 116);
            c.Text($"#{draftSettingsColours[i]:X6}", bounds.Right - 82, bounds.Y + 7.5f, SettingsTextSize, Muted, 76);
            hits.Add(new(bounds, () => OpenSettingsColourPicker(index), true));
        }
        SettingsButton(c, new(SettingsContentX + available - 174, MappingCanvasSettingsTop + 264, 174, SettingsControlHeight), L.Get("settings.indicatorReset"), () =>
        {
            draftSettingsColours[0] = FruitsAtelier.Core.LibrarySettings.DefaultStandIndicatorColour;
            draftSettingsColours[1] = FruitsAtelier.Core.LibrarySettings.DefaultWalkIndicatorColour;
            draftSettingsColours[2] = FruitsAtelier.Core.LibrarySettings.DefaultDashIndicatorColour;
            draftSettingsColours[3] = FruitsAtelier.Core.LibrarySettings.DefaultHyperDashIndicatorColour;
        });
    }

    private uint SettingsPickerColour
    {
        get => customThemePreview is { } preview ? ThemeColours[settingsColourIndex].Read(preview.Theme) : draftSettingsColours[settingsColourIndex];
        set
        {
            if (customThemePreview is { } preview)
                preview.LibrarySettings.CustomTheme = ThemeColours[settingsColourIndex].Write(preview.Theme, value);
            else draftSettingsColours[settingsColourIndex] = value;
        }
    }

    private void OpenSettingsColourPicker(int index)
    {
        settingsColourIndex = index;
        settingsColourOriginal = SettingsPickerColour;
        settingsColourHex = $"#{settingsColourOriginal:X6}";
        settingsColourError = "";
        (settingsHue, settingsSaturation, settingsValue) = ColourToHsv(settingsColourOriginal, settingsHue);
        libraryField = -1;
    }

    private void CancelSettingsColourPicker()
    {
        if (customThemePreview is null) draftSettingsColours[settingsColourIndex] = settingsColourOriginal;
        CloseSettingsColourPicker();
    }

    private void CloseSettingsColourPicker()
    {
        hits.Clear();
        customThemePreview = null;
        settingsColourIndex = -1;
        settingsColourDrag = 0;
        libraryField = -1;
    }

    private void EditSettingsColourHex(string value)
    {
        settingsColourHex = value;
        settingsColourError = "";
        if (customThemePreview is not null && TryReadSettingsColour(out uint colour))
        {
            SettingsPickerColour = colour;
            (settingsHue, settingsSaturation, settingsValue) = ColourToHsv(colour, settingsHue);
        }
    }

    private bool BeginSettingsColourDrag(float x, float y, int button)
    {
        if (settingsColourIndex < 0 || button != 0) return false;
        settingsColourDrag = settingsPalette.Contains(x, y) ? 1 : settingsHueTrack.Contains(x, y) ? 2 : 0;
        if (settingsColourDrag == 0) return false;
        libraryField = -1;
        UpdateSettingsColourDrag(x, y);
        return true;
    }

    private void UpdateSettingsColourDrag(float x, float y)
    {
        if (settingsColourDrag == 1)
        {
            settingsSaturation = Math.Clamp((x - settingsPalette.X) / settingsPalette.Width, 0, 1);
            settingsValue = 1 - Math.Clamp((y - settingsPalette.Y) / settingsPalette.Height, 0, 1);
        }
        else if (settingsColourDrag == 2)
            settingsHue = Math.Clamp((x - settingsHueTrack.X) / settingsHueTrack.Width, 0, .999999) * 360;
        else return;
        uint colour = SongHsv(settingsHue, settingsSaturation, settingsValue);
        SettingsPickerColour = colour;
        settingsColourHex = $"#{colour:X6}";
        settingsColourError = "";
    }

    private bool TryReadSettingsColour(out uint colour)
    {
        var value = settingsColourHex.AsSpan().Trim();
        if (value.StartsWith('#')) value = value[1..];
        colour = 0;
        return value.Length == 6 && uint.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out colour);
    }

    private bool CommitSettingsColourHex()
    {
        if (!TryReadSettingsColour(out uint colour))
        { settingsColourError = L.Get("song.invalidHex"); return false; }
        SettingsPickerColour = colour;
        settingsColourHex = $"#{colour:X6}";
        libraryField = -1;
        return true;
    }

    private void DrawSettingsHexField(ICanvas c, Rect hexField)
    {
        c.Fill(hexField, Surface, 4); c.Stroke(hexField, libraryField == 5 ? Accent : Grid, radius: 4);
        DrawInputText(c, new(hexField.X + 10, hexField.Y + (hexField.Height - 18) / 2, hexField.Width - 20, 18),
            settingsColourHex, SettingsTextSize, libraryField == 5, "library:5");
        hits.Add(new(hexField, () => { libraryField = 5; FocusInput("library:5", settingsColourHex, mouseX); }, true));
    }

    private void DrawSettingsColourPicker(ICanvas c)
    {
        var screen = new Rect(0, 0, width, height);
        c.Fill(screen, 0x000000, opacity: .72f);
        hits.Add(new(screen, () => { }, true));
        var dialog = new Rect((width - 560) / 2, (height - 430) / 2, 560, 430);
        c.Fill(dialog, Panel, 8); c.Stroke(dialog, Grid, radius: 8);
        string[] names = ["movement.stand", "movement.walk", "movement.dash", "movement.hyperdash", "settings.canvasGridLine", "settings.canvasCentreLine", "settings.selectionHighlight", "skin.fixedBeamColour"];
        c.Text(L.Get(names[settingsColourIndex]), dialog.X + 20, dialog.Y + 17, 18, Foreground, 300, true);
        settingsPalette = new(dialog.X + 20, dialog.Y + 58, dialog.Width - 40, 216);
        DrawColourChart(c, settingsPalette, settingsHue, settingsSaturation, settingsValue);
        settingsHueTrack = new(settingsPalette.X, settingsPalette.Bottom + 14, settingsPalette.Width, 22);
        DrawHueTrack(c, settingsHueTrack, settingsHue);
        c.Text(L.Get("settings.indicatorHex"), dialog.X + 68, dialog.Y + 330, 13, Foreground, 120);
        var preview = new Rect(dialog.X + 20, dialog.Y + 350, 38, 38);
        c.Fill(preview, draftSettingsColours[settingsColourIndex], 4); c.Stroke(preview, Grid, radius: 4);
        DrawSettingsHexField(c, new(dialog.X + 68, dialog.Y + 350, 170, 38));
        c.Text(settingsColourError, dialog.X + 20, dialog.Y + 397, 12, Error, 230);
        SettingsButton(c, new(dialog.Right - 276, dialog.Bottom - 55, 120, SettingsControlHeight), L.Get("settings.indicatorCancel"), CancelSettingsColourPicker);
        SettingsButton(c, new(dialog.Right - 144, dialog.Bottom - 55, 120, SettingsControlHeight), L.Get("settings.indicatorDone"), () =>
        {
            if (CommitSettingsColourHex()) CloseSettingsColourPicker();
        });
    }
}
