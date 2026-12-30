namespace EarthExpeditions;

/// <summary>One piece of work at a time, aside. What was asked for before a jump is thrown away when it comes: only the newest demand is ever shown.</summary>
internal sealed class Latest<TAsk, TMade> where TAsk : struct
{
    private Task<TMade>? work; private int now, started; private TAsk asked;
    public bool Busy => work is not null;
    /// <summary>The demand changed at a stroke, not little by little: what is under way no longer counts.</summary>
    public void Jump() => now++;
    public void Ask(TAsk ask, Func<TAsk, TMade> make) { if (work is not null) throw new InvalidOperationException("one at a time"); (asked, started) = (ask, now); work = Task.Run(() => make(ask)); }
    /// <summary>True once, when the work asked for is there and still wanted. A failure is told once too, and only if it was still wanted.</summary>
    public bool Take(out TAsk ask, out TMade? made, out Exception? failure)
    {
        ask = asked; made = default; failure = null; if (work is not { IsCompleted: true } w) return false; work = null; if (w.IsFaulted) failure = w.Exception!.InnerException; else made = w.Result; if (started == now) return true; (made as IDisposable)?.Dispose(); (made, failure) = (default, null); return false;
    }
    public void Wait() { try { work?.Wait(); } catch (AggregateException) { } }
}
