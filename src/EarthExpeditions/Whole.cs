namespace EarthExpeditions;

internal static class Whole
{
    /// <summary>Makes every item, or drops the ones already made and passes the failure on.</summary>
    public static T[] AllOrNone<T>(Func<T>[] make, Action<T> drop) { var made = new List<T>(); try { foreach (var m in make) made.Add(m()); return [.. made]; } catch { foreach (var m in made) drop(m); throw; } }
}
