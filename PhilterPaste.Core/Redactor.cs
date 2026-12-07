using System.Text;
using System.Text.RegularExpressions;
using Phileas.Services;

namespace PhilterPaste.Core;

/// <summary>One redaction in the redacted text.</summary>
/// <param name="Kind">What kind of information was redacted.</param>
/// <param name="Original">The text that was removed.</param>
/// <param name="Placeholder">The text put in its place, e.g. <c>[PERSON-1]</c>.</param>
/// <param name="SourceStart">Where <paramref name="Original"/> starts in the input.</param>
/// <param name="OutputStart">Where <paramref name="Placeholder"/> starts in the redacted text.</param>
public sealed record Redaction(RedactionKind Kind, string Original, string Placeholder, int SourceStart, int OutputStart)
{
    public int SourceEnd => SourceStart + Original.Length;
    public int OutputEnd => OutputStart + Placeholder.Length;
}

/// <summary>The result of redacting a piece of text.</summary>
public sealed record RedactionResult(string Input, string Text, IReadOnlyList<Redaction> Redactions)
{
    public static RedactionResult Empty { get; } = new(string.Empty, string.Empty, []);

    /// <summary>How many redactions of each kind, in Settings order, skipping kinds with none.</summary>
    public IReadOnlyList<(RedactionKind Kind, int Count)> CountsByKind =>
        Redactions.GroupBy(r => r.Kind)
            .OrderBy(g => g.Key)
            .Select(g => (g.Key, g.Count()))
            .ToList();

    /// <summary>A summary such as "2 names, 1 phone number, 1 email address".</summary>
    public string Summary => string.Join(", ", CountsByKind.Select(c => c.Kind.CountText(c.Count)));

    /// <summary>The redaction whose placeholder covers <paramref name="outputIndex"/>, or null.</summary>
    public Redaction? At(int outputIndex) =>
        Redactions.FirstOrDefault(r => outputIndex >= r.OutputStart && outputIndex < r.OutputEnd);
}

/// <summary>Redacts text with Phileas and replaces what it finds with session placeholders.</summary>
public sealed class Redactor
{
    /// <summary>Matches a placeholder this app writes, such as <c>[PERSON-1]</c>.</summary>
    public static readonly Regex PlaceholderPattern = new(
        @"\[(?:" + string.Join('|', RedactionKindInfo.All.Select(k => k.PlaceholderLabel()).Distinct()) + @")-\d+\]",
        RegexOptions.Compiled);

    private readonly FilterService _filterService = new();
    private readonly object _filterLock = new();
    private readonly string? _nameModelDirectory;

    public Redactor(string? nameModelDirectory = null)
    {
        _nameModelDirectory = nameModelDirectory ?? NameModel.DefaultDirectory;
    }

    /// <summary>True if names can be detected, i.e. the on-device model is present.</summary>
    public bool CanDetectNames => NameModel.HasModelFiles(_nameModelDirectory);

    /// <summary>
    /// Loads the name model and the pattern filters for <paramref name="kinds"/> by redacting a sample, so
    /// the user's first redaction doesn't wait for them (the model alone takes seconds to load). Nothing is
    /// saved to any session. Blocks while it runs: call it off the UI thread. A redaction started meanwhile
    /// waits for it instead of loading the model a second time.
    /// </summary>
    public void WarmUp(IEnumerable<RedactionKind> kinds)
    {
        Redact("Maria Alvarez called 412-683-2291 on 3/14/2025 from maria@example.com.", kinds, new RedactionSession());
    }

    /// <summary>
    /// Redacts <paramref name="input"/> for <paramref name="kinds"/>. Values the session keeps are left as
    /// they are. New placeholders are a draft: call <see cref="RedactionSession.Commit"/> when the text is used. This is CPU bound (the name model especially): call it off the UI thread.
    /// </summary>
    public RedactionResult Redact(string input, IEnumerable<RedactionKind> kinds, RedactionSession session)
    {
        if (string.IsNullOrEmpty(input))
        {
            return RedactionResult.Empty;
        }

        var kindSet = kinds.ToHashSet();
        if (kindSet.Count == 0)
        {
            return new RedactionResult(input, input, []);
        }

        var policy = PolicyFactory.Create(kindSet, _nameModelDirectory);
        // One at a time: the warm-up, the hotkey and the window can all redact at once, and a second call
        // while the model is still loading should wait for it, not load it again. Calls take milliseconds.
        var result = OneAtATime(() => _filterService.Filter(policy, "philter-paste", 0, input));

        // Keep spans we asked for, in order, and never two that overlap: the longer one wins a tie on start.
        var spans = result.Spans
            .Where(s => !s.Ignored && s.CharacterEnd > s.CharacterStart && s.CharacterEnd <= input.Length)
            .Select(s => (Span: s, Kind: PolicyFactory.KindOf(s)))
            .Where(x => x.Kind is { } k && kindSet.Contains(k))
            .OrderBy(x => x.Span.CharacterStart)
            .ThenByDescending(x => x.Span.CharacterEnd)
            .ToList();

        // Text redacted before (e.g. the hotkey pressed twice) already holds placeholders: leave them be.
        var placeholders = PlaceholderPattern.Matches(input).Select(m => (Start: m.Index, End: m.Index + m.Length)).ToList();

        var draft = session.BeginDraft();
        var output = new StringBuilder(input.Length);
        var redactions = new List<Redaction>();
        var cursor = 0;

        foreach (var (span, kind) in spans)
        {
            if (span.CharacterStart < cursor)
            {
                continue;
            }
            if (placeholders.Any(p => span.CharacterStart < p.End && p.Start < span.CharacterEnd))
            {
                continue;
            }

            var original = input[span.CharacterStart..span.CharacterEnd];
            if (string.IsNullOrWhiteSpace(original) || session.IsKept(original))
            {
                continue;
            }

            output.Append(input, cursor, span.CharacterStart - cursor);
            var placeholder = draft.PlaceholderFor(kind!.Value, original);
            redactions.Add(new Redaction(kind.Value, original, placeholder, span.CharacterStart, output.Length));
            output.Append(placeholder);
            cursor = span.CharacterEnd;
        }

        output.Append(input, cursor, input.Length - cursor);
        return new RedactionResult(input, output.ToString(), redactions);
    }

    private T OneAtATime<T>(Func<T> filter)
    {
        lock (_filterLock)
        {
            return filter();
        }
    }
}
