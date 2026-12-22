using System.Text.Json.Serialization;

namespace FruitsAtelier.Core;

public enum RandomizerDistribution { Gaussian, Uniform, Laplace, Binary }
public enum RandomizerSliders { Ignore, Translate, Individual }

public sealed record BeatmapRandomizerSettings
{
    public bool Enabled { get; init; }
    public RandomizerDistribution Distribution { get; init; }
    public double Strength { get; init; } = 20;
    public int Seed { get; init; } = 1337;
    public bool PreserveHyperdashes { get; init; } = true;
    public RandomizerSliders Sliders { get; init; } = RandomizerSliders.Translate;
    // Null follows all current and future objects. A saved selection remains fixed when editor focus changes.
    public Guid[]? Targets { get; init; }

    [JsonIgnore] public bool Active => BeatmapRandomizer.IsAvailable && Enabled && Strength > 0;
    internal bool IsValid => double.IsFinite(Strength) && Strength is >= 0 and <= 100
        && Enum.IsDefined(Distribution) && Enum.IsDefined(Sliders)
        && (Targets is null || Targets.Length > 0 && !Targets.Contains(Guid.Empty) && Targets.Distinct().Count() == Targets.Length);

    internal BeatmapRandomizerSettings DeepClone() => this with { Targets = Targets?.ToArray() };
    public bool Equals(BeatmapRandomizerSettings? other) => ReferenceEquals(this, other) || other is not null
        && Enabled == other.Enabled && Distribution == other.Distribution && Strength == other.Strength
        && Seed == other.Seed && PreserveHyperdashes == other.PreserveHyperdashes && Sliders == other.Sliders
        && (ReferenceEquals(Targets, other.Targets) || Targets is not null && other.Targets is not null && Targets.AsSpan().SequenceEqual(other.Targets));
    public override int GetHashCode() => HashCode.Combine(Enabled, Distribution, Strength, Seed, PreserveHyperdashes, Sliders, Targets?.Length);
}
