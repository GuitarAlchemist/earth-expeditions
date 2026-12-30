using System.Numerics;
using System.Text.Json;

namespace EarthExpeditions;

/// <summary>Where the eye stands, when, and what is switched on. Angles in degrees, azimuth from the grid's north; metres from the centre of the map.</summary>
internal sealed record View
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };
    public string Nom { get; init; } = "vue";
    public float X { get; init; }
    public float Y { get; init; }
    public float Z { get; init; }
    public float Oeil { get; init; } = 1.7f;
    public float Az { get; init; }
    public float El { get; init; }
    public float Roulis { get; init; }
    public float Fov { get; init; } = 60;
    /// <summary>French legal time, summer time included.</summary>
    public DateTime Date { get; init; } = new(2026, 7, 5, 13, 45, 0);
    public float Trouble { get; init; } = 1;
    /// <summary>0: chosen from the light. Clarte then moves it, in stops.</summary>
    public float Exposition { get; init; }
    public float Clarte { get; init; }
    public float Temps { get; init; }
    public float Essai { get; init; }
    public float ErreurPixels { get; init; } = 0.7f;
    /// <summary>A share from 0 to 1 per brick; missing ones are on.</summary>
    public float[] Briques { get; init; } = [];
    public bool Mots { get; init; }
    public Vector3 Eye => new(X, Y, Z);
    public (Vector3 Right, Vector3 Up, Vector3 Ahead) Axes()
    {
        const float r = MathF.PI / 180; float a = Az * r, e = El * r, t = Roulis * r;
        var ahead = new Vector3(MathF.Cos(e) * MathF.Sin(a), MathF.Cos(e) * MathF.Cos(a), MathF.Sin(e)); var right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitZ)); var up = Vector3.Cross(right, ahead);
        return (right * MathF.Cos(t) + up * MathF.Sin(t), up * MathF.Cos(t) - right * MathF.Sin(t), ahead);
    }
}
