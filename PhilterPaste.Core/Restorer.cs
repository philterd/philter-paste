using System.Text;
using System.Text.RegularExpressions;

namespace PhilterPaste.Core;

/// <summary>One placeholder put back as the text it stood for.</summary>
/// <param name="OutputStart">Where <paramref name="Original"/> starts in the restored text.</param>
public sealed record Restoration(RedactionKind Kind, string Placeholder, string Original, int SourceStart, int OutputStart)
{
    public int OutputEnd => OutputStart + Original.Length;
}

/// <summary>The result of restoring a piece of text, such as an AI's reply.</summary>
/// <param name="Unknown">Placeholders that look like this app's but aren't in the session, left as they are.</param>
public sealed record RestoreResult(string Input, string Text, IReadOnlyList<Restoration> Restorations, IReadOnlyList<string> Unknown)
{
    public static RestoreResult Empty { get; } = new(string.Empty, string.Empty, [], []);

    /// <summary>How many placeholders of each kind were restored, in Settings order.</summary>
    public IReadOnlyList<(RedactionKind Kind, int Count)> CountsByKind =>
        Restorations.GroupBy(r => r.Kind)
            .OrderBy(g => g.Key)
            .Select(g => (g.Key, g.Count()))
            .ToList();
}

/// <summary>Puts the session's original text back in place of its placeholders.</summary>
public static class Restorer
{
    private static readonly Dictionary<string, RedactionKind> KindsByLabel =
        RedactionKindInfo.All.ToDictionary(k => k.PlaceholderLabel(), StringComparer.OrdinalIgnoreCase);

    // An AI may change the case of a placeholder ("[Person-1]"), so match any case.
    private static readonly Regex Placeholder = new(
        @"\[(" + string.Join('|', KindsByLabel.Keys) + @")-(\d+)\]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Replaces each placeholder in <paramref name="input"/> that <paramref name="session"/> knows with its
    /// original text. Placeholders the session doesn't know stay as they are and are listed in the result.
    /// </summary>
    public static RestoreResult Restore(string input, RedactionSession session)
    {
        if (string.IsNullOrEmpty(input))
        {
            return RestoreResult.Empty;
        }

        var output = new StringBuilder(input.Length);
        var restorations = new List<Restoration>();
        var unknown = new List<string>();
        var cursor = 0;

        foreach (Match match in Placeholder.Matches(input))
        {
            if (!session.TryGetOriginal(match.Value, out var original))
            {
                if (!unknown.Contains(match.Value, StringComparer.OrdinalIgnoreCase))
                {
                    unknown.Add(match.Value);
                }
                continue;
            }

            output.Append(input, cursor, match.Index - cursor);
            restorations.Add(new Restoration(KindsByLabel[match.Groups[1].Value], match.Value, original, match.Index, output.Length));
            output.Append(original);
            cursor = match.Index + match.Length;
        }

        output.Append(input, cursor, input.Length - cursor);
        return new RestoreResult(input, output.ToString(), restorations, unknown);
    }
}
