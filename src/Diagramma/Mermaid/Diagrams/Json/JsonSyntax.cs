using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Json;

#pragma warning disable CA1720 // JSON's standard value-kind names match its specification.
/// <summary>The kind of a structured JSON or YAML value, independent of its written spelling.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum JsonDatumKind : byte {
    /// <summary>An object with ordered members.</summary>
    Object,
    /// <summary>An ordered array.</summary>
    Array,
    /// <summary>A quoted string.</summary>
    String,
    /// <summary>A data number; its authored spelling is retained.</summary>
    Number,
    /// <summary>A boolean.</summary>
    Boolean,
    /// <summary>The null value.</summary>
    Null,
    /// <summary>A YAML reference to an earlier anchored value; it has no structural children.</summary>
    Alias,
}
#pragma warning restore CA1720

/// <summary>A statement outside the JSON document.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum JsonStatementKind : byte {
    /// <summary>A layout direction.</summary>
    Direction,
    /// <summary>A named style definition.</summary>
    ClassDefinition,
    /// <summary>A path-to-class assignment.</summary>
    ClassAssignment,
    /// <summary>A direct path style.</summary>
    Style,
    /// <summary>A path view declaration.</summary>
    View,
}

internal struct JsonDiagramData {
    public int Root;
    public DiagramDirection Direction;
}

internal struct JsonDatumData {
    public JsonDatumKind Kind;
    public bool Boolean;
    public DataEncoding Encoding;
    public int Extension;
}

internal enum YamlChomp : byte { Clip, Strip, Keep }

internal struct YamlValueData {
    public SourceSpan Name, Content;
    public int Target, Indent;
    public YamlChomp Chomp;
    public bool EmptyBlock;
}

internal struct YamlAnchorData {
    public SourceSpan Name;
    public uint Hash;
    public int Target, Next;
}

internal struct YamlAnchorBucket {
    public int Head;
}

internal struct JsonMemberData {
    public SourceSpan Key;
    public DataEncoding Encoding;
    public uint Hash;
    public int Owner, NextKey;
    public int KeyRoot;
}

internal struct JsonKeyBucket {
    public int Head;
}

internal struct JsonStatementData {
    public JsonStatementKind Kind;
    public SourceSpan Arguments;
    public SourceSpan Path;
    public SourceSpan Body;
    public bool Collapsed;
}

/// <summary>A JSON or YAML data diagram. Values and statements retain their source ranges.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct JsonDiagram : ISyntaxNode<JsonDiagram> {
    internal JsonDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The effective authored direction, left to right when omitted.</summary>
    public DiagramDirection Direction => Node.Data<JsonDiagramData>().Direction;
    /// <summary>Gets the document's single root value, when one was parsed.</summary>
    public bool TryGetRoot(out JsonDatum value) {
        int root = Node.Data<JsonDiagramData>().Root;
        value = root < 0 ? default : new(new SyntaxNode(Node.Document, root));
        return root >= 0;
    }
    /// <summary>Statements outside the data document.</summary>
    public SyntaxChildren<JsonStatement> Statements => Node.Children<JsonStatement>();
    static bool ISyntaxNode<JsonDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.JsonDiagram;
    static JsonDiagram ISyntaxNode<JsonDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>An object, array, scalar or YAML reference. Object members and array items are distinct ordered children.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct JsonDatum : ISyntaxNode<JsonDatum> {
    internal JsonDatum(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The typed value kind.</summary>
    public JsonDatumKind Kind => Node.Data<JsonDatumData>().Kind;
    /// <summary>The complete authored value, including any string quotes and collection delimiters.</summary>
    public ReadOnlySpan<char> RawText => Node.Text;
    /// <summary>Object members, including duplicate keys in source order.</summary>
    public SyntaxChildren<JsonMember> Members => Node.Children<JsonMember>();
    /// <summary>Array items in source order.</summary>
    public SyntaxChildren<JsonDatum> Items => Node.Children<JsonDatum>();
    /// <summary>Decodes a string on request. Throws for other kinds; parsing does not allocate decoded strings.</summary>
    public string GetString() {
        if (Kind != JsonDatumKind.String)
            throw new InvalidOperationException("Value is not a data string.");
        return IsBlockString ? YamlBlockText.Decode(Node.Document.SourceMemory, Extension, Node.Data<JsonDatumData>().Encoding == DataEncoding.Folded)
            : DataText.Decode(Node.Document.SourceMemory.Slice(Node.Span.Start, Node.Span.Length), Node.Data<JsonDatumData>().Encoding);
    }
    internal bool IsBlockString => Node.Data<JsonDatumData>().Encoding is DataEncoding.Literal or DataEncoding.Folded;
    /// <summary>A literal block (<c>|</c>, <c>|-</c>, <c>|+</c>) keeps its line breaks when drawn; a folded one is one line (diagram-json model.ts <c>multiline</c>).</summary>
    internal bool IsLiteralBlock => Node.Data<JsonDatumData>().Encoding == DataEncoding.Literal;
    internal ref YamlValueData Extension => ref Node.Document.Table<YamlValueData>().Items[Node.Data<JsonDatumData>().Extension - 1];
    internal int StringLength => IsBlockString ? YamlBlockText.Length(Node.Document.SourceText, Extension, Node.Data<JsonDatumData>().Encoding == DataEncoding.Folded)
        : DataText.Length(RawText, Node.Data<JsonDatumData>().Encoding);
    /// <summary>The source-backed YAML anchor or alias name, without its indicator; empty otherwise.</summary>
    public ReadOnlySpan<char> ReferenceName => Node.Data<JsonDatumData>().Extension == 0 ? [] : Node.Document.Text(Extension.Name);
    /// <summary>Where <see cref="ReferenceName"/> is written in the source; empty for ordinary values.</summary>
    public SourceSpan ReferenceNameSpan => Node.Data<JsonDatumData>().Extension == 0 ? default : Extension.Name;
    /// <summary>True for a value with an anchor and for an alias.</summary>
    public bool HasReferenceName => !ReferenceNameSpan.IsEmpty;
    /// <summary>Gets the referenced value without expanding it, including self and backward references.</summary>
    public bool TryGetAliasTarget(out JsonDatum target) {
        target = Kind == JsonDatumKind.Alias ? new(new SyntaxNode(Node.Document, Extension.Target)) : default;
        return Kind == JsonDatumKind.Alias;
    }
    /// <summary>Returns a boolean. Throws for other kinds.</summary>
    public bool GetBoolean() => Kind == JsonDatumKind.Boolean ? Node.Data<JsonDatumData>().Boolean
        : throw new InvalidOperationException("Value is not a JSON boolean.");
    static bool ISyntaxNode<JsonDatum>.Accepts(SyntaxKind kind) => kind == SyntaxKind.JsonDatum;
    static JsonDatum ISyntaxNode<JsonDatum>.Create(SyntaxNode node) => new(node);
}

/// <summary>An ordered object member. Its identity is its syntax row, not its possibly repeated key.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct JsonMember : ISyntaxNode<JsonMember> {
    internal JsonMember(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The complete key token, including quotes when authored.</summary>
    public SourceSpan RawKeySpan => Node.Data<JsonMemberData>().Key;
    /// <summary>The text of <see cref="RawKeySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> RawKey => Node.Document.Text(RawKeySpan);
    /// <summary>The key's raw contents, without any surrounding quotes.</summary>
    public SourceSpan KeySpan => Node.Data<JsonMemberData>().KeyRoot > 0 || Encoding is DataEncoding.Plain or DataEncoding.YamlPlain || Encoding >= DataEncoding.KeyNull ? RawKeySpan : new(RawKeySpan.Start + 1, RawKeySpan.Length - 2);
    /// <summary>The undecoded authored key.</summary>
    public ReadOnlySpan<char> Key => Node.Document.Text(KeySpan);
    /// <summary>Decodes the key only when requested.</summary>
    public string GetKeyText() => Node.Data<JsonMemberData>().KeyRoot > 0 ? YamlKeyReader.Decode(Node.Document, Node.Data<JsonMemberData>())
        : DataText.Decode(Node.Document.SourceMemory.Slice(RawKeySpan.Start, RawKeySpan.Length), Encoding);
    internal DataEncoding Encoding => Node.Data<JsonMemberData>().Encoding;
    internal int KeyLength => Node.Data<JsonMemberData>().KeyRoot > 0 ? YamlKeyReader.Length(Node.Document, Node.Data<JsonMemberData>())
        : DataText.Length(Node.Document.Text(RawKeySpan), Encoding);
    /// <summary>Gets the authored structured or reference key, when its coercion needs a value tree.</summary>
    public bool TryGetKeyValue(out JsonDatum value) {
        int root = Node.Data<JsonMemberData>().KeyRoot;
        value = root == 0 ? default : new(new SyntaxNode(Node.Document, root - 1));
        return root > 0;
    }
    internal bool KeyEquals(ReadOnlySpan<char> text, DataEncoding encoding) => Node.Data<JsonMemberData>().KeyRoot > 0
        ? YamlKeyReader.Matches(Node.Document, Node.Data<JsonMemberData>(), text, encoding)
        : DataText.Equal(Node.Document.Text(RawKeySpan), Encoding, text, encoding);
    /// <summary>Gets the member value, absent if parsing stopped before it.</summary>
    public bool TryGetValue(out JsonDatum value) {
        foreach (JsonDatum child in Node.Children<JsonDatum>()) {
            value = child;
            return true;
        }
        value = default;
        return false;
    }
    static bool ISyntaxNode<JsonMember>.Accepts(SyntaxKind kind) => kind == SyntaxKind.JsonMember;
    static JsonMember ISyntaxNode<JsonMember>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// A member's key that is no plain text: a YAML list, map, alias or anchored value written as the key, which <see cref="JsonMember.GetKeyText"/>
/// gives as text. Child: its value.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct JsonKey : ISyntaxNode<JsonKey> {
    internal JsonKey(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The value written as the key, as <see cref="JsonMember.TryGetKeyValue"/> gives it.</summary>
    public JsonDatum Value => new(new SyntaxNode(Node.Document, Node.Row.FirstChild));
    static bool ISyntaxNode<JsonKey>.Accepts(SyntaxKind kind) => kind == SyntaxKind.JsonKey;
    static JsonKey ISyntaxNode<JsonKey>.Create(SyntaxNode node) => new(node);
}

/// <summary>An authored direction, style, class or view statement outside the value.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct JsonStatement : ISyntaxNode<JsonStatement> {
    internal JsonStatement(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The statement kind.</summary>
    public JsonStatementKind Kind => Node.Data<JsonStatementData>().Kind;
    /// <summary>The authored arguments, without the statement keyword.</summary>
    public SourceSpan ArgumentsSpan => Node.Data<JsonStatementData>().Arguments;
    /// <summary>The undecoded arguments.</summary>
    public ReadOnlySpan<char> Arguments => Node.Document.Text(ArgumentsSpan);
    /// <summary>The declarations of a direct style or class definition.</summary>
    public SyntaxChildren<StyleDeclaration> Declarations => Node.Children<StyleDeclaration>();
    internal ref JsonStatementData Data => ref Node.Data<JsonStatementData>();
    static bool ISyntaxNode<JsonStatement>.Accepts(SyntaxKind kind) => kind == SyntaxKind.JsonStatement;
    static JsonStatement ISyntaxNode<JsonStatement>.Create(SyntaxNode node) => new(node);
}
