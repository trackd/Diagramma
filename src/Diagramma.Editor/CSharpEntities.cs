using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Entity;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor;

/// <summary>An entity relationship diagram as C#: the entities with their fields, then the relationships.</summary>
internal sealed class CSharpEntities(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private readonly Dictionary<string, List<EntityField>> _fields = new(StringComparer.Ordinal);
    private readonly HashSet<int> _related = Lines(model, SyntaxKind.EntityRelationship);

    protected override string Factory => $"{CSharpNames.EntityDiagram}({Direction()})";

    // This builder writes each name as it is, in quotes.
    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind != SyntaxKind.EntityField)
                continue;
            var field = node.As<EntityField>();
            string owner = field.Owner.Name.ToString();
            if (!_fields.TryGetValue(owner, out List<EntityField>? fields))
                _fields[owner] = fields = [];
            fields.Add(field);
        }
        foreach (Element entity in Model.Elements) {
            if (IsKnown(entity.Id))
                continue;
            AddName(entity.Id);
            Entity(entity);
        }
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.EntitySubgraph)
                Subgraph(node.As<EntitySubgraph>());
        }
        foreach (SyntaxNode node in Model.Nodes)
            Statement(node);
    }

    private static string Quoted(string name) => $"\"{name}\"";

    private void Entity(Element entity) {
        if (!_related.Contains(entity.Node.Line))
            Comments(entity.Node);
        if (!_fields.TryGetValue(entity.Id, out List<EntityField>? fields))
            Code.Call(CSharpNames.Entity, Text(Decode(entity.Id)));
        else {
            Code.Open(CSharpNames.Entity, "entity", Text(Decode(entity.Id)));
            foreach (EntityField field in fields) {
                Comments(field.Node);
                string name = Text(Word(field.Name)), type = Text(Word(field.Type));
                string? comment = field.HasComment ? Text(Decode(field.Comment.Trim('"'))) : null;
                if (comment is null && field.Keys is EntityKeys.Primary or EntityKeys.Foreign && comment is null)
                    Code.Call(field.Keys == EntityKeys.Primary ? CSharpNames.PrimaryKey : CSharpNames.ForeignKey, name, type);
                else
                    Code.Call(CSharpNames.Field, name, type, field.Keys == EntityKeys.None ? null : Keys(field.Keys), field.Keys == EntityKeys.None ? Named(CSharpNames.CommentArgument, comment) : comment);
            }
            Code.Close();
        }
    }

    private static string Word(ReadOnlySpan<char> written) => Decode(written.Trim("`\""));

    private string Keys(EntityKeys keys) {
        var parts = new List<string>();
        foreach (EntityKeys key in (EntityKeys[])[EntityKeys.Primary, EntityKeys.Foreign, EntityKeys.Unique]) {
            if ((keys & key) != 0)
                parts.Add(Of(key));
        }
        return string.Join(" | ", parts);
    }

    /// <summary>A subgraph with the entities that stand in it, which are known by then.</summary>
    private void Subgraph(EntitySubgraph group) {
        Raw($"subgraph {group.Name}{(group.TitleSpan == group.NameSpan ? "" : $" [{group.Title}]")}", "The builder has no groups of entities: Raw has them.");
        foreach (Element entity in Model.Elements) {
            if (entity.Node.Parent == group.Node)
                Raw(Quoted(entity.Id));
        }
        foreach (SyntaxNode node in group.Node.Children()) {
            if (node.Kind == SyntaxKind.EntitySubgraph)
                Subgraph(node.As<EntitySubgraph>());
            else if (node.Kind == SyntaxKind.EntityDirection)
                Raw(node.Text);
        }
        Raw("end");
    }

    private void Statement(SyntaxNode node) {
        switch (node.Kind) {
            case SyntaxKind.EntityRelationship:
                Relationship(node.As<EntityRelationship>());
                break;
            case SyntaxKind.EntityDeclaration: {
                var declared = node.As<EntityDeclaration>();
                string id = declared.Name.Trim('"').ToString();
                if (declared.HasAlias)
                    Raw($"{Quoted(id)}[{declared.Alias}]", "The builder has no label for an entity beside its name: Raw has it.");
                if (ClassesOf(id, node) is { Length: > 0 } classes)
                    Raw(classes, "The builders have no call for classDef and class: Raw has them.");
                break;
            }
            default:
                TryShared(node);
                break;
        }
    }

    private void Relationship(EntityRelationship relation) {
        Comments(relation.Node);
        string source = Model.Document.Source;
        string from = relation.FromSpan.Of(source).Trim('"').ToString(), to = relation.ToSpan.Of(source).Trim('"').ToString();
        ReadOnlySpan<char> label = relation.Label.Trim('"');
        if (relation.IsFromSubgraph || relation.IsToSubgraph || IsMarkup(label) || relation.FromCardinality > EntityCardinality.OneOrMore || relation.ToCardinality > EntityCardinality.OneOrMore) {
            Raw(relation.Node.Text, "Relationship is between two entities, with plain text: Raw has the others.");
            return;
        }
        string? call = !relation.IsIdentifying ? null : (relation.FromCardinality, relation.ToCardinality) switch {
            (EntityCardinality.ExactlyOne, EntityCardinality.ExactlyOne) => CSharpNames.OneToOne,
            (EntityCardinality.ExactlyOne, EntityCardinality.ZeroOrMore) => CSharpNames.OneToMany,
            (EntityCardinality.ZeroOrMore, EntityCardinality.ExactlyOne) => CSharpNames.ManyToOne,
            (EntityCardinality.ZeroOrMore, EntityCardinality.ZeroOrMore) => CSharpNames.ManyToMany,
            _ => null,
        };
        string text = Text(Decode(label));
        if (call is not null)
            Code.Call(call, Text(Decode(from)), Text(Decode(to)), text);
        else {
            Code.Call(CSharpNames.Relationship, Text(Decode(from)), Of(relation.FromCardinality), Text(Decode(to)), Of(relation.ToCardinality), text,
                relation.IsIdentifying ? null : Named(CSharpNames.Identifying, "false"));
        }
    }
}
