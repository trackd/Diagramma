using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor;

/// <summary>A setting of a diagram, with what the source says of it (<see cref="DiagramEditor.GetSettings"/>).</summary>
public sealed class DiagramSetting {
    internal DiagramSetting(MermaidSetting setting, string value) => (Setting, Value) = (setting, value);

    /// <summary>What it is: its name, its kind, and the values it takes.</summary>
    public MermaidSetting Setting { get; }

    /// <summary>The value in the source, as it is written but without quotes; empty where the source leaves the default.</summary>
    public string Value { get; }

    /// <summary>Refuses a value that the setting does not take.</summary>
    internal static void Check(DiagramType? type, string key, string value) {
        foreach (MermaidSetting setting in MermaidNames.GetSettings(type)) {
            if (setting.Key != key)
                continue;
            if (setting.Type is MermaidSettingType.Text or MermaidSettingType.Any)
                return;
            foreach (string known in setting.Values) {
                if (known == value)
                    return;
            }
            string? refusal = setting.Type switch {
                MermaidSettingType.Boolean when value is "true" or "false" => null,
                MermaidSettingType.Boolean => "This is true or false.",
                MermaidSettingType.Choice => $"This is one of {string.Join(", ", setting.Values)}.",
                MermaidSettingType.Number when !double.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number)
                    || number < setting.Minimum || number > setting.Maximum => Range(setting.Minimum, setting.Maximum),
                MermaidSettingType.List => "This is a list; the code has room for it.",
                _ => null,
            };
            if (refusal is not null)
                throw new EditException(refusal);
            return;
        }
        throw new EditException("This type of diagram has no such setting.");
    }

    private static string Range(double least, double most) => (double.IsFinite(least), double.IsFinite(most)) switch {
        (true, true) => string.Create(CultureInfo.InvariantCulture, $"This is a number from {least} to {most}."),
        (true, false) => string.Create(CultureInfo.InvariantCulture, $"This is a number, {least} or more."),
        (false, true) => string.Create(CultureInfo.InvariantCulture, $"This is a number, {most} or less."),
        _ => "This is a number.",
    };
}
