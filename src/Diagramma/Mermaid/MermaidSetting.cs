namespace Diagramma.Mermaid;

/// <summary>What the value of a <see cref="MermaidSetting"/> is.</summary>
public enum MermaidSettingType {
    /// <summary>Mermaid does not say, or takes several.</summary>
    Any,
    /// <summary>A text.</summary>
    Text,
    /// <summary>A number, between <see cref="MermaidSetting.Minimum"/> and <see cref="MermaidSetting.Maximum"/>.</summary>
    Number,
    /// <summary><c>true</c> or <c>false</c>.</summary>
    Boolean,
    /// <summary>One of <see cref="MermaidSetting.Values"/>.</summary>
    Choice,
    /// <summary>A list, or settings of its own.</summary>
    List,
}

/// <summary>A setting that a diagram can have in the <c>config:</c> at its top (<see cref="MermaidNames.GetSettings"/>).</summary>
public sealed class MermaidSetting {
    internal MermaidSetting(string key, MermaidSettingType type, IReadOnlyList<string> values, double minimum, double maximum, string? usual) {
        (Key, Type, Values, Minimum, Maximum, Default) = (key, type, values, minimum, maximum, usual);
    }

    /// <summary>Its name, with a dot between the parts: <c>flowchart.nodeSpacing</c>.</summary>
    public string Key { get; }

    /// <summary>What its value is.</summary>
    public MermaidSettingType Type { get; }

    /// <summary>The values that have a name: all there are for a <see cref="MermaidSettingType.Choice"/>, and those beside its own kind for another type.</summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>The smallest number it takes; negative infinity without one.</summary>
    public double Minimum { get; }

    /// <summary>The largest number it takes; infinity without one.</summary>
    public double Maximum { get; }

    /// <summary>The value it has when nobody sets it, as Mermaid 13's schema says; null when that does not say.</summary>
    public string? Default { get; }
}
