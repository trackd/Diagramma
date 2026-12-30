using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid;

/// <summary>Finds the C# types that belong to a diagram of some of them: what they hold, their base classes and their interfaces.</summary>
public static class TypeGraph {
    private const string Trimmed = "Trimming cannot see which types these lead to.";

    /// <summary>These types and those that they lead to, except the types of .NET itself.</summary>
    /// <param name="types">The types to start at.</param>
    /// <returns>Each type once, the nearest first. It is found while you read, so <c>Take(50)</c> does no more work than for fifty.</returns>
    [RequiresUnreferencedCode(Trimmed)]
    public static IEnumerable<Type> From(params ReadOnlySpan<Type> types) => Walk(types.ToArray(), null, default);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="From(ReadOnlySpan{Type})"/>
    [RequiresUnreferencedCode(Trimmed)]
    public static IEnumerable<Type> From(params Type[] types) {
        ArgumentNullException.ThrowIfNull(types);
        return From(new ReadOnlySpan<Type>(types));
    }

    /// <summary>
    /// These types and those that they lead to: the types of their properties and fields, also in arrays, lists, dictionaries and other generic
    /// types of .NET, their base classes and the interfaces that they name.
    /// </summary>
    /// <param name="types">The types to start at.</param>
    /// <param name="depth">How many steps to go, also to types of .NET (the namespaces <c>System</c> and <c>Microsoft</c>); 0 gives only the types themselves. Without it, every step, but to no types of .NET.</param>
    /// <param name="members">Which members to follow, for example <c>member => member.Name != "Parent"</c>; all without it.</param>
    /// <param name="nonPublic">Whether to follow members that are not public too.</param>
    /// <returns>Each type once, the nearest first. It is found while you read. Of a generic type outside .NET, such as <c>Page&lt;Order&gt;</c>, it gives <c>Page&lt;T&gt;</c> and <c>Order</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="depth"/> is negative.</exception>
    [RequiresUnreferencedCode(Trimmed)]
    public static IEnumerable<Type> From(IEnumerable<Type> types, int? depth = null, Func<System.Reflection.MemberInfo, bool>? members = null, bool nonPublic = false) {
        ArgumentNullException.ThrowIfNull(types);
        if (depth is { } steps)
            ArgumentOutOfRangeException.ThrowIfNegative(steps, nameof(depth));
        return Walk(types, depth, new TypeMembers(members, nonPublic));
    }

    [RequiresUnreferencedCode(Trimmed)]
    private static IEnumerable<Type> Walk(IEnumerable<Type> types, int? depth, TypeMembers members) {
        var seen = new HashSet<Type>();
        var pending = new Queue<(Type Type, int Step)>();
        foreach (Type type in types) {
            ArgumentNullException.ThrowIfNull(type, nameof(types));
            if (seen.Add(type))
                pending.Enqueue((type, 0));
        }
        while (pending.TryDequeue(out (Type Type, int Step) next)) {
            yield return next.Type;
            if (next.Step == depth || next.Type.IsEnum || next.Type.IsSubclassOf(typeof(Delegate)))
                continue;
            foreach ((Type held, _) in members.Held(next.Type))
                Follow(held, next.Step + 1);
            if (TypeMembers.Base(next.Type) is { } parent)
                Follow(parent, next.Step + 1);
            foreach (Type implemented in TypeMembers.Interfaces(next.Type))
                Follow(implemented, next.Step + 1);
        }

        void Follow(Type type, int step) {
            bool isFramework = TypeMembers.IsFramework(type);
            // Its arguments are in what is held already; List<T> itself says nothing in a diagram.
            if (isFramework && (depth is null || type.IsGenericType || TypeMembers.IsPlain(type)))
                return;
            // The one definition, for a type can hold ever longer ones of itself.
            if (type.IsConstructedGenericType && !seen.Contains(type))
                type = type.GetGenericTypeDefinition();
            if (seen.Add(type))
                pending.Enqueue((type, step));
        }
    }
}
