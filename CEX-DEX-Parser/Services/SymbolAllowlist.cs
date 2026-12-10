using System.Collections.Frozen;

namespace CEX_DEX_Parser.Services;

public sealed class SymbolAllowlist
{
    private const int MaxLength = 32;
    private readonly FrozenDictionary<string, string> _known;

    public SymbolAllowlist(IEnumerable<string> symbols)
    {
        _known = symbols.ToFrozenDictionary(s => s, s => s, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Maps user input to the canonical tracked symbol, or returns false.</summary>
    public bool TryResolve(string? input, out string canonical)
    {
        canonical = "";
        if (string.IsNullOrWhiteSpace(input) || input.Length > MaxLength) return false;
        if (!_known.TryGetValue(input.Trim(), out var match)) return false;

        canonical = match;
        return true;
    }

    public IReadOnlyCollection<string> All => _known.Keys;
}