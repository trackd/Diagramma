using System.Collections;
using System.Reflection;

namespace Diagramma.Tests.Layout;

/// <summary>The precomputed built-in themes (<see cref="ThemeTable"/>) against the derivation they stand for.</summary>
public sealed class ThemeTableTests {
    [Fact]
    public void Default_EqualsTheDerivedDefault() {
        DiagramTheme derived = ThemeVariables.Derive("default", null, mermaid13: false, deriveJourney: true)!;
        Assert.Empty(Differences(DiagramTheme.Classic, derived));
    }

    [Fact]
    public void Mermaid13_EqualsTheDerivedModernPalette() {
        DiagramTheme classic = ThemeVariables.Derive("default", null, mermaid13: false, deriveJourney: true)!;
        Assert.Empty(Differences(DiagramTheme.Mermaid13, ThemeVariables.DeriveMermaid13(classic)));
    }

    [Fact]
    public void BuiltInThemes_PassValidation() {
        DiagramTheme.Classic.Check();
        DiagramTheme.Mermaid13.Check();
    }

    [Fact]
    public void Calculate_ReturnsThePrecomputedDefault() {
        Assert.Same(DiagramTheme.Classic, ThemeVariables.Calculate("default"));
        Assert.Same(DiagramTheme.Classic, DiagramTheme.FromMermaid("default"));
        Assert.NotSame(DiagramTheme.Classic, ThemeVariables.Calculate("default", new Dictionary<string, string> { ["primaryColor"] = "#ff0000" }));
    }

    [Fact]
    public void Differences_SeesAChangedColorAndList() {
        Assert.Equal(["Line"], Differences(DiagramTheme.Classic, DiagramTheme.Classic with { Line = 0x123456 }));
        Assert.Equal(["Pie[1]"], Differences(DiagramTheme.Classic, DiagramTheme.Classic with { Pie = [DiagramTheme.Classic.Pie[0], 0x123456, .. DiagramTheme.Classic.Pie.Skip(2)] }));
        Assert.Equal(["Cynefin.Backgrounds[0]"], Differences(DiagramTheme.Classic, DiagramTheme.Classic with {
            Cynefin = DiagramTheme.Classic.Cynefin with { Backgrounds = [0x123456, .. DiagramTheme.Classic.Cynefin.Backgrounds.Skip(1)] } }));
    }

    /// <summary>Every property, public or not, compared by value: lists element by element, nested theme types member by member.</summary>
    private static List<string> Differences(object expected, object actual) {
        var found = new List<string>();
        Compare(expected, actual, "", found);
        return found;
    }

    private static void Compare(object? expected, object? actual, string path, List<string> found) {
        if (expected is null || actual is null) {
            if (expected is not null || actual is not null)
                found.Add(path);
            return;
        }
        Type type = expected.GetType();
        if (type != actual.GetType()) {
            // A list may be another read-only type with the same items.
            if (expected is IEnumerable && actual is IEnumerable && expected is not string)
                CompareItems((IEnumerable)expected, (IEnumerable)actual, path, found);
            else
                found.Add(path);
            return;
        }
        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)) {
            if (!expected.Equals(actual))
                found.Add(path);
            return;
        }
        if (expected is IEnumerable items) {
            CompareItems(items, (IEnumerable)actual, path, found);
            return;
        }
        if (type.IsGenericType && type.FullName!.StartsWith("System.ValueTuple", StringComparison.Ordinal)) {
            foreach (FieldInfo field in type.GetFields())
                Compare(field.GetValue(expected), field.GetValue(actual), path + "." + field.Name, found);
            return;
        }
        PropertyInfo[] properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotEmpty(properties);
        foreach (PropertyInfo property in properties) {
            // Stored values only: a computed property (ModernDefaults, CastsShadow) follows from them, and may lead back to a theme.
            if (property.Name == "EqualityContract" || property.GetIndexParameters().Length > 0 || property.GetMethod is null || property.SetMethod is null)
                continue;
            Compare(property.GetValue(expected), property.GetValue(actual), path.Length == 0 ? property.Name : path + "." + property.Name, found);
        }
    }

    private static void CompareItems(IEnumerable expected, IEnumerable actual, string path, List<string> found) {
        object?[] left = [.. expected.Cast<object?>()], right = [.. actual.Cast<object?>()];
        if (left.Length != right.Length) {
            found.Add(path + ".Count");
            return;
        }
        for (int i = 0; i < left.Length; i++)
            Compare(left[i], right[i], $"{path}[{i}]", found);
    }
}
