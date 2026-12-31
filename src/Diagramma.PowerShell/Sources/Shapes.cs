using System.Collections;
using System.Reflection;
using Diagramma.Mermaid;

namespace Diagramma.PowerShell.Sources;

/// <summary>
/// How objects look, all of them together: a class for each kind of object, with its properties and their types. An object of a class says that
/// by its type and is drawn as the type itself is, so only what the class declares without a type is read; one of .NET's own classes has
/// the properties that PowerShell shows. Objects made in PowerShell, hashtables and deserialized objects say it by their values.
/// </summary>
/// <param name="reader">Says which properties count.</param>
/// <param name="isEntity">Whether it is for an entity diagram, which has no enums, delegates and static classes.</param>
/// <param name="depth">How many steps to go into what an object holds, also into objects of .NET; null for all steps, but to none of .NET.</param>
/// <param name="first">How many classes at most.</param>
/// <param name="stop">Stops the work.</param>
internal sealed class Shapes(ObjectReader reader, bool isEntity, int? depth, int first, CancellationToken stop) {
    private const int MostEntries = 1000, MostSteps = 64;

    /// <summary>What a property was seen to hold: a class of its own, or something that is only named.</summary>
    private readonly record struct Kind(string Text, Shape? Shape, bool IsMany) {
        internal string Name => (Shape?.Name ?? Text) + (IsMany ? "[]" : "");
    }

    private readonly record struct Link(Shape To, bool IsMany);

    private readonly record struct Line(Shape From, Shape To, ClassRelationKind Kind, bool IsMany);

    private sealed class Member(string name) {
        internal string Name { get; } = name;
        /// <summary>The member of a class that it is, in an entity.</summary>
        internal MemberInfo? Source { get; set; }
        /// <summary>Whether a value said more than <c>object</c>.</summary>
        internal bool IsKnown => Kinds.Count > 0 || HasEmptyList;
        internal long Seen { get; set; }
        internal bool IsOptional { get; set; }
        internal bool HasEmptyList { get; set; }
        internal List<Kind> Kinds { get; } = [];
        internal List<Link> Links { get; } = [];

        internal void Add(Kind kind) {
            if (!Kinds.Contains(kind))
                Kinds.Add(kind);
            if (kind.Shape is { } shape)
                Add(new Link(shape, kind.IsMany));
        }

        internal void Add(Link link) {
            if (!Links.Contains(link))
                Links.Add(link);
        }

        internal bool IsOptionalOf(Shape shape) => IsOptional || Seen < shape.Seen;

        internal string TypeIn(Shape shape) {
            string[] names = [.. Kinds.Select(kind => kind.Name).Distinct(StringComparer.Ordinal)];
            // Two kinds can be told; more say no more than that it is anything.
            return names.Length == 2 ? $"{names[0]} | {names[1]}{(IsOptionalOf(shape) ? " | null" : "")}"
                : (names.Length == 1 ? names[0] : names.Length == 0 && HasEmptyList ? "object[]" : "object") + (IsOptionalOf(shape) ? "?" : "");
        }
    }

    private sealed class Shape(string? full, string name, string path) {
        /// <summary>The class that is drawn as itself; null for .NET's own and for objects without a type.</summary>
        internal Type? Own { get; set; }
        /// <summary>The type's whole name, or null for an object that says no type.</summary>
        internal string? Full { get; } = full;
        internal string Name { get; set; } = name;
        /// <summary>The properties that lead to it.</summary>
        internal string Path { get; } = path;
        internal long Seen { get; set; }
        /// <summary>The properties of one of .NET's types whose values have to be read, for the type says no more than <c>object</c>; null for other objects.</summary>
        internal string[]? Unsaid { get; set; }
        internal List<Member> Members { get; } = [];
        internal void Clear() {
            Members.Clear();
            _byName.Clear();
        }

        internal void Put(Member member) {
            if (_byName.TryAdd(member.Name, member))
                Members.Add(member);
        }

        private readonly Dictionary<string, Member> _byName = new(StringComparer.OrdinalIgnoreCase);

        internal Member Member(string name) {
            if (!_byName.TryGetValue(name, out Member? member)) {
                _byName.Add(name, member = new(name));
                Members.Add(member);
            }
            return member;
        }

        internal bool HasSameMembers(Shape other) => Members.Count == other.Members.Count && Members.TrueForAll(member => other._byName.ContainsKey(member.Name));
    }

    /// <summary>The objects around the one that is being read, so that one that holds itself does not go on for ever.</summary>
    private sealed record Around(Shape Shape, string? Property, object Item, int Step, Around? Outer) {
        internal bool Holds(object item) => ReferenceEquals(Item, item) || Outer?.Holds(item) == true;

        // The children of children are the same kind of thing.
        internal Shape? Above(string property) => Property is null ? null : Property.Equals(property, StringComparison.OrdinalIgnoreCase) ? Shape : Outer?.Above(property);
    }

    private readonly Dictionary<string, Shape> _known = new(StringComparer.Ordinal);
    private readonly HashSet<string> _leftOut = new(StringComparer.Ordinal);
    private readonly HashSet<Type> _declared = [];
    private readonly Dictionary<Type, Shape> _types = [];
    // What was read of the members that a class declares without a type, and which those are.
    private readonly Dictionary<MemberInfo, Member> _read = [];
    private readonly Dictionary<Type, MemberInfo[]> _untyped = [];
    private readonly TypeMembers _choice = reader.Choice;
    private readonly Queue<(Type Type, Shape Shape, int Step)> _pending = new();
    private List<Shape> _order = [];

    /// <summary>How many kinds of object there were beyond the most.</summary>
    internal int LeftOut => _leftOut.Count;

    internal void Add(PSObject[] items) {
        foreach (PSObject item in items)
            Read(item, null, null);
        // The types that a type leads to, the nearest first and in the order of TypeGraph.
        while (_pending.TryDequeue(out (Type Type, Shape Shape, int Step) next)) {
            stop.ThrowIfCancellationRequested();
            if (next.Shape.Own != next.Type) {
                Declare(next.Type, next.Shape, next.Step);
                continue;
            }
            if (next.Type.IsEnum || next.Type.IsSubclassOf(typeof(Delegate)))
                continue;
            foreach ((Type held, _) in _choice.Held(next.Type))
                Follow(held, next.Step);
            if (TypeMembers.Base(next.Type) is { } parent)
                Follow(parent, next.Step);
            foreach (Type implemented in TypeMembers.Interfaces(next.Type))
                Follow(implemented, next.Step);
        }
    }

    /// <summary>The class of a type that another one leads to; null if it is not drawn.</summary>
    private Shape? Follow(Type type, int step) {
        if (Known(type) is { } known)
            return known;
        if (step >= (depth ?? MostSteps) || (type.FullName is null && !type.IsGenericType) || TypeMembers.IsPlain(type)
            || (TypeMembers.IsFramework(type) && (depth is null || type.IsGenericType))
            || (isEntity && (type.IsEnum || type.IsSubclassOf(typeof(Delegate)) || (type.IsAbstract && type.IsSealed)))) {
            return null;
        }
        // The one definition, for a type can hold ever longer ones of itself.
        return Open(type.IsConstructedGenericType ? type.GetGenericTypeDefinition() : type, step + 1);
    }

    private Shape? Known(Type type) =>
        _types.GetValueOrDefault(type) ?? (type.IsConstructedGenericType ? _types.GetValueOrDefault(type.GetGenericTypeDefinition()) : null);

    private Shape? Open(Type type, int step) {
        if (_types.TryGetValue(type, out Shape? known))
            return known;
        if (Open("type " + type.FullName, type.FullName, TypeNames.Of(type), TypeNames.Full(type)) is not { } shape)
            return null;
        _types.Add(type, shape);
        if (type.IsEnum || !TypeMembers.IsFramework(type))
            shape.Own ??= type;
        if (shape.Own == type || _declared.Add(type))
            _pending.Enqueue((type, shape, step));
        return shape;
    }

    private Shape? Open(string key, string? full, string name, string path) {
        if (_known.TryGetValue(key, out Shape? shape))
            return shape;
        if (_order.Count == first) {
            _leftOut.Add(key);
            return null;
        }
        _known.Add(key, shape = new(full, name, path));
        _order.Add(shape);
        return shape;
    }

    /// <summary>Reads one object into its class.</summary>
    private Shape? Read(PSObject item, string? property, Around? outer) {
        stop.ThrowIfCancellationRequested();
        string? full = ObjectReader.FullNameOf(item);
        Shape? shape;
        if (IsOwn(item)) {
            shape = Open(item.BaseObject.GetType(), outer is null ? 0 : outer.Step + 1);
        }
        else if (full is not null) {
            shape = Open("type " + full, full, ObjectReader.NameOf(item)!, full);
        }
        else if (property is null) {
            shape = Open("", null, "Object", "Object");
        }
        else if (outer!.Above(property) is { } above) {
            shape = above;
        }
        else {
            string path = outer.Property is null && outer.Shape.Full is null ? property : $"{outer.Shape.Path}.{property}";
            shape = Open("path " + path, null, property, path);
        }
        object self = item.BaseObject is PSCustomObject ? item : item.BaseObject;
        if (shape is null || outer?.Holds(self) == true)
            return shape;
        var here = new Around(shape, property, self, outer is null ? 0 : outer.Step + 1, outer);
        shape.Seen++;
        if (IsOwn(item)) {
            foreach (MemberInfo member in Untyped(item.BaseObject.GetType())) {
                if (item.Properties[member.Name] is not { } found)
                    continue;
                if (!_read.TryGetValue(member, out Member? into))
                    _read.Add(member, into = new(member.Name));
                Value(into, new ObjectMember(member.Name, found, null), here);
                // Every object of the type has it.
                into.Seen = long.MaxValue - MostEntries;
            }
            foreach (PSPropertyInfo added in reader.Added(item)) {
                Member into = shape.Member(added.Name);
                if (added is PSNoteProperty)
                    Value(into, new ObjectMember(added.Name, added, null), here);
                else
                    Said(into, new("object", null, false));
            }
            return shape;
        }
        if (ObjectReader.IsLive(item)) {
            shape.Unsaid ??= Declare(shape, item, here.Step);
            foreach (string name in shape.Unsaid) {
                if (item.Properties[name] is { } found)
                    Value(shape.Member(name), new ObjectMember(name, found, null), here);
            }
            return shape;
        }
        foreach (ObjectMember member in reader.Members(item))
            Value(shape.Member(member.Name), member, here);
        return shape;
    }

    private static bool IsOwn(PSObject item) => ObjectReader.IsLive(item) && !TypeMembers.IsFramework(item.BaseObject.GetType());

    /// <summary>The members that say no more than <c>object</c>, those of the base classes too.</summary>
    private MemberInfo[] Untyped(Type type) {
        if (!_untyped.TryGetValue(type, out MemberInfo[]? members)) {
            _untyped.Add(type, members = [.. ObjectReader.Declared(type).Where(member => TypeOf(member) == typeof(object) && reader.Wants(member))
                .Select(member => member.ReflectedType == member.DeclaringType ? member : ObjectReader.Find(member.DeclaringType!, member.Name)!)]);
        }

        return members;
    }

    private void Value(Member into, ObjectMember member, Around here) {
        into.Seen++;
        object? value = member.Read(out Exception? problem);
        if (problem is not null) {
            into.Add(new Kind("object", null, false));
            return;
        }
        if (value is null or DBNull or PSObject { BaseObject: DBNull }) {
            into.IsOptional = true;
            return;
        }
        var item = PSObject.AsPSObject(value);
        if (!ObjectReader.IsList(item.BaseObject) || HeldBy(item.BaseObject.GetType()) is not null) {
            into.Add(KindOf(item, into, isMany: false, here));
            return;
        }
        // A list that does not say what it holds.
        var kinds = new List<Kind>();
        foreach (object? entry in ((IEnumerable)item.BaseObject).Cast<object?>().Take(MostEntries)) {
            Kind kind = entry is null ? new("object", null, true) : KindOf(PSObject.AsPSObject(entry), into, isMany: true, here);
            if (!kinds.Contains(kind))
                kinds.Add(kind);
        }
        if (kinds.Count == 0)
            into.HasEmptyList = true;
        else if (kinds.Count > 1 && !kinds.Exists(kind => kind.Shape is not null))
            into.Add(new Kind("object", null, true));
        else
            kinds.ForEach(into.Add);
    }

    /// <summary>What a list or a table says that it holds; null if that is any object.</summary>
    private static Type? HeldBy(Type list) {
        bool isTable = typeof(IDictionary).IsAssignableFrom(list);
        Type? held = list.IsArray ? list.GetElementType() : null;
        foreach (Type implemented in held is null ? list.GetInterfaces() : []) {
            if (implemented.IsConstructedGenericType && implemented.GetGenericTypeDefinition() == (isTable ? typeof(IDictionary<,>) : typeof(IEnumerable<>)))
                held = implemented.GenericTypeArguments[^1];
        }
        return held == typeof(object) || held == typeof(PSObject) ? null : held;
    }

    private Kind KindOf(PSObject item, Member into, bool isMany, Around here) {
        object value = item.BaseObject;
        if (value is not PSCustomObject && ObjectReader.IsPlain(value))
            return new(ObjectReader.IsDeserialized(item) ? ObjectReader.NameOf(item)! : TypeNames.Of(value.GetType()), null, isMany);
        // Dictionary<string, Toy> holds toys; a hashtable and Dictionary<string, object> are objects with their keys.
        if (value is ICollection && HeldBy(value.GetType()) is not null)
            return Declared(value.GetType(), TypeNames.Of(value.GetType()), into, here.Step, isMany);
        if (ObjectReader.IsList(value))
            return new("object[]", null, isMany);
        bool isFollowed = here.Step < MostSteps && (depth is null ? !ObjectReader.IsFramework(ObjectReader.FullNameOf(item)) : here.Step < depth);
        return isFollowed && Read(item, into.Name, here) is { } shape ? new("", shape, isMany) : new(ObjectReader.NameOf(item) ?? "object", null, isMany);
    }

    /// <summary>The properties of a live object, from what its type declares. Returns those that have to be read.</summary>
    private string[] Declare(Shape shape, PSObject item, int step) {
        Type type = item.BaseObject.GetType();
        _declared.Add(type);
        var unsaid = new List<string>();
        foreach (ObjectMember member in reader.Members(item)) {
            Member into = shape.Member(member.Name);
            if (ObjectReader.Find(type, member.Name) is { } declared) {
                if (TypeOf(declared) == typeof(object))
                    unsaid.Add(member.Name);
                else
                    Say(into, declared, step);
            }
            else if (member.Property is PSNoteProperty) {
                unsaid.Add(member.Name);
            }
            // A row of a table, an XML element and a CIM instance have properties that their class knows nothing of.
            else if (member.Property is not (PSScriptProperty or PSCodeProperty) && LanguagePrimitives.TryConvertTo(member.Property!.TypeNameOfValue, out Type said) && said != typeof(object)) {
                Said(into, Declared(said, TypeNames.Of(said), into, step, isMany: false));
            }
            else {
                Said(into, new("object", null, false));
            }
        }
        return [.. unsaid];
    }

    /// <summary>The properties of a type that something was said to hold.</summary>
    private void Declare(Type type, Shape shape, int step) {
        List<MemberInfo> all = ObjectReader.Declared(type);
        if (reader.Asked is null && TypeMembers.IsFramework(type)) {
            var names = new List<string>();
            for (Type? level = type; level is not null; level = level.BaseType)
                names.Add(level.FullName!);
            MemberInfo[] shown = [.. reader.Shown(names, name => Named(name) is not null).Select(name => Named(name)!)];
            if (shown.Length > 0)
                all = [.. shown];
        }
        foreach (MemberInfo member in all.Where(reader.Wants).Take(ObjectReader.MostMembers))
            Say(shape.Member(member.Name), member, step);

        MemberInfo? Named(string name) {
            return all.Find(member => member.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static Type TypeOf(MemberInfo member) => member is PropertyInfo property ? property.PropertyType : ((FieldInfo)member).FieldType;

    private void Say(Member into, MemberInfo declared, int step) {
        string text = declared is PropertyInfo property ? TypeNames.Of(property) : TypeNames.Of((FieldInfo)declared);
        if (text.EndsWith('?')) {
            into.IsOptional = true;
            text = text[..^1];
        }
        Said(into, Declared(TypeOf(declared), text, into, step, isMany: false));
    }

    private static void Said(Member into, Kind kind) {
        // Every object of the type has it.
        into.Seen = long.MaxValue;
        into.Add(kind);
    }

    /// <summary>What a type says that it holds, with a class for each part that is not .NET's own.</summary>
    private Kind Declared(Type type, string text, Member into, int step, bool isMany) {
        foreach ((Type part, bool isPartMany) in TypeMembers.Parts(type)) {
            if (Follow(part, step) is { } shape)
                into.Add(new Link(shape, isPartMany || isMany));
        }
        return new(text, null, isMany);
    }

    /// <summary>Puts together the classes that look the same, and gives each a name of its own.</summary>
    private void Finish() {
        var instead = new Dictionary<Shape, Shape>();
        var kept = new List<Shape>();
        foreach (Shape shape in _order) {
            // An address of an order and one of a customer.
            if (shape.Full is null && kept.Find(other => other.Full is null && other.Name.Equals(shape.Name, StringComparison.OrdinalIgnoreCase) && other.HasSameMembers(shape)) is { } same) {
                instead.Add(shape, same);
                same.Seen += shape.Seen;
                foreach (Member member in shape.Members) {
                    Member into = same.Member(member.Name);
                    into.Seen += member.Seen;
                    into.IsOptional |= member.IsOptional;
                    into.HasEmptyList |= member.HasEmptyList;
                    member.Kinds.ForEach(into.Add);
                    member.Links.ForEach(into.Add);
                }
            }
            else {
                kept.Add(shape);
            }
        }
        if (instead.Count > 0) {
            foreach (Member member in kept.SelectMany(shape => shape.Members).Concat(_read.Values)) {
                Kind[] kinds = [.. member.Kinds.Select(kind => kind.Shape is { } old && instead.TryGetValue(old, out Shape? now) ? kind with { Shape = now } : kind)];
                Link[] links = [.. member.Links.Select(link => instead.TryGetValue(link.To, out Shape? now) ? link with { To = now } : link)];
                member.Kinds.Clear();
                member.Links.Clear();
                Array.ForEach(kinds, member.Add);
                Array.ForEach(links, member.Add);
            }
        }
        _order = kept;
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (Shape shape in kept) {
            string name = shape.Name;
            if (taken.Contains(name))
                name = shape.Path;
            for (int i = 2; !taken.Add(name); i++)
                name = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{shape.Path} {i}");
            shape.Name = name;
        }
    }

    internal void Draw(ClassDiagramBuilder builder) {
        Finish();
        foreach (Shape shape in _order) {
            Member[] members = [.. shape.Members.Where(member => shape.Own is null || ObjectReader.Find(shape.Own, member.Name) is null)];
            if (shape.Own is { IsEnum: true } values) {
                builder.Enumeration(shape.Name, Enum.GetNames(values));
            }
            else if (shape.Own is null && members.Length == 0) {
                builder.Class(shape.Name);
            }
            else {
                builder.Class(shape.Name, into => {
                    if (shape.Own is { } type)
                        ClassMembers.Add(into, type, _choice, member => _read.GetValueOrDefault(member) is { IsKnown: true } read ? read.TypeIn(shape) : null);
                    Array.ForEach(members, member => into.Attribute(member.Name, member.TypeIn(shape)));
                });
            }
        }
        // In the order of ClassDiagramBuilder.Types: with a class come its lines to those before it, and then theirs to it.
        var place = new Dictionary<Shape, int>();
        foreach (Shape shape in _order)
            place.Add(shape, place.Count);
        foreach (Line line in _order.SelectMany(Lines).Select((line, i) => (Line: line, From: place[line.From], To: place[line.To], At: i))
            .OrderBy(static line => Math.Max(line.From, line.To)).ThenBy(static line => line.To > line.From).ThenBy(static line => line.At).Select(static line => line.Line)) {
            builder.Relation(line.From.Name, line.To.Name, kind: line.Kind, toCount: line.IsMany ? "*" : null);
        }
    }

    private List<Line> Lines(Shape shape) {
        var lines = new List<Line>();
        IEnumerable<Member> members = shape.Members;
        if (shape.Own is { } type) {
            if (TypeMembers.Base(type) is { } parent)
                Relate(parent, ClassRelationKind.Inheritance);
            foreach (Type implemented in TypeMembers.Interfaces(type))
                Relate(implemented, type.IsInterface ? ClassRelationKind.Inheritance : ClassRelationKind.Implementation);
            if (!type.IsEnum) {
                foreach ((Type held, bool isMany) in _choice.Held(type))
                    Relate(held, ClassRelationKind.Association, isMany);
            }
            members = _read.Where(read => read.Key.DeclaringType == type).Select(read => read.Value).Concat(members);
        }
        foreach (Link link in members.SelectMany(member => member.Links).Distinct()) {
            // A list of pets and a pet beside it are one line.
            if (shape.Own is null || !lines.Exists(line => line.To == link.To && line.Kind == ClassRelationKind.Association))
                lines.Add(new(shape, link.To, ClassRelationKind.Association, link.IsMany));
        }
        return lines;

        void Relate(Type to, ClassRelationKind kind, bool isMany = false) {
            if (Known(to) is { } known)
                lines.Add(new(shape, known, kind, isMany));
        }
    }

    /// <summary>The columns of a class as an entity has them: those of a base class that is not drawn first.</summary>
    private void Columns(Shape shape, Type type) {
        var levels = new Stack<Type>();
        for (Type? level = type; level is not null && (level == type || Known(level) is null); level = TypeMembers.Base(level))
            levels.Push(level);
        Member[] added = [.. shape.Members];
        shape.Clear();
        foreach (Type level in levels) {
            foreach (MemberInfo member in _choice.Columns(level)) {
                Member into = shape.Member(member.Name);
                if (_read.GetValueOrDefault(member) is { IsKnown: true } read) {
                    read.Kinds.ForEach(into.Add);
                    read.Links.ForEach(into.Add);
                    into.IsOptional = read.IsOptional;
                    into.HasEmptyList = read.HasEmptyList;
                    into.Seen = long.MaxValue;
                    continue;
                }
                string text = member is PropertyInfo property ? TypeNames.Of(property) : TypeNames.Of((FieldInfo)member);
                into.IsOptional = text.EndsWith('?');
                Said(into, new(into.IsOptional ? text[..^1] : text, null, false));
                foreach ((Type part, bool isMany) in TypeMembers.Parts(TypeOf(member))) {
                    if (Known(part) is { } to)
                        into.Add(new Link(to, isMany));
                }
                into.Source = member;
            }
        }
        foreach (Member member in added.Where(member => ObjectReader.Find(type, member.Name) is null))
            shape.Put(member);
    }

    internal void Draw(EntityDiagramBuilder builder) {
        Finish();
        foreach (Shape shape in _order) {
            if (shape.Own is { } type)
                Columns(shape, type);
        }
        // An interface that nothing holds is no entity.
        _order.RemoveAll(shape => shape.Own is { IsInterface: true } && !_order.Exists(other => other.Members.Exists(member => member.Links.Exists(link => link.To == shape))));
        var lines = new List<(Shape From, Member Member, Link Link)>();
        foreach (Shape shape in _order) {
            // A line says it already.
            Member[] fields = [.. shape.Members.Where(member => member.Links.Count == 0)];
            lines.AddRange(shape.Members.SelectMany(member => member.Links, (member, link) => (shape, member, link)));
            if (fields.Length == 0) {
                builder.Entity(shape.Name);
                continue;
            }
            Member?[] keys = shape.Own is { } type ? [.. TypeMembers.Keys(type, [.. fields.Where(member => member.Source is not null).Select(member => member.Source!)]).Select(key => Array.Find(fields, member => member.Source == key))]
                : [Array.Find(fields, member => member.Name.Equals("Id", StringComparison.OrdinalIgnoreCase))
                ?? Array.Find(fields, member => member.Name.Equals(shape.Name + "Id", StringComparison.OrdinalIgnoreCase))];
            builder.Entity(shape.Name, into => {
                foreach (Member member in fields) {
                    // CustomerId beside a property Customer.
                    bool isForeign = member.Name.EndsWith("Id", StringComparison.OrdinalIgnoreCase)
                        && shape.Members.Exists(other => other.Links.Exists(link => !link.IsMany) && member.Name.AsSpan(0, member.Name.Length - 2).Equals(other.Name, StringComparison.OrdinalIgnoreCase));
                    into.Field(member.Name, member.TypeIn(shape), (Array.IndexOf(keys, member) >= 0 ? EntityKeys.Primary : EntityKeys.None) | (isForeign ? EntityKeys.Foreign : EntityKeys.None));
                }
            });
        }
        foreach (Shape shape in _order) {
            Type? parent = shape.Own is null ? null : TypeMembers.Base(shape.Own);
            while (parent is not null && Known(parent) is null)
                parent = TypeMembers.Base(parent);
            if (parent is not null)
                builder.Relation(shape.Name, EntityCardinality.ZeroOrOne, Known(parent)!.Name, EntityCardinality.ExactlyOne, "is a");
        }
        var drawn = new HashSet<(Shape, Member, Link)>();
        foreach ((Shape From, Member Member, Link Link) line in lines) {
            if (!drawn.Add(line))
                continue;
            (Shape from, Member member, Link link) = line;
            // An owner's pets and a pet's owner are one line, if there is no other between the two.
            List<(Shape From, Member Member, Link Link)> ways = lines.FindAll(other => other.From == from && other.Link.To == link.To);
            List<(Shape From, Member Member, Link Link)> backs = lines.FindAll(other => other.From == link.To && other.Link.To == from);
            if (from != link.To && ways.Count == 1 && backs.Count == 1) {
                drawn.Add(backs[0]);
                if (backs[0].Link.IsMany && !link.IsMany)
                    ((from, member, link), backs[0]) = (backs[0], line);
                builder.Relation(from.Name, End(backs[0].From, backs[0].Member, backs[0].Link), link.To.Name, End(from, member, link), member.Name);
            }
            else {
                builder.Relation(from.Name, link.IsMany ? EntityCardinality.ExactlyOne : EntityCardinality.ZeroOrMore, link.To.Name, End(from, member, link), member.Name);
            }
        }

        static EntityCardinality End(Shape from, Member member, Link link) {
            return link.IsMany ? EntityCardinality.ZeroOrMore : member.IsOptionalOf(from) ? EntityCardinality.ZeroOrOne : EntityCardinality.ExactlyOne;
        }
    }
}
