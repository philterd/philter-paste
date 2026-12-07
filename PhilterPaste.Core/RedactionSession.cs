namespace PhilterPaste.Core;

/// <summary>
/// Placeholders for one session, kept in memory only. The same value always gets the same placeholder
/// (e.g. "Maria Alvarez" stays <c>[PERSON-1]</c>) until the session is cleared, so an LLM conversation
/// that spans several pastes refers to the same people consistently, and the AI's reply can be turned
/// back into the real names with <see cref="Restorer"/>.
/// </summary>
public sealed class RedactionSession
{
    private readonly object _lock = new();
    private readonly Dictionary<(RedactionKind Kind, string Value), string> _placeholders = new();
    private readonly Dictionary<string, string> _originals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<RedactionKind, int> _counters = new();
    private readonly HashSet<string> _kept = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeProvider _time;

    public RedactionSession(TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        LastUsed = _time.GetUtcNow();
    }

    /// <summary>Raised after the placeholders or kept values change.</summary>
    public event EventHandler? Changed;

    /// <summary>When a placeholder was last assigned or looked up.</summary>
    public DateTimeOffset LastUsed { get; private set; }

    /// <summary>How many distinct values have a placeholder.</summary>
    public int PlaceholderCount
    {
        get { lock (_lock) { return _placeholders.Count; } }
    }

    /// <summary>
    /// Starts a draft of placeholders on top of this session. A draft assigns new placeholders without
    /// saving them, so text that is still being typed doesn't use up numbers. <see cref="Commit"/> saves them.
    /// </summary>
    public PlaceholderDraft BeginDraft()
    {
        lock (_lock)
        {
            return new PlaceholderDraft(
                new Dictionary<(RedactionKind, string), string>(_placeholders),
                new Dictionary<RedactionKind, int>(_counters));
        }
    }

    /// <summary>The saved placeholder for <paramref name="value"/>, or null.</summary>
    public string? Lookup(RedactionKind kind, string value)
    {
        lock (_lock) { return _placeholders.GetValueOrDefault((kind, Normalize(value))); }
    }

    /// <summary>
    /// Saves the placeholders <paramref name="result"/> used, e.g. once its text is copied. A placeholder
    /// saved meanwhile under another number keeps that number; the result's text is not changed.
    /// </summary>
    public void Commit(RedactionResult result)
    {
        var added = false;
        lock (_lock)
        {
            LastUsed = _time.GetUtcNow();
            foreach (var r in result.Redactions)
            {
                var key = (r.Kind, Normalize(r.Original));
                if (_placeholders.ContainsKey(key))
                {
                    continue;
                }
                _placeholders[key] = r.Placeholder;
                _originals.TryAdd(r.Placeholder, r.Original);
                _counters[r.Kind] = Math.Max(_counters.GetValueOrDefault(r.Kind), NumberOf(r.Placeholder));
                added = true;
            }
        }

        if (added)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// The text a saved placeholder stands for, as it was first written, e.g. "Maria Alvarez" for
    /// <c>[PERSON-1]</c>. Case in <paramref name="placeholder"/> doesn't matter.
    /// </summary>
    public bool TryGetOriginal(string placeholder, out string original)
    {
        lock (_lock)
        {
            LastUsed = _time.GetUtcNow();
            return _originals.TryGetValue(placeholder, out original!);
        }
    }

    /// <summary>True if the user chose to keep <paramref name="value"/> unredacted this session.</summary>
    public bool IsKept(string value)
    {
        lock (_lock) { return _kept.Contains(Normalize(value)); }
    }

    /// <summary>Keeps <paramref name="value"/> unredacted for the rest of the session.</summary>
    public void Keep(string value)
    {
        lock (_lock) { _kept.Add(Normalize(value)); }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>How many values the user chose to keep unredacted.</summary>
    public int KeptCount
    {
        get { lock (_lock) { return _kept.Count; } }
    }

    /// <summary>Redacts the values the user kept again.</summary>
    public void ClearKept()
    {
        lock (_lock) { _kept.Clear(); }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Forgets every placeholder and kept value. Numbering starts again at 1.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _placeholders.Clear();
            _originals.Clear();
            _counters.Clear();
            _kept.Clear();
            LastUsed = _time.GetUtcNow();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Clears the session if it has not been used for <paramref name="idle"/>. Returns true if cleared.</summary>
    public bool ClearIfIdle(TimeSpan idle)
    {
        lock (_lock)
        {
            if (_placeholders.Count == 0 && _kept.Count == 0)
            {
                return false;
            }
            if (_time.GetUtcNow() - LastUsed < idle)
            {
                return false;
            }
        }
        Clear();
        return true;
    }

    // Case and runs of whitespace don't make a different person: "Maria  Alvarez" is "maria alvarez".
    internal static string Normalize(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    private static int NumberOf(string placeholder)
    {
        var dash = placeholder.LastIndexOf('-');
        return dash >= 0 && int.TryParse(placeholder.AsSpan(dash + 1, placeholder.Length - dash - 2), out var n) ? n : 0;
    }
}

/// <summary>Placeholders assigned on top of a <see cref="RedactionSession"/> without saving them.</summary>
public sealed class PlaceholderDraft
{
    private readonly Dictionary<(RedactionKind, string), string> _placeholders;
    private readonly Dictionary<RedactionKind, int> _counters;

    internal PlaceholderDraft(Dictionary<(RedactionKind, string), string> placeholders, Dictionary<RedactionKind, int> counters)
    {
        _placeholders = placeholders;
        _counters = counters;
    }

    /// <summary>The placeholder for <paramref name="value"/>: the session's, else the next for its kind.</summary>
    public string PlaceholderFor(RedactionKind kind, string value)
    {
        var key = (kind, RedactionSession.Normalize(value));
        if (!_placeholders.TryGetValue(key, out var placeholder))
        {
            var next = _counters.GetValueOrDefault(kind) + 1;
            _counters[kind] = next;
            placeholder = $"[{kind.PlaceholderLabel()}-{next}]";
            _placeholders[key] = placeholder;
        }
        return placeholder;
    }
}
