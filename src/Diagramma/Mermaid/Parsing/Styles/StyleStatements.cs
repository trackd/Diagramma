namespace Diagramma.Mermaid.Parsing.Styles;

/// <summary>
/// One parser for the style and interaction statements several types share: <c>classDef</c>, <c>class</c>/<c>cssClass</c>,
/// <c>style</c>, <c>:::name</c>, <c>linkStyle</c> and <c>click</c> (with class diagrams' <c>link</c> and <c>callback</c>).
/// Rows go under the parent the type gives; spans index <see cref="MermaidDocument.Source"/>. Type parsers resolve targets.
/// </summary>
internal static class StyleStatements {
    /// <summary>True when <paramref name="keyword"/> starts a style statement. Class diagrams pass false for <paramref name="classAssignment"/>, because their <c>class</c> declares a class.</summary>
    internal static bool IsStyleKeyword(ReadOnlySpan<char> keyword, bool classAssignment = true) =>
        keyword is "classDef" or "style" or "cssClass" || (classAssignment && keyword is "class");

    /// <summary>
    /// Parses <c>keyword targets value</c> over the trimmed statement <paramref name="start"/>..<paramref name="end"/>, whose
    /// keyword ends at <paramref name="word"/>. Returns the row, or -1 after reporting <see cref="DiagnosticCode.InvalidStyle"/>.
    /// </summary>
    internal static int Parse(MermaidDocument document, int start, int word, int end, int parent) {
        ReadOnlySpan<char> source = document.SourceText;
        ReadOnlySpan<char> keyword = source[start..word];
        bool css = keyword is "cssClass";
        int targets = Skip(source, word, end);
        SourceSpan targetSpan;
        int value;
        if (css && targets < end && source[targets] == '"') {
            int close = source[(targets + 1)..end].IndexOf('"');
            if (close < 0)
                return Invalid(document, start, end);
            targetSpan = new(targets + 1, close);
            value = targets + close + 2;
        }
        else {
            int separator = source[targets..end].IndexOfAny(' ', '\t');
            if (separator < 1)
                return Invalid(document, start, end);
            targetSpan = new(targets, separator);
            value = targets + separator;
        }

        SourceSpan valueSpan = SourceLines.Trim(source, value, end);
        if (valueSpan.IsEmpty || targetSpan.IsEmpty)
            return Invalid(document, start, end);
        SyntaxKind kind = keyword switch {
            "classDef" => SyntaxKind.StyleClassDefinition,
            "style" => SyntaxKind.StyleStatement,
            _ => SyntaxKind.StyleClassAssignment,
        };
        int payload = document.Table<StyleStatementData>().Items.Add(new StyleStatementData { Targets = targetSpan, Value = valueSpan, Flags = css ? StyleFlags.CssClass : StyleFlags.None });
        int row = document.AddRow(kind, SourceSpan.FromBounds(start, end), parent, payload);
        if (kind != SyntaxKind.StyleClassAssignment)
            Declarations(document, valueSpan.Start, valueSpan.End, row);
        return row;
    }

    /// <summary>Adds a <c>classDef</c> row the type has already validated (quadrant, treemap), with its declarations.</summary>
    internal static int ClassDef(MermaidDocument document, int start, int end, SourceSpan names, SourceSpan value, int parent, bool css = true) =>
        Statement(document, SyntaxKind.StyleClassDefinition, start, end, names, value, parent, css);

    /// <summary>
    /// Adds a <see cref="SyntaxKind.StyleClassDefinition"/>, <see cref="SyntaxKind.StyleClassAssignment"/> or <see cref="SyntaxKind.StyleStatement"/> row a token
    /// parser has already read, with the declarations of a definition or style. Without <paramref name="css"/> the type has its own
    /// properties (a quadrant point's <c>radius</c>), which are not checked against CSS.
    /// </summary>
    internal static int Statement(MermaidDocument document, SyntaxKind kind, int start, int end, SourceSpan targets, SourceSpan value, int parent, bool css = true) {
        int payload = document.Table<StyleStatementData>().Items.Add(new StyleStatementData { Targets = targets, Value = value });
        int row = document.AddRow(kind, SourceSpan.FromBounds(start, end), parent, payload);
        if (kind != SyntaxKind.StyleClassAssignment)
            Declarations(document, value.Start, value.End, row, css);
        return row;
    }

    /// <summary>
    /// Adds a <see cref="SyntaxKind.StyleDeclaration"/> child of <paramref name="parent"/> for every <c>property: value</c>
    /// in <paramref name="start"/>..<paramref name="end"/>, split at unescaped commas outside parentheses. An item without a property,
    /// and one Mermaid 13 drops, is reported as
    /// <see cref="DiagnosticCode.StylePropertyDropped"/> or <see cref="DiagnosticCode.StyleValueDropped"/>; layout decides what it can draw.
    /// </summary>
    internal static void Declarations(MermaidDocument document, int start, int end, int parent, bool css = true) {
        ReadOnlySpan<char> source = document.SourceText;
        int item = start;
        bool family = false;
        int depth = 0;
        for (int i = start; i <= end; i++) {
            char c = i < end ? source[i] : ',';
            if (c == '(')
                depth++;
            else if (c == ')')
                depth--;
            if (c != ',' || depth > 0 || (i < end && i > start && source[i - 1] == '\\'))
                continue;
            SourceSpan declaration = SourceLines.Trim(source, item, i);
            // The families after the first belong to the list (`font-family: Arial, sans-serif`), as `joinStyle` reads them (D706).
            if (!family || declaration.Of(source).Contains(':')) {
                Declaration(document, declaration, parent, css);
                family = declaration.Of(source).StartsWith("font-family", StringComparison.OrdinalIgnoreCase);
            }
            item = i + 1;
        }
    }

    /// <summary>Adds <c>property: value</c> (<paramref name="item"/>) as a declaration row under <paramref name="parent"/>.</summary>
    internal static void Declaration(MermaidDocument document, SourceSpan item, int parent, bool css = true) {
        if (item.IsEmpty)
            return;
        ReadOnlySpan<char> source = document.SourceText;
        int colon = item.Of(source).IndexOf(':');
        SourceSpan property = colon < 0 ? default : SourceLines.Trim(source, item.Start, item.Start + colon);
        if (property.IsEmpty) {
            document.Report(DiagnosticSeverity.Warning, item, css ? DiagnosticCode.StylePropertyDropped : DiagnosticCode.InvalidStyle);
            return;
        }

        SourceSpan value = SourceLines.Trim(source, item.Start + colon + 1, item.End);
        StyleFlags flags = StyleFlags.None;
        if (value.Of(source).EndsWith("!important")) {
            value = SourceLines.Trim(source, value.Start, value.End - 10);
            flags = StyleFlags.Important;
        }

        if (css && StyleValues.Dropped(property.Of(source), value.Of(source)) is { } dropped)
            document.Report(DiagnosticSeverity.Warning, dropped == DiagnosticCode.StylePropertyDropped ? property : value.IsEmpty ? item : value, dropped);
        else if (css && StyleValues.IsUnusableFontSize(property.Of(source), value.Of(source)))
            document.Report(DiagnosticSeverity.Warning, value, DiagnosticCode.StyleValueDropped);
        else if (css && StyleValues.IsBlend(property.Of(source), value.Of(source)))
            document.Report(DiagnosticSeverity.Info, item, DiagnosticCode.NotRendered);
        int payload = document.Table<StyleDeclarationData>().Items.Add(new StyleDeclarationData { Property = property, Value = value, Flags = flags });
        document.AddRow(SyntaxKind.StyleDeclaration, item, parent, payload);
    }

    /// <summary>Adds a <c>:::name</c> row (the span is the name) under <paramref name="parent"/>, styling <paramref name="owner"/> (or the parent when -1).</summary>
    internal static int ClassRef(MermaidDocument document, SourceSpan name, int parent, int owner = -1) {
        int payload = owner < 0 ? -1 : document.Table<ClassRefData>().Items.Add(new ClassRefData { Owner = owner });
        return document.AddRow(SyntaxKind.StyleClassReference, name, parent, payload);
    }

    /// <summary>
    /// <c>linkStyle default|i,j,… [interpolate curve] [declarations]</c>. Needs a target list and something after it. Returns the
    /// row, or -1 after reporting <see cref="DiagnosticCode.InvalidLinkStyle"/>.
    /// </summary>
    internal static int LinkStyle(MermaidDocument document, int start, int word, int end, int parent) {
        ReadOnlySpan<char> source = document.SourceText;
        int targets = Skip(source, word, end);
        int targetsEnd = targets;
        while (targetsEnd < end && !char.IsWhiteSpace(source[targetsEnd]))
            targetsEnd++;
        SourceSpan value = SourceLines.Trim(source, targetsEnd, end);
        ReadOnlySpan<char> list = source[targets..targetsEnd];
        bool valid = !value.IsEmpty && !list.IsEmpty;
        if (valid && list is not "default") {
            bool digit = false;
            foreach (char c in list) {
                if (c == ',') {
                    valid &= digit;
                    digit = false;
                }
                else {
                    valid &= char.IsAsciiDigit(c);
                    digit = true;
                }
            }

            valid &= digit;
        }

        if (!valid) {
            document.Error(SourceSpan.FromBounds(start, end), DiagnosticCode.InvalidLinkStyle);
            return -1;
        }

        SourceSpan interpolate = default;
        int declarations = value.Start;
        if (value.Of(source).StartsWith("interpolate") && value.Length > 11 && char.IsWhiteSpace(source[value.Start + 11])) {
            int curve = Skip(source, value.Start + 11, value.End);
            int curveEnd = curve;
            while (curveEnd < value.End && !char.IsWhiteSpace(source[curveEnd]))
                curveEnd++;
            interpolate = SourceSpan.FromBounds(curve, curveEnd);
            declarations = curveEnd;
        }

        int payload = document.Table<StyleStatementData>().Items.Add(new StyleStatementData { Targets = SourceSpan.FromBounds(targets, targetsEnd), Value = value, Interpolate = interpolate });
        int row = document.AddRow(SyntaxKind.LinkStyle, SourceSpan.FromBounds(start, end), parent, payload);
        SideTable<LinkStyleTargetData> table = document.Table<LinkStyleTargetData>();
        if (list is "default") {
            document.AddRow(SyntaxKind.LinkStyleTarget, SourceSpan.FromBounds(targets, targetsEnd), row, table.Items.Add(new LinkStyleTargetData { Flags = StyleFlags.Default }));
        }
        else {
            foreach (SourceSpan index in new NameList(document, SourceSpan.FromBounds(targets, targetsEnd))) {
                int number = int.TryParse(index.Of(source), NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) ? parsed : int.MaxValue;
                document.AddRow(SyntaxKind.LinkStyleTarget, index, row, table.Items.Add(new LinkStyleTargetData { Index = number }));
            }
        }

        Declarations(document, declarations, value.End, row);
        return row;
    }

    /// <summary>
    /// <c>click id (href "url" | "url" | call fn(args) | fn) ["tooltip"] [window]</c>, or a class diagram's
    /// <c>link id "url" ["tooltip"]</c> and <c>callback id "fn" ["tooltip"]</c> (<paramref name="word"/> ends the keyword).
    /// Returns the row, or -1 after reporting <see cref="DiagnosticCode.InvalidClick"/>.
    /// </summary>
    internal static int Click(MermaidDocument document, int start, int word, int end, int parent, bool literalTarget = false) {
        ReadOnlySpan<char> source = document.SourceText;
        ReadOnlySpan<char> keyword = source[start..word];
        int position = Skip(source, word, end);
        int id = position;
        if (literalTarget && position < end && source[position] == '`') {
            int close = source[(position + 1)..end].IndexOf('`');
            position = close < 0 ? end : position + close + 2;
        }
        else {
            while (position < end && !char.IsWhiteSpace(source[position]) && source[position] != '"')
                position++;
        }
        var data = new ClickData { Target = SourceSpan.FromBounds(id, position), Node = -1 };
        bool valid = position > id;
        position = Skip(source, position, end);
        if (keyword is "link" or "callback") {
            data.Action = keyword is "link" ? ClickAction.Link : ClickAction.Callback;
            valid &= Quoted(source, ref position, end, out data.Value);
        }
        else {
            int token = position;
            while (position < end && !char.IsWhiteSpace(source[position]) && source[position] != '"')
                position++;
            ReadOnlySpan<char> verb = source[token..position];
            if (verb is "href" || verb.IsEmpty) {
                data.Action = ClickAction.Link;
                position = Skip(source, position, end);
                valid &= Quoted(source, ref position, end, out data.Value);
            }
            else {
                data.Action = ClickAction.Callback;
                if (verb is "call") {
                    position = Skip(source, position, end);
                    token = position;
                    while (position < end && !char.IsWhiteSpace(source[position]) && source[position] != '(')
                        position++;
                }
                else {
                    position = token;
                    while (position < end && !char.IsWhiteSpace(source[position]) && source[position] != '(')
                        position++;
                }

                data.Value = SourceSpan.FromBounds(token, position);
                valid &= !data.Value.IsEmpty;
                if (position < end && source[position] == '(') {
                    int close = source[position..end].IndexOf(')');
                    valid &= close > 0;
                    data.Arguments = close > 0 ? new(position + 1, close - 1) : default;
                    data.HasArguments = close > 0;
                    position = close > 0 ? position + close + 1 : end;
                }
            }
        }

        position = Skip(source, position, end);
        if (valid && position < end && source[position] == '"') {
            valid &= Quoted(source, ref position, end, out data.Tooltip);
            data.HasTooltip = true;
            position = Skip(source, position, end);
        }

        if (valid && position < end && data.Action == ClickAction.Link) {
            int window = position;
            while (position < end && !char.IsWhiteSpace(source[position]))
                position++;
            data.Window = SourceSpan.FromBounds(window, position);
            position = Skip(source, position, end);
        }

        if (!valid || position != end) {
            document.Error(SourceSpan.FromBounds(start, end), DiagnosticCode.InvalidClick);
            return -1;
        }

        data.Node = document.FindId(data.Target.Of(source));
        int payload = document.Table<ClickData>().Items.Add(data);
        return document.AddRow(SyntaxKind.Click, SourceSpan.FromBounds(start, end), parent, payload);
    }

    private static bool Quoted(ReadOnlySpan<char> source, ref int position, int end, out SourceSpan text) {
        text = default;
        if (position >= end || source[position] != '"')
            return false;
        int close = source[(position + 1)..end].IndexOf('"');
        if (close < 0)
            return false;
        text = new(position + 1, close);
        position += close + 2;
        return true;
    }

    private static int Invalid(MermaidDocument document, int start, int end) {
        document.Error(SourceSpan.FromBounds(start, end), DiagnosticCode.InvalidStyle);
        return -1;
    }

    private static int Skip(ReadOnlySpan<char> source, int position, int end) {
        while (position < end && char.IsWhiteSpace(source[position]))
            position++;
        return position;
    }
}
