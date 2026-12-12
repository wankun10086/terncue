using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TernCue.Core;

public sealed class Cue(int id, string number, string timing, string source) : INotifyPropertyChanged
{
    public int Id { get; } = id;
    public string Number { get; } = number;
    public string Timing { get; } = timing;
    public string Source { get; } = source;
    private string translation = "";
    public string Translation
    {
        get => translation;
        set
        {
            if (translation == value) return;
            translation = value;
            PropertyChanged?.Invoke(this, new(nameof(Translation)));
        }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
}

public enum Problem
{
    Format, Encoding, Size, Source, Endpoint, Model, Key, Unauthorized, Quota, Network, Timeout, InvalidReply, Failure
}

public sealed class CueException(Problem problem, int cue = 0) : Exception(problem.ToString())
{
    public Problem Problem { get; } = problem;
    public int Cue { get; } = cue;
}

public static partial class Subtitles
{
    public const int MaxBytes = 8 * 1024 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    [GeneratedRegex(@"^[ \t]*[0-9]+[ \t]*$", RegexOptions.CultureInvariant)]
    private static partial Regex IndexPattern();

    [GeneratedRegex(@"^[ \t]*(?<begin>[0-9]{2,6}:[0-5][0-9]:[0-5][0-9],[0-9]{3})[ \t]+-->[ \t]+(?<end>[0-9]{2,6}:[0-5][0-9]:[0-5][0-9],[0-9]{3})(?:[ \t].*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex TimePattern();

    public static List<Cue> Read(string path)
    {
        if (!string.Equals(Path.GetExtension(path), ".srt", StringComparison.OrdinalIgnoreCase))
            throw new CueException(Problem.Format);
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxBytes) throw new CueException(Problem.Size);
        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return Decode(bytes);
    }

    public static List<Cue> Decode(ReadOnlySpan<byte> bytes)
    {
        try
        {
            if (bytes.StartsWith(Encoding.UTF8.Preamble)) bytes = bytes[Encoding.UTF8.Preamble.Length..];
            return Parse(Utf8.GetString(bytes));
        }
        catch (DecoderFallbackException) { throw new CueException(Problem.Encoding); }
    }

    // Use position as the wire ID. Padded or repeated SRT numbers remain unmodified.
    public static List<Cue> Parse(string srt)
    {
        if (srt.Contains('\0')) throw new CueException(Problem.Encoding);
        using var reader = new StringReader(srt);
        List<Cue> cues = [];
        while (reader.ReadLine() is { } number)
        {
            if (string.IsNullOrWhiteSpace(number)) continue;
            int id = cues.Count + 1;
            string timing = reader.ReadLine() ?? "";
            var match = TimePattern().Match(timing);
            if (!IndexPattern().IsMatch(number) || !match.Success ||
                Millis(match.Groups["begin"].Value) >= Millis(match.Groups["end"].Value))
                throw new CueException(Problem.Format, id);

            List<string> lines = [];
            while (reader.ReadLine() is { } text && !string.IsNullOrWhiteSpace(text))
            {
                if (TimePattern().IsMatch(text)) throw new CueException(Problem.Format, id);
                lines.Add(text);
            }
            if (lines.Count == 0) throw new CueException(Problem.Format, id);
            string source = string.Join("\r\n", lines);
            if (source.Length > 8000 || id > 50000) throw new CueException(Problem.Size, id);
            cues.Add(new(id, number, timing, source));
        }
        if (cues.Count == 0) throw new CueException(Problem.Format);
        return cues;
    }

    private static long Millis(string value)
    {
        var fields = value.Split(':', ',');
        long sum = long.Parse(fields[0], CultureInfo.InvariantCulture);
        return ((sum * 60 + int.Parse(fields[1], CultureInfo.InvariantCulture)) * 60 +
            int.Parse(fields[2], CultureInfo.InvariantCulture)) * 1000 +
            int.Parse(fields[3], CultureInfo.InvariantCulture);
    }

    public static bool ValidText(string text) => text.Length is > 0 and <= 32000 &&
        !text.Contains('\0') && text.ReplaceLineEndings("\n").Split('\n')
            .All(line => !string.IsNullOrWhiteSpace(line) && !TimePattern().IsMatch(line));

    public static string Render(IEnumerable<Cue> cues, bool bilingual)
    {
        var output = new StringBuilder();
        foreach (var cue in cues)
        {
            if (!ValidText(cue.Translation)) throw new CueException(Problem.InvalidReply, cue.Id);
            output.Append(cue.Number).Append("\r\n").Append(cue.Timing).Append("\r\n");
            if (bilingual) output.Append(cue.Source).Append("\r\n");
            output.Append(cue.Translation.ReplaceLineEndings("\r\n")).Append("\r\n\r\n");
        }
        if (output.Length == 0) throw new CueException(Problem.Format);
        return output.ToString();
    }

    public static void Save(string? source, string destination, IEnumerable<Cue> cues, bool bilingual)
    {
        string path = Path.GetFullPath(destination);
        if (!Path.GetExtension(path).Equals(".srt", StringComparison.OrdinalIgnoreCase))
            throw new CueException(Problem.Format);
        if (source != null && path.Equals(Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase))
            throw new CueException(Problem.Source);

        // On Windows this also locks the source against replacement via an alias/junction.
        using var guard = source != null && File.Exists(source) ? File.OpenRead(source) : null;
        string contents = Render(cues, bilingual);
        string temp = Path.Combine(Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.tmp");
        try
        {
            using (var writer = new StreamWriter(File.Open(temp, FileMode.CreateNew, FileAccess.Write), Utf8))
                writer.Write(contents);
            File.Move(temp, path, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public static List<Cue> Demo() =>
    [
        new(1, "1", "00:01:20,000 --> 00:01:23,000", "We left before sunrise.") { Translation = "我们在日出前出发。" },
        new(2, "2", "00:01:24,000 --> 00:01:27,000", "The last train crosses at dusk.") { Translation = "末班车在黄昏时驶过。" },
        new(3, "3", "00:01:28,000 --> 00:01:31,000", "Then the valley goes quiet.") { Translation = "然后山谷重归宁静。" }
    ];
}
