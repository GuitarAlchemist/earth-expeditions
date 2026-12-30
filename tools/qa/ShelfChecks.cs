using System.Security.Cryptography;
using System.Text;
using AssetPacks;

namespace EarthExpeditions.Qa;

/// <summary>Bringing a place in with no network, on small files made up here: every cut, every refusal, and the way back.</summary>
internal static class ShelfChecks
{
    private sealed class Cut : Exception;

    public static void Run(Report r)
    {
        var room = Directory.CreateTempSubdirectory("earth-shelf-");
        try
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); using var stranger = ECDsa.Create(ECCurve.NamedCurves.nistP256); string Public(ECDsa k) => Convert.ToBase64String(k.ExportSubjectPublicKeyInfo()); string At(params string[] n) => Path.Combine([room.FullName, .. n]);
            // release 1 holds a light place and a whole one that share a file; release 2 is another whole one
            var random = new Random(7); byte[] Bytes(int n) { var b = new byte[n]; random.NextBytes(b); return b; } void Put(string release, string group, string file, byte[] b) { Directory.CreateDirectory(At("from-" + release, group)); File.WriteAllBytes(At("from-" + release, group, file), b); }
            var relief = Bytes(90_000); foreach (var g in new[] { Shelf.Light, Shelf.Whole }) { Put("1", g, "relief", relief); Put("1", g, "edition", Encoding.ASCII.GetBytes("1" + g)); } Put("1", Shelf.Whole, "grain", Bytes(200_000)); Put("2", Shelf.Whole, "relief", relief); Put("2", Shelf.Whole, "grain", Bytes(150_000)); Put("2", Shelf.Whole, "edition", "2gavarnie"u8.ToArray());
            var one = PackWriter.Write(At("from-1"), At("all-1"), "1", 3, key, []); PackWriter.Write(At("from-2"), At("all-2"), "2", 3, key, []);
            // the app comes with the light place; the rest is one more pack, brought by hand
            void Copy(string from, string to, Func<string, bool> which) { Directory.CreateDirectory(At(to)); foreach (var f in Directory.GetFiles(At(from))) if (which(Path.GetFileName(f))) File.Copy(f, Path.Combine(At(to), Path.GetFileName(f)), true); } bool Extra(string f) => f.StartsWith(Shelf.Whole + "-", StringComparison.Ordinal) && !f.StartsWith(Shelf.Light, StringComparison.Ordinal); Copy("all-1", "app", f => !Extra(f)); Copy("all-1", "extra", f => Extra(f) || f.StartsWith("manifest", StringComparison.Ordinal));
            string Edition(string folder) => File.ReadAllText(Path.Combine(folder, "edition")); var sums = new Dictionary<string, string>(); string Sum(string folder) => string.Join(' ', Directory.GetFiles(folder).Order(StringComparer.Ordinal).Select(f => Path.GetFileName(f) + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))));
            foreach (var (rel, g) in new[] { ("1", Shelf.Light), ("1", Shelf.Whole), ("2", Shelf.Whole) }) sums[rel + g] = Sum(At("from-" + rel, g)); void Sound(string folder) { if (!Directory.Exists(folder) || !File.Exists(Path.Combine(folder, "edition")) || !sums.TryGetValue(Edition(folder), out var want) || Sum(folder) != want) throw new InvalidDataException("not the place it says"); }
            PackFolders App() => new(At("app")); PackFolders More() => new(At("extra"), At("app")); PackFolders Next() => new(At("all-2")); Shelf On(string root, Action<string>? step = null) => new(At(root), Sound) { Step = step }; string? Seen(string root) => On(root).Open() is { } o ? Edition(o.Folder) : null;

            var s = On("a"); r.Say(s.Read() is null && s.Open() is null, "with nothing kept, the shelf says so"); s.Import(App(), Public(key)); r.Say(Seen("a") == "1" + Shelf.Light, "the light place that came with the app is laid out with no network");
            var m = new PackFolder(At("extra")).Manifest(); var whole = one.Find(Shelf.Whole)!; var cost = s.Cost(one, Shelf.Id(m), whole, App()); long extra = new FileInfo(Directory.GetFiles(At("extra")).Single(f => Extra(Path.GetFileName(f)))).Length, light = s.Used();
            s.Import(More(), Public(key)); r.Say(Seen("a") == "1" + Shelf.Whole && s.Read()!.Before!.Group == Shelf.Light, "the whole place comes from one more pack, the rest from the app"); r.Say(cost.Download == extra && cost.Installed == one.BytesOf(whole) && cost.Peak == light + cost.Installed && Math.Abs(s.Used() - cost.After) < 16_384, "the sizes told beforehand are those found afterwards, but for a few notes", $"{cost.Download} to bring, {cost.Installed} laid out, {cost.After} kept");
            r.Say(!s.Import(More(), Public(key)), "brought again, nothing changes"); r.Say(s.Cost(one, Shelf.Id(m), whole, App()).Download == 0, "what is already in place is not asked for again"); s.Back(); bool there = Seen("a") == "1" + Shelf.Light; s.Back(); r.Say(there && Seen("a") == "1" + Shelf.Whole, "one can go back to the place before, and forth again");
            s.Import(Next(), Public(key)); r.Say(Seen("a") == "2" + Shelf.Whole && Directory.GetDirectories(At("a", "releases")).Length == 2, "an update keeps the release before"); var now = s.Folder(s.Read()!.Now); File.WriteAllText(Path.Combine(now, "relief"), "damaged"); var open = On("a").Open()!.Value; r.Say(Edition(open.Folder) == "1" + Shelf.Whole && open.Told is not null, "when the newest is damaged, the one before is shown, and it is said"); s.Import(Next(), Public(key)); r.Say(Seen("a") == "2" + Shelf.Whole && On("a").Open()!.Value.Told is null, "bringing it again mends it");

            long before = s.Used(); s.Forget(); r.Say(s.Read()!.Before is null && s.Used() < before && Seen("a") == "2" + Shelf.Whole, "the room of the place before can be given back"); var same = On("same"); same.Import(App(), Public(key)); same.Import(More(), Public(key)); same.Forget(); r.Say(Seen("same") == "1" + Shelf.Whole && Math.Abs(same.Used() - one.BytesOf(whole)) < 16_384, "also when both places are of one release");

            // cut after every single step, for the first change and for an update, then done again
            foreach (var (what, source, from, to) in new[] { ("the whole place over the light one", (Func<PackFolders>)More, "1" + Shelf.Light, "1" + Shelf.Whole), ("an update", Next, "1" + Shelf.Light, "2" + Shelf.Whole) })
            {
                int cuts = 0; bool good = true, after = true; string? where = null; for (int k = 1; ; k++)
                {
                    string root = $"cut-{to}-{k}"; On(root).Import(App(), Public(key)); int left = k; string at = ""; bool done = false; try { On(root, step => { at = step; if (--left == 0) throw new Cut(); }).Import(source(), Public(key)); done = true; } catch (Exception e) when (e is Cut || (e as AggregateException)?.InnerException is Cut) { cuts++; }
                    if (done) { Directory.Delete(At(root), true); break; } var shown = Seen(root); if (shown != (at is "shown" or "given back" ? to : from)) { good = false; where ??= at; } On(root).Import(source(), Public(key)); after &= Seen(root) == to; Directory.Delete(At(root), true);
                }
                r.Say(good && cuts > 5, $"{what}, cut at any step: a whole place is always shown", where is null ? $"{cuts} cuts" : $"wrong after \"{where}\""); r.Say(after, $"{what}, cut at any step: doing it again finishes");
            }

            On("b").Import(App(), Public(key)); void Bad(string what, Action act) { r.Refused(act, what); r.Say(Seen("b") == "1" + Shelf.Light, $"the place shown is untouched after {what}"); }
            Bad("a place signed by another key", () => On("b").Import(More(), Public(stranger))); Bad("a folder where the extra pack is missing and nothing else is", () => { Directory.CreateDirectory(At("empty")); foreach (var f in Directory.GetFiles(At("all-2"), "manifest*")) File.Copy(f, Path.Combine(At("empty"), Path.GetFileName(f))); On("b").Import(new(At("empty")), Public(key)); });
            Copy("extra", "spoiled", _ => true); var pack = Directory.GetFiles(At("spoiled"), "*.pack")[0]; var bytes = File.ReadAllBytes(pack); bytes[^20] ^= 1; File.WriteAllBytes(pack, bytes); Bad("a pack changed by one bit", () => On("b").Import(new(At("spoiled"), At("app")), Public(key))); Bad("a place the app itself would refuse", () => new Shelf(At("b"), f => { if (Edition(f) != "1" + Shelf.Light) throw new InvalidDataException("not a place this version shows"); }).Import(More(), Public(key)));
            var note = At("b", "shown.json"); var kept = File.ReadAllText(note); bool none = true; foreach (var text in new[] { "", "{", "null", kept.Replace("gavarnie-depart", "../../x"), kept.Replace("\"Format\":1", "\"Format\":2"), kept.Replace("}", ",\"Extra\":1}"), new string(' ', 5000) }) { File.WriteAllText(note, text); none &= On("b").Read() is null; } File.WriteAllText(note, kept); r.Say(none && Seen("b") == "1" + Shelf.Light, "a note of what is shown that is not one of ours is not followed");
        }
        finally { room.Delete(true); }
    }
}
