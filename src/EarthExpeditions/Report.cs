namespace EarthExpeditions;

/// <summary>RED: played, and wrong. HOLD: measured or known, and waiting for a decision. NOT_RUN: not played, whatever the reason. Only a check that was played and held is a PASS.</summary>
internal enum Outcome { PASS, RED, HOLD, NOT_RUN }

/// <param name="Seen">What was measured, or why it was not. The text never changes from one run to the next, so the id made from it does not either.</param>
internal sealed record Check(int Gate, string Id, string Text, Outcome Outcome, string? Seen);

/// <summary>What was checked, for the app's own --check and for tools/qa alike.</summary>
internal sealed class Report
{
    public static readonly string[] Gates = ["provenance", "visit", "images", "time, memory and graphics card", "clean install"];
    private readonly List<Check> all = []; private readonly HashSet<string> ids = []; private int gate; private string part = "";
    public IReadOnlyList<Check> All => all;
    public int Count(Outcome o, int? of = null) => all.Count(c => c.Outcome == o && (of is null || c.Gate == of));

    /// <summary>A part that stops halfway is red, never silent.</summary>
    public void Part(int gate, string name, Action act) { (this.gate, part) = (gate, name); try { act(); } catch (Exception e) when (e is not OutOfMemoryException) { Add(Outcome.RED, "played to its end", $"{e.GetType().Name}: {e.Message}"); } }

    public void Say(bool ok, string text, string? seen = null) => Add(ok ? Outcome.PASS : Outcome.RED, text, seen);
    public void Hold(string text, string why) => Add(Outcome.HOLD, text, why);
    public void NotRun(string text, string why) => Add(Outcome.NOT_RUN, text, why);
    public void Refused(Action act, string what)
    {
        try { act(); Say(false, $"refused: {what}", "it was taken"); }
        catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException) { Say(true, $"refused: {what}", e.Message.Length > 90 ? e.Message[..90] + "…" : e.Message); }
        catch (Exception e) when (e is not OutOfMemoryException) { Say(false, $"refused: {what}", $"it stopped with {e.GetType().Name} instead"); }
    }

    private void Add(Outcome outcome, string text, string? seen)
    {
        var words = new string([.. text.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-')]); var id = $"{part}.{string.Join('-', words.Split('-', StringSplitOptions.RemoveEmptyEntries))}"; var own = id; for (int i = 2; !ids.Add(own); i++) own = $"{id}-{i}";
        // a receipt is passed on: it says nothing of whose machine this is
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); if (home.Length > 1) seen = seen?.Replace(home, "~", StringComparison.Ordinal); all.Add(new(gate, own, text, outcome, seen));
    }

    public static string Line(Check c) => $"{c.Outcome,-7} {c.Id.Split('.')[0]}: {c.Text}{(c.Seen is null ? "" : $" ({c.Seen})")}";
    public string Counts(int? of = null) => string.Join(", ", Enum.GetValues<Outcome>().Select(o => $"{Count(o, of)} {o}"));
}
