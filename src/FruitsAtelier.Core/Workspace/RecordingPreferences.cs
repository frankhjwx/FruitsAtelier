namespace FruitsAtelier.Core;

public record RecordingPreferences
{
    public int Width { get; init; } = 1920;
    public int Height { get; init; } = 1080;
    public int Fps { get; init; } = 60;
    public int Kbps { get; init; } = 12000;
    public bool TwoPass { get; init; } = true;
    public int Dim { get; init; } = 90;
    public bool Background { get; init; } = true;
    public bool Video { get; init; } = true;
    public bool Storyboard { get; init; } = true;
    public bool Gameplay { get; init; } = true;
    public bool Catcher { get; init; } = true;
    public bool Trail { get; init; } = true;
    public bool Stack { get; init; } = true;
    public bool Lighting { get; init; } = true;
    public bool BreakIndicators { get; init; }
    public bool Combo { get; init; } = true;
    public bool Music { get; init; } = true;
    public bool Hitsounds { get; init; } = true;
    public bool Samples { get; init; } = true;
    public int GameplayDim { get; init; } = 90;

    public RecordingPreferences Snapshot() => new(this);
}
