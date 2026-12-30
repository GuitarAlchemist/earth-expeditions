namespace EarthExpeditions;

/// <summary>Counts time only between two frames that were both shown, a tenth of a second at most each: a hidden or stalled window adds nothing.</summary>
internal sealed class ShownTime { private double? last; public double Seconds { get; private set; } public void Frame(double now, bool shown) { if (shown && last is { } l) Seconds += Math.Clamp(now - l, 0, 0.1); last = shown ? now : null; } }
