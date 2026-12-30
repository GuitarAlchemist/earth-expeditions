namespace EarthExpeditions;

/// <summary>French or English: what was asked for, else what the visitor chose last, else the computer's language. Two letters in a file, and nothing depends on it.</summary>
internal static class Language
{
    private static string Kept => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthExpeditions", "language.txt");

    public static bool Now(string? asked, bool kept)
    {
        string? last = null; try { if (kept && new FileInfo(Kept) is { Exists: true, Length: <= 8 }) last = File.ReadAllText(Kept).Trim() is "fr" or "en" ? File.ReadAllText(Kept).Trim() : null; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return Texts.Chosen(asked, last, System());
    }

    public static void Keep(bool french) { try { Directory.CreateDirectory(Path.GetDirectoryName(Kept)!); File.WriteAllText(Kept, french ? "fr" : "en"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } } // next time the computer's language is used

    private static string? System() => OperatingSystem.IsWindows() ? Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\International", "LocaleName", null) as string : new[] { "LC_ALL", "LC_MESSAGES", "LANG" }.Select(Environment.GetEnvironmentVariable).FirstOrDefault(v => !string.IsNullOrEmpty(v));
}
