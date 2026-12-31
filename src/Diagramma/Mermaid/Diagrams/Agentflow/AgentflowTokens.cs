namespace Diagramma.Mermaid.Diagrams.Agentflow;

/// <summary>The tokens of Mermaid's <c>agentflow.jison</c>. Those a set holds (<see cref="AgentflowTokens"/>) come first, as a set is 64 bits.</summary>
internal enum AgentflowToken : byte {
    /// <summary>The end of the text.</summary>
    End,
    /// <summary>The end of the text outside any label: it ends a statement.</summary>
    Eof,
    Newline, Semicolon, Comment, Space,
    /// <summary>A character no rule reads.</summary>
    Error,
    Number, Word, Down, Up, Minus, Default, Comma, Colon, Ampersand, Hash, Star, Letter,
    Header, Direction, Flow, Global, Connector, EndKeyword, Style, LinkStyle, ClassDef, Class,
    Text, EdgeText, String, Markdown, Data, ClickTarget, Callback, Arguments, TagStart, TagEnd,
    Link, StartLink, LinkId, AccessibleValue, MultilineDescription, DirectionStatement,
    NoDirection, Interpolate, Href, Window, Title, Description, ClassMark, Separator, Pipe, Properties,
    SquareStart, SquareEnd, RoundStart, RoundEnd, DiamondStart, DiamondEnd, StadiumStart, StadiumEnd, SubroutineStart, SubroutineEnd,
    CylinderStart, CylinderEnd, DoubleCircleStart, DoubleCircleEnd, EllipseStart, EllipseEnd, TrapezoidStart, TrapezoidEnd,
    InvertedStart, InvertedEnd, DataEnd,
}

/// <summary>The sets of tokens the grammar's runs take.</summary>
internal static class AgentflowTokens {
    internal static readonly ulong Id = Set(AgentflowToken.Number, AgentflowToken.Word, AgentflowToken.Down, AgentflowToken.Minus, AgentflowToken.Default,
        AgentflowToken.Comma, AgentflowToken.Colon, AgentflowToken.Ampersand, AgentflowToken.Hash, AgentflowToken.Star, AgentflowToken.Letter);
    internal static readonly ulong Alphanumeric = (Id & ~Set(AgentflowToken.Default)) | Set(AgentflowToken.Direction);
    /// <summary>The name of a flow or connector, blanks included.</summary>
    internal static readonly ulong Name = (Alphanumeric & ~Set(AgentflowToken.Comma)) | Set(AgentflowToken.Space, AgentflowToken.Style, AgentflowToken.LinkStyle,
        AgentflowToken.ClassDef, AgentflowToken.Class, AgentflowToken.ClickTarget, AgentflowToken.Header, AgentflowToken.Flow, AgentflowToken.Global,
        AgentflowToken.Connector, AgentflowToken.EndKeyword, AgentflowToken.Up, AgentflowToken.StartLink);
    internal static readonly ulong Style = Set(AgentflowToken.Number, AgentflowToken.Word, AgentflowToken.Colon, AgentflowToken.Space, AgentflowToken.Hash, AgentflowToken.Style);
    internal static readonly ulong Text = Set(AgentflowToken.Text, AgentflowToken.TagStart, AgentflowToken.TagEnd, AgentflowToken.Letter);
    internal static readonly ulong EdgeText = Set(AgentflowToken.EdgeText, AgentflowToken.Letter);
    internal static readonly ulong LineEnd = Set(AgentflowToken.Newline, AgentflowToken.Semicolon, AgentflowToken.Eof, AgentflowToken.Comment);
    /// <summary>Where a statement after an error may start.</summary>
    internal static readonly ulong Boundary = LineEnd | Set(AgentflowToken.End);
    internal static readonly ulong Links = Set(AgentflowToken.Link, AgentflowToken.StartLink, AgentflowToken.LinkId);
    internal static readonly ulong Keywords = Set(AgentflowToken.Flow, AgentflowToken.Global, AgentflowToken.Connector, AgentflowToken.EndKeyword,
        AgentflowToken.Style, AgentflowToken.LinkStyle, AgentflowToken.ClassDef, AgentflowToken.Class);
    /// <summary>Tokens that only stand inside a label or another lexer state, which may have swallowed the lines behind an error.</summary>
    internal static readonly ulong Inside = Set(AgentflowToken.Text, AgentflowToken.EdgeText, AgentflowToken.String, AgentflowToken.Markdown,
        AgentflowToken.Data, AgentflowToken.ClickTarget, AgentflowToken.Callback, AgentflowToken.Arguments);
    /// <summary>Tokens that may hold a control character.</summary>
    internal static readonly ulong Free = Inside | Set(AgentflowToken.LinkId, AgentflowToken.AccessibleValue, AgentflowToken.MultilineDescription, AgentflowToken.DirectionStatement);

    internal static bool In(this AgentflowToken token, ulong set) => (int)token < 64 && ((set >> (int)token) & 1) != 0;

    private static ulong Set(params ReadOnlySpan<AgentflowToken> tokens) {
        ulong set = 0;
        foreach (AgentflowToken token in tokens)
            set |= 1UL << (int)token;
        return set;
    }
}
