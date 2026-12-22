namespace FruitsAtelier.Core;

public sealed class EditorDockLayouts
{
    public int Version { get; set; } = 1;
    public DockWorkspaceLayout? Mapping { get; set; }
    public DockWorkspaceLayout? Timing { get; set; }
    public DockWorkspaceLayout? Hitsounding { get; set; }
}

public sealed class DockWorkspaceLayout
{
    public DockGroupLayout? Left { get; set; }
    public DockGroupLayout? Right { get; set; }
    public bool PreciseHitsounds { get; set; }
    public bool ShowHitsoundText { get; set; } = true;
    public int PreviewMod { get; set; }
    public int PreviewDisplayMode { get; set; }
    public float? MovementX { get; set; }
    public float? MovementY { get; set; }
    public float MovementScale { get; set; } = 1;
    public bool ShowPrecision { get; set; }
}

public sealed class DockGroupLayout
{
    public string[]? Panels { get; set; }
    public string? Active { get; set; }
    public bool Collapsed { get; set; }
    public float Width { get; set; }
    public float Split { get; set; } = .58f;
}
