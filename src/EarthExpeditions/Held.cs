namespace EarthExpeditions;

/// <summary>What has been made so far, and how to give each thing back, newest first. A constructor that fails halfway leaves nothing behind.</summary>
internal sealed class Held : IDisposable
{
    private readonly Stack<Action> back = new();
    public T Keep<T>(T item, Action<T> drop) { back.Push(() => drop(item)); return item; }
    /// <summary>Everything went well: whoever asked for these things now looks after them.</summary>
    public void Release() => back.Clear();
    public void Dispose() { while (back.TryPop(out var drop)) drop(); }
}
