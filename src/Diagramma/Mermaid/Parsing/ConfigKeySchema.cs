using System.Collections.Frozen;

namespace Diagramma.Mermaid.Parsing;

/// <summary>What Mermaid 13's config schema says of one key (packages/core/src/config/keys.ts <c>KeyTree</c>).</summary>
internal enum ConfigKeyKind : byte {
    /// <summary>Not in the schema: <c>CONFIG_UNKNOWN_KEY</c>.</summary>
    Unknown,
    /// <summary>A known key whose value is not checked further.</summary>
    Leaf,
    /// <summary>A known object whose own keys are free, such as <c>themeVariables</c>.</summary>
    Open,
    /// <summary>Removed in v13: <c>CONFIG_REMOVED_KEY</c>.</summary>
    Removed,
    /// <summary>A known object whose keys are checked against a branch of their own.</summary>
    Branch,
}

/// <summary>
/// Mermaid 13's classification of the config keys diagram text sets: the key tree, the integrator-only keys and the removed
/// keys' notes, generated from Mermaid's sources into <c>ConfigKeySchema.Generated.cs</c>. Lookups allocate nothing.
/// </summary>
internal static partial class ConfigKeySchema {
    /// <summary>A key: its branch, its note or its <see cref="ValueRule"/> by <paramref name="Index"/>, and the value it has when nobody sets it, where Mermaid names one.</summary>
    internal readonly record struct Entry(string Key, ConfigKeyKind Kind, byte Index = 0, string? Default = null);
    /// <summary>What the value of a key may be. <paramref name="IsRead"/> is false for a key that Mermaid 13 knows and ignores.</summary>
    internal sealed record ValueRule(MermaidSettingType Type, string[] Choices, double Min = double.NegativeInfinity, double Max = double.PositiveInfinity, bool IsRead = true);
    internal readonly record struct RemovedNote(string Path, string Since, string? Reason, string? Replacement);

    private static readonly FrozenSet<string> s_secure;
    private static readonly FrozenDictionary<string, Entry>[] s_lookup;

    // A static constructor, so the generated tables in the other part are set first.
    static ConfigKeySchema() {
        s_secure = Tables.SecureKeys.ToFrozenSet(StringComparer.Ordinal);
        s_lookup = new FrozenDictionary<string, Entry>[Tables.Branches.Length];
        for (int i = 0; i < s_lookup.Length; i++)
            s_lookup[i] = Tables.Branches[i].ToFrozenDictionary(entry => entry.Key, StringComparer.Ordinal);
    }

    /// <summary>The top-level branch.</summary>
    internal const int Root = 0;

    /// <summary>The number of branches and of keys in the tree, and of integrator-only keys.</summary>
    internal static (int Branches, int Keys, int Secure, int Removed) Size {
        get {
            int keys = 0;
            foreach (Entry[] branch in Tables.Branches)
                keys += branch.Length;
            return (Tables.Branches.Length, keys, Tables.SecureKeys.Length, Tables.Notes.Length);
        }
    }

    /// <summary>The entries of branch <paramref name="branch"/>, in Mermaid's order.</summary>
    internal static ReadOnlySpan<Entry> Branch(int branch) => Tables.Branches[branch];

    /// <summary>The number of branches.</summary>
    internal static int BranchCount => Tables.Branches.Length;

    /// <summary>True for a top-level key only the integrator sets (resolve.ts <c>stripSecureKeys</c>).</summary>
    internal static bool IsSecure(string key) => s_secure.Contains(key);

    /// <summary>The entry of <paramref name="key"/> in <paramref name="branch"/>, or an <see cref="ConfigKeyKind.Unknown"/> one.</summary>
    internal static Entry Find(int branch, string key) => s_lookup[branch].TryGetValue(key, out Entry entry) ? entry : default;

    /// <summary>True when Mermaid's <paramref name="section"/> has <paramref name="key"/>: <c>zenuml</c>, for one, has no <c>theme</c>.</summary>
    internal static bool Knows(string section, string key) {
        Entry entry = Find(Root, section);
        return entry.Kind == ConfigKeyKind.Branch && Find(entry.Index, key).Kind != ConfigKeyKind.Unknown;
    }

    /// <summary>What the value of a <see cref="ConfigKeyKind.Leaf"/> may be.</summary>
    internal static ValueRule Rule(in Entry entry) => Tables.Values[entry.Index];

    /// <summary>The note of a removed key's entry.</summary>
    internal static ref readonly RemovedNote Note(in Entry entry) => ref Tables.Notes[entry.Index];
}
