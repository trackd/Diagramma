namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>Source-backed argument roles; named arguments do not shift later positional slots.</summary>
internal static class C4Arguments {
    internal enum Role : byte {
        Alias,
        From,
        To,
        Index,
        Label,
        Technology,
        Description,
        Type,
        Shape,
        Sprite,
        Tags,
        Link,
        BackgroundColor,
        FontColor,
        BorderColor,
        TextColor,
        LineColor,
        OffsetX,
        OffsetY,
        ElementKind,
        RenamedAlias,
        ParentBoundary,
        NodeKind,
        BoundaryDefaultType,
        Count,
    }

    internal static bool Read(MermaidDocument document, int row, Span<SourceSpan> fields, out bool extra, out int argumentCount, bool includeStyles = false, in C4Structure structure = default) {
        if (includeStyles && document.Row(row).Kind is SyntaxKind.C4Element or SyntaxKind.C4Boundary)
            return ReadStyled(document, row, fields, out extra, out argumentCount, structure);
        if (includeStyles && document.Row(row).Kind == SyntaxKind.C4Relationship)
            return ReadStyledRelationship(document, row, fields, out extra, out argumentCount);
        if (!ReadCall(document, row, fields, out extra, out argumentCount))
            return false;
        if (document.Row(row).Kind != SyntaxKind.C4Element)
            return true;
        int previous = document.Table<C4CallData>().Items[document.Row(row).Payload].PreviousDefinition;
        if (previous == 0)
            return true;
        Buffer32<SourceSpan> inheritedBuffer = default;
        Span<SourceSpan> inherited = inheritedBuffer[..(int)Role.Count];
        while (previous > 0) {
            int declaration = previous - 1;
            if (!ReadCall(document, declaration, inherited, out bool priorExtra, out _))
                return false;
            extra |= priorExtra;
            for (int role = 0; role < (int)Role.Count; role++) {
                if (role != (int)Role.Label && fields[role].Start == 0)
                    fields[role] = inherited[role];
            }

            previous = document.Table<C4CallData>().Items[document.Row(declaration).Payload].PreviousDefinition;
        }
        return true;
    }

    /// <summary>
    /// Whether styles update elements and relationships, and the row past the <paramref name="maximum"/> of such updates, or -1: each element
    /// and relationship reads all of them, so their number is held to the host's <c>MaxStyleEntries</c>.
    /// </summary>
    internal static (bool Elements, bool Relationships, int Over) Styles(MermaidDocument document, int maximum) {
        bool elements = false, relationships = false;
        int updates = 0;
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind != SyntaxKind.C4Style)
                continue;
            var kind = (C4StyleKind)document.Table<C4CallData>().Items[document.Row(row).Payload].Kind;
            elements |= kind == C4StyleKind.UpdateElementStyle;
            relationships |= kind == C4StyleKind.UpdateRelStyle;
            if (kind is C4StyleKind.UpdateElementStyle or C4StyleKind.UpdateRelStyle && updates++ == maximum)
                return (elements, relationships, row);
        }
        return (elements, relationships, -1);
    }

    private static bool ReadStyledRelationship(MermaidDocument document, int row, Span<SourceSpan> fields, out bool extra, out int argumentCount) {
        if (!ReadCall(document, row, fields, out extra, out argumentCount))
            return false;
        Buffer32<SourceSpan> assignedBuffer = default;
        Span<SourceSpan> assigned = assignedBuffer[..(int)Role.Count];
        for (int current = row + 1; current < document.NodeCount; current++) {
            if (document.Row(current).Kind != SyntaxKind.C4Style || (C4StyleKind)document.Table<C4CallData>().Items[document.Row(current).Payload].Kind != C4StyleKind.UpdateRelStyle)
                continue;
            int first = document.Row(current).FirstChild;
            int second = first < 0 ? -1 : document.Row(first).NextSibling;
            if (first < 0 || second < 0 || document.Row(first).Kind != SyntaxKind.C4Argument || document.Row(second).Kind != SyntaxKind.C4Argument)
                continue;
            ref C4ArgumentData one = ref document.Table<C4ArgumentData>().Items[document.Row(first).Payload];
            ref C4ArgumentData two = ref document.Table<C4ArgumentData>().Items[document.Row(second).Payload];
            if (!one.Name.IsEmpty || !two.Name.IsEmpty
                || !RawValue(document, one.Value).SequenceEqual(RawValue(document, fields[(int)Role.From]))
                || !RawValue(document, two.Value).SequenceEqual(RawValue(document, fields[(int)Role.To]))) {
                continue;
            }

            if (!ReadCall(document, current, assigned, out bool omitted, out _))
                return false;
            if (omitted)
                ReportOmitted(document, current);
            // Select this relationship before applying the call's fields. Other
            // relationships replay independently, so retargeting cannot skip a
            // second member of the call's original directed pair.
            if (assigned[(int)Role.From] != one.Value)
                fields[(int)Role.From] = assigned[(int)Role.From];
            if (assigned[(int)Role.To] != two.Value)
                fields[(int)Role.To] = assigned[(int)Role.To];
            for (int role = (int)Role.Label; role < (int)Role.Count; role++) {
                if (assigned[role].Start > 0)
                    fields[role] = assigned[role];
            }
        }
        return true;
    }

    private static bool ReadStyled(MermaidDocument document, int row, Span<SourceSpan> fields, out bool extra, out int argumentCount, in C4Structure structure) {
        fields.Clear();
        extra = false;
        argumentCount = 0;
        ref C4CallData final = ref document.Table<C4CallData>().Items[document.Row(row).Payload];
        int first = structure.Enabled ? structure.First(row) : row;
        while (!structure.Enabled && document.Row(first).Kind == SyntaxKind.C4Element && document.Table<C4CallData>().Items[document.Row(first).Payload].PreviousDefinition > 0)
            first = document.Table<C4CallData>().Items[document.Row(first).Payload].PreviousDefinition - 1;
        Buffer32<SourceSpan> assignedBuffer = default;
        Span<SourceSpan> assigned = assignedBuffer[..(int)Role.Count];
        for (int current = first; current < document.NodeCount; current++) {
            SyntaxKind kind = document.Row(current).Kind;
            if (structure.Enabled && structure.Owner(current) != structure.Owner(row))
                continue;
            bool definition = kind == document.Row(row).Kind && (structure.Enabled || document.Text(document.Table<C4CallData>().Items[document.Row(current).Payload].Id).SequenceEqual(document.Text(final.Id)));
            if (!definition) {
                if (kind != SyntaxKind.C4Style || (C4StyleKind)document.Table<C4CallData>().Items[document.Row(current).Payload].Kind != C4StyleKind.UpdateElementStyle)
                    continue;
                int target = document.Row(current).FirstChild;
                if (target < 0 || document.Row(target).Kind != SyntaxKind.C4Argument)
                    continue;
                ref C4ArgumentData argument = ref document.Table<C4ArgumentData>().Items[document.Row(target).Payload];
                if (!structure.Enabled && (!argument.Name.IsEmpty || !RawValue(document, argument.Value).SequenceEqual(document.Text(final.Id))))
                    continue;
            }
            if (!ReadCall(document, current, assigned, out bool omitted, out int count))
                return false;
            if (definition) {
                fields[(int)Role.Label] = default; // A declaration resets its label, including an omitted or named label slot.
                fields[(int)Role.ElementKind] = default; // A declaration restores its authored macro's kind.
                if (assigned[(int)Role.BoundaryDefaultType].Start > 0)
                    fields[(int)Role.Type] = default;
                extra |= omitted;
                if (current == row)
                    argumentCount = count;
            }
            else if (omitted) {
                ReportOmitted(document, current);
            }

            if (assigned[(int)Role.Type].Start > 0)
                fields[(int)Role.BoundaryDefaultType] = default;
            for (int role = definition ? 0 : 1; role < (int)Role.Count; role++) {
                if (role is (int)Role.RenamedAlias or (int)Role.ParentBoundary)
                    continue;
                if (role == (int)Role.ElementKind && assigned[role].Start > 0) {
                    if (document.Row(row).Kind != SyntaxKind.C4Element) {
                        ReportOmitted(document, current);
                        continue;
                    }
                    if (!TryKind(RawValue(document, assigned[role]), out _)) {
                        SourceSpan span = TextForms.Inner(document, assigned[role], TextForm.Quoted);
                        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
                        continue;
                    }
                }
                if (role == (int)Role.NodeKind && assigned[role].Start > 0 && !definition) {
                    if (document.Row(row).Kind != SyntaxKind.C4Boundary) {
                        ReportOmitted(document, current);
                        continue;
                    }
                    if (!KnownNodeKind(RawValue(document, assigned[role]))) {
                        ReportInvalidValue(document, assigned[role]);
                        continue;
                    }
                }
                if (assigned[role].Start > 0)
                    fields[role] = assigned[role];
            }
        }
        return true;
    }

    private static void ReportOmitted(MermaidDocument document, int row) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == document.Row(row).Span)
                return;
        }

        document.Report(DiagnosticSeverity.Info, document.Row(row).Span, DiagnosticCode.NotRendered);
    }

    private static void ReportInvalidValue(MermaidDocument document, SourceSpan value) {
        SourceSpan span = InnerValue(document, value);
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == span && diagnostic.Severity == DiagnosticSeverity.Warning)
                return;
        }

        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
    }

    private static bool ReadCall(MermaidDocument document, int row, Span<SourceSpan> fields, out bool extra, out int argumentCount) {
        fields.Clear();
        extra = false;
        argumentCount = 0;
        int ordinal = 0;
        ref C4CallData call = ref document.Table<C4CallData>().Items[document.Row(row).Payload];
        bool boundary = document.Row(row).Kind == SyntaxKind.C4Boundary;
        bool typedBoundary = boundary && (C4BoundaryKind)call.Kind is C4BoundaryKind.EnterpriseBoundary or C4BoundaryKind.SystemBoundary or C4BoundaryKind.ContainerBoundary;
        if (document.Row(row).Kind == SyntaxKind.C4Boundary && IsDeployment((C4BoundaryKind)call.Kind))
            fields[(int)Role.NodeKind] = call.Macro;
        for (int child = document.Row(row).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
            if (document.Row(child).Kind != SyntaxKind.C4Argument)
                continue;
            if (ordinal == C4Layout.MaxArguments) {
                document.Error(document.Row(row).Span, DiagnosticCode.TooManyArguments, new Cap(C4Layout.MaxArguments, "arguments"));
                return false;
            }
            ref C4ArgumentData argument = ref document.Table<C4ArgumentData>().Items[document.Row(child).Payload];
            int position = ordinal++;
            if (position == 2 && typedBoundary)
                DefaultType(fields, call.Macro);
            if (!Consumed(document.Row(row).Kind, call.Kind, position))
                continue;
            Role role = argument.Name.IsEmpty ? Positional(document.Row(row).Kind, call.Kind, position) : Named(Key(document, argument.Name));
            bool relationship = document.Row(row).Kind == SyntaxKind.C4Relationship || (document.Row(row).Kind == SyntaxKind.C4Style && (C4StyleKind)call.Kind == C4StyleKind.UpdateRelStyle);
            if (relationship ? role is Role.BackgroundColor or Role.FontColor or Role.BorderColor or Role.Shape or Role.ElementKind or Role.RenamedAlias or Role.ParentBoundary or Role.NodeKind : role is Role.From or Role.To or Role.TextColor or Role.LineColor or Role.OffsetX or Role.OffsetY)
                role = Role.Count;
            if (role == Role.NodeKind) {
                if (document.Row(row).Kind == SyntaxKind.C4Element) {
                    role = Role.Count;
                }
                else if (document.Row(row).Kind == SyntaxKind.C4Boundary) {
                    if (IsDeployment((C4BoundaryKind)call.Kind))
                        continue; // Deployment macros assign their own node kind last.
                    if (!KnownNodeKind(RawValue(document, argument.Value))) {
                        ReportInvalidValue(document, argument.Value);
                        continue;
                    }
                }
            }
            if ((document.Row(row).Kind is SyntaxKind.C4Element or SyntaxKind.C4Boundary && role == Role.ParentBoundary)
                || (document.Row(row).Kind == SyntaxKind.C4Element && role == Role.ElementKind)) {
                continue; // Declarations restore their lexical parent and authored element kind after arguments.
            }

            if (role == Role.Count) {
                extra |= !RawValue(document, argument.Value).IsEmpty;
                continue;
            }
            if (role == Role.Type)
                fields[(int)Role.BoundaryDefaultType] = default;
            fields[(int)role] = argument.Value;
        }
        if (boundary && ordinal <= 2)
            DefaultType(fields, call.Macro);
        argumentCount = ordinal;
        return true;
    }

    private static void DefaultType(Span<SourceSpan> fields, SourceSpan macro) {
        fields[(int)Role.Type] = default;
        fields[(int)Role.BoundaryDefaultType] = macro;
    }

    internal static string BoundaryType(MermaidDocument document, SourceSpan macro) => document.Text(macro) switch {
        "Enterprise_Boundary" => "ENTERPRISE",
        "System_Boundary" => "SYSTEM",
        "Container_Boundary" => "CONTAINER",
        "Boundary" => "system",
        "Deployment_Node" or "Node" or "Node_L" or "Node_R" => "node",
        _ => string.Empty,
    };

    /// <summary>A <c>RelIndex</c>, which is a <c>Rel</c> with a number before its ends.</summary>
    internal const C4RelationKind IndexedRelation = (C4RelationKind)7;

    /// <summary>Native fixed-slot consumers ignore trailing arguments and the deployment sprite slot, even when named.</summary>
    internal static bool Consumed(SyntaxKind syntax, byte kind, int ordinal) => syntax switch {
        SyntaxKind.C4Element => ordinal < ((C4ElementKind)kind >= C4ElementKind.Container ? 7 : 6),
        SyntaxKind.C4Boundary => (C4BoundaryKind)kind switch {
            C4BoundaryKind.EnterpriseBoundary or C4BoundaryKind.SystemBoundary or C4BoundaryKind.ContainerBoundary => ordinal < 4,
            C4BoundaryKind.Boundary => ordinal < 5,
            _ => ordinal is < 7 and not 4,
        },
        SyntaxKind.C4Relationship => ordinal < ((C4RelationKind)kind == IndexedRelation ? 9 : 8),
        SyntaxKind.C4Style => ordinal < ((C4StyleKind)kind == C4StyleKind.UpdateRelStyle ? 6 : 10),
        _ => false,
    };

    internal static bool IsDeployment(C4BoundaryKind kind) => kind is C4BoundaryKind.DeploymentNode or C4BoundaryKind.Node or C4BoundaryKind.NodeLeft or C4BoundaryKind.NodeRight;
    private static bool KnownNodeKind(ReadOnlySpan<char> value) => value is "node" or "nodeL" or "nodeR";

    internal static bool HasValue(MermaidDocument document, ReadOnlySpan<SourceSpan> fields, Role role) => !RawValue(document, fields[(int)role]).IsEmpty;

    internal static C4ElementKind Kind(MermaidDocument document, int row, ReadOnlySpan<SourceSpan> fields) =>
        TryKind(RawValue(document, fields[(int)Role.ElementKind]), out C4ElementKind kind) ? kind : (C4ElementKind)document.Table<C4CallData>().Items[document.Row(row).Payload].Kind;

    internal static C4RelationKind RelationshipKind(MermaidDocument document, ReadOnlySpan<SourceSpan> fields, C4RelationKind fallback) =>
        fields[(int)Role.Type].Start == 0 ? fallback : RawValue(document, fields[(int)Role.Type]) switch {
            "birel" => C4RelationKind.TwoWay,
            "rel_b" => C4RelationKind.Back,
            "rel_u" => C4RelationKind.Up,
            "rel_d" => C4RelationKind.Down,
            "rel_l" => C4RelationKind.Left,
            "rel_r" => C4RelationKind.Right,
            _ => C4RelationKind.OneWay, // Both native renderers normalize unknown kinds to an ordinary end-arrow relation.
        };

    private static bool TryKind(ReadOnlySpan<char> value, out C4ElementKind kind) {
        kind = value switch {
            "person" => C4ElementKind.Person,
            "external_person" => C4ElementKind.PersonExt,
            "system" => C4ElementKind.System,
            "external_system" => C4ElementKind.SystemExt,
            "system_db" => C4ElementKind.SystemDb,
            "external_system_db" => C4ElementKind.SystemDbExt,
            "system_queue" => C4ElementKind.SystemQueue,
            "external_system_queue" => C4ElementKind.SystemQueueExt,
            "container" => C4ElementKind.Container,
            "external_container" => C4ElementKind.ContainerExt,
            "container_db" => C4ElementKind.ContainerDb,
            "external_container_db" => C4ElementKind.ContainerDbExt,
            "container_queue" => C4ElementKind.ContainerQueue,
            "external_container_queue" => C4ElementKind.ContainerQueueExt,
            "component" => C4ElementKind.Component,
            "external_component" => C4ElementKind.ComponentExt,
            "component_db" => C4ElementKind.ComponentDb,
            "external_component_db" => C4ElementKind.ComponentDbExt,
            "component_queue" => C4ElementKind.ComponentQueue,
            "external_component_queue" => C4ElementKind.ComponentQueueExt,
            _ => (C4ElementKind)byte.MaxValue,
        };
        return (byte)kind != byte.MaxValue;
    }

    /// <summary>C4 offsets use JavaScript integer prefixes, bounded to the reference's display limit.</summary>
    internal static float Offset(MermaidDocument document, SourceSpan span) {
        if (span.Start == 0)
            return 0;
        ReadOnlySpan<char> text = JavaScriptWhitespace.TrimStart(RawValue(document, span));
        int sign = 1;
        if (!text.IsEmpty && text[0] is '+' or '-') {
            sign = text[0] == '-' ? -1 : 1;
            text = text[1..];
        }
        int radix = 10;
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) {
            radix = 16;
            text = text[2..];
        }
        int value = 0, digits = 0;
        foreach (char character in text) {
            int digit = character is >= '0' and <= '9' ? character - '0'
                : character is >= 'a' and <= 'f' ? character - 'a' + 10
                : character is >= 'A' and <= 'F' ? character - 'A' + 10 : -1;
            if (digit < 0 || digit >= radix)
                break;
            digits++;
            value = Math.Min(2000, (value * radix) + digit);
        }
        if (digits > 0)
            return sign * value;
        SourceSpan valueSpan = span;
        ReadOnlySpan<char> raw = document.Text(span);
        if (raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"')
            valueSpan = new(span.Start + 1, span.Length - 2);
        document.Report(DiagnosticSeverity.Warning, valueSpan, DiagnosticCode.NotRendered);
        return 0;
    }

    internal static ShapeKind? Shape(MermaidDocument document, ReadOnlySpan<SourceSpan> fields) {
        if (Keyword(RawValue(document, fields[(int)Role.Shape])) is { } shape)
            return shape;
        if (Keyword(RawValue(document, fields[(int)Role.Sprite])) is { } sprite)
            return sprite;
        ReadOnlySpan<char> tags = RawValue(document, fields[(int)Role.Tags]);
        while (!tags.IsEmpty) {
            int comma = tags.IndexOf(',');
            if (Keyword((comma < 0 ? tags : tags[..comma]).Trim()) is { } tag)
                return tag;
            if (comma < 0)
                break;
            tags = tags[(comma + 1)..];
        }
        return null;
    }

    /// <summary>The value without its quotes and, as Mermaid reads it, without the blanks inside them.</summary>
    internal static SourceSpan InnerValue(MermaidDocument document, SourceSpan span) {
        ReadOnlySpan<char> value = document.Text(span);
        return value.Length >= 2 && value[0] == '"' && value[^1] == '"' ? Trim(document.SourceText, span.Start + 1, span.End - 1) : span;
    }

    /// <summary>JavaScript's <c>trim()</c> of <paramref name="start"/>..<paramref name="end"/>.</summary>
    internal static SourceSpan Trim(ReadOnlySpan<char> source, int start, int end) {
        while (start < end && JavaScriptWhitespace.IsSpace(source[start]))
            start++;
        while (end > start && JavaScriptWhitespace.IsSpace(source[end - 1]))
            end--;
        return SourceSpan.FromBounds(start, end);
    }

    /// <summary>The name of a named argument: <paramref name="name"/> without its <c>$</c> and the blanks after it.</summary>
    internal static ReadOnlySpan<char> Key(MermaidDocument document, SourceSpan name) =>
        name.IsEmpty ? default : JavaScriptWhitespace.TrimStart(document.Text(name)[1..]);

    /// <summary>The written values of a relationship's two ends. False for one without its label, which Mermaid drops.</summary>
    internal static bool Ends(MermaidDocument document, int row, out SourceSpan from, out SourceSpan to) {
        int child = document.Row(row).FirstChild;
        if (child >= 0 && (C4RelationKind)document.Table<C4CallData>().Items[document.Row(row).Payload].Kind == IndexedRelation)
            child = document.Row(child).NextSibling;
        from = Next(document, ref child);
        to = Next(document, ref child);
        return child >= 0;

        static SourceSpan Next(MermaidDocument document, ref int child) {
            if (child < 0)
                return default;
            SourceSpan value = document.Table<C4ArgumentData>().Items[document.Row(child).Payload].Value;
            child = document.Row(child).NextSibling;
            return value;
        }
    }

    internal static ReadOnlySpan<char> RawValue(MermaidDocument document, SourceSpan span) => document.Text(InnerValue(document, span));

    /// <summary>
    /// The text of an argument as written, its quotes and name with it, with each <c>\"</c> inside the quotes as the quote it is. The last
    /// character is the closing quote, whatever stands before it (<c>"C:\"</c>), and text without quotes has no escapes.
    /// </summary>
    internal static ReadOnlySpan<char> Unescaped(ReadOnlySpan<char> written) {
        if (written.Length < 2 || written[^1] != '"' || !written[..^1].Contains("\\\"", StringComparison.Ordinal))
            return written;
        int quote = written[0] == '$' ? written.IndexOf('=') + 1 : 0;
        while (written[quote] == ' ')
            quote++;
        return written[quote] == '"' ? string.Concat(written[..^1].ToString().Replace("\\\"", "\"", StringComparison.Ordinal), "\"") : written;
    }

    internal static SourceSpan EndpointSpan(MermaidDocument document, SourceSpan value, SourceSpan fallback) {
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind != SyntaxKind.C4Argument)
                continue;
            ref C4ArgumentData argument = ref document.Table<C4ArgumentData>().Items[document.Row(row).Payload];
            if (argument.Value == value && Key(document, argument.Name) is "from" or "to")
                return InnerValue(document, value);
        }
        return fallback;
    }

    private static ShapeKind? Keyword(ReadOnlySpan<char> value) {
        if (value.Equals("person", StringComparison.OrdinalIgnoreCase))
            return PixelShapes.C4Person;
        if (value.Equals("box", StringComparison.OrdinalIgnoreCase) || value.Equals("rounded", StringComparison.OrdinalIgnoreCase))
            return PixelShapes.C4Box;
        if (value.Equals("cylinder", StringComparison.OrdinalIgnoreCase) || value.Equals("database", StringComparison.OrdinalIgnoreCase) || value.Equals("db", StringComparison.OrdinalIgnoreCase))
            return ShapeKind.Cylinder;
        if (value.Equals("queue", StringComparison.OrdinalIgnoreCase) || value.Equals("pipe", StringComparison.OrdinalIgnoreCase))
            return PixelShapes.C4Queue;
        return value.Equals("component", StringComparison.OrdinalIgnoreCase) ? ShapeKind.Subroutine : null;
    }

    private static Role Named(ReadOnlySpan<char> name) => name switch {
        "label" => Role.Label,
        "techn" => Role.Technology,
        "descr" => Role.Description,
        "type" => Role.Type,
        "shape" => Role.Shape,
        "sprite" => Role.Sprite,
        "tags" => Role.Tags,
        "link" => Role.Link,
        "bgColor" => Role.BackgroundColor,
        "fontColor" => Role.FontColor,
        "borderColor" => Role.BorderColor,
        "textColor" => Role.TextColor,
        "lineColor" => Role.LineColor,
        "offsetX" => Role.OffsetX,
        "offsetY" => Role.OffsetY,
        "typeC4Shape" => Role.ElementKind,
        "alias" => Role.RenamedAlias,
        "parentBoundary" => Role.ParentBoundary,
        "from" => Role.From,
        "to" => Role.To,
        "nodeType" => Role.NodeKind,
        _ => Role.Count,
    };

    private static Role Positional(SyntaxKind syntax, byte kind, int ordinal) {
        if (syntax == SyntaxKind.C4Style) {
            return (C4StyleKind)kind == C4StyleKind.UpdateRelStyle ? ordinal switch {
                0 => Role.From,
                1 => Role.To,
                2 => Role.TextColor,
                3 => Role.LineColor,
                4 => Role.OffsetX,
                5 => Role.OffsetY,
                _ => Role.Count,
            } : ordinal switch {
                0 => Role.Alias,
                1 => Role.BackgroundColor,
                2 => Role.FontColor,
                3 => Role.BorderColor,
                5 => Role.Shape,
                6 => Role.Sprite,
                7 => Role.Technology,
                _ => Role.Count,
            };
        }

        if (syntax == SyntaxKind.C4Relationship) {
            if ((C4RelationKind)kind == IndexedRelation) {
                if (ordinal == 0)
                    return Role.Index;
                ordinal--;
            }
            return ordinal switch {
                0 => Role.From,
                1 => Role.To,
                2 => Role.Label,
                3 => Role.Technology,
                4 => Role.Description,
                5 => Role.Sprite,
                6 => Role.Tags,
                7 => Role.Link,
                _ => Role.Count,
            };
        }
        if (ordinal == 0)
            return Role.Alias;
        if (ordinal == 1)
            return Role.Label;
        if (syntax == SyntaxKind.C4Element) {
            if ((C4ElementKind)kind >= C4ElementKind.Container) {
                if (ordinal == 2)
                    return Role.Technology;
                ordinal--;
            }
            return ordinal switch {
                2 => Role.Description,
                3 => Role.Sprite,
                4 => Role.Tags,
                5 => Role.Link,
                _ => Role.Count,
            };
        }
        var boundary = (C4BoundaryKind)kind;
        if (boundary is C4BoundaryKind.EnterpriseBoundary or C4BoundaryKind.SystemBoundary or C4BoundaryKind.ContainerBoundary)
            return ordinal switch { 2 => Role.Tags, 3 => Role.Link, _ => Role.Count };
        if (boundary == C4BoundaryKind.Boundary)
            return ordinal switch { 2 => Role.Type, 3 => Role.Tags, 4 => Role.Link, _ => Role.Count };
        return ordinal switch {
            2 => Role.Type,
            3 => Role.Description,
            4 => Role.Count, // Native deployment macros deliberately discard the positional sprite.
            5 => Role.Tags,
            6 => Role.Link,
            _ => Role.Count,
        };
    }
}
