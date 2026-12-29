using System.Collections;
using System.Reflection;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Layout;

namespace Diagramma.PowerShell;

/// <summary>What <c>-Option</c> means: the library's settings for the layout, the picture, the text and charts, by their names or as an object.</summary>
internal sealed class OptionArgument {
    // They have parameters of their own, or are for the module to set.
    private static readonly string[] s_parameters = ["Theme", "Security", "Width", "AvailableWidth", "Protocol", "ForPicture"];

    internal PixelLayoutOptions Layout { get; private set; } = new();
    internal ImageOptions Image { get; private set; } = new();
    internal TextLayoutOptions Text { get; private set; } = new();
    internal ChartOptions Chart { get; private set; } = new();

    internal static OptionArgument Read(object? argument) {
        var options = new OptionArgument();
        switch (argument is null ? null : Records.Unwrap(argument)) {
            case null:
                break;
            case PixelLayoutOptions layout:
                options.Layout = Records.Copy(layout);
                break;
            case ImageOptions image:
                options.Image = Records.Copy(image);
                break;
            case TextLayoutOptions text:
                options.Text = Records.Copy(text);
                break;
            case ChartOptions chart:
                options.Chart = Records.Copy(chart);
                break;
            case IDictionary table:
                options.Set(table);
                break;
            case { } other:
                throw new SettingException("InvalidOption", $"-Option takes a hashtable, PixelLayoutOptions, ImageOptions, TextLayoutOptions or ChartOptions, not {other.GetType()}.", other);
        }
        return options;
    }

    private void Set(IDictionary table) {
        object[] records = [Layout, Image, Text, Chart];
        foreach (DictionaryEntry entry in table) {
            string key = entry.Key.ToString() ?? "";
            bool found = false;
            foreach (object record in records) {
                // A setting that two of them have, such as Culture, is one for whoever writes it.
                if (Records.Find(record.GetType(), key) is { } property && !s_parameters.Contains(property.Name)) {
                    Records.Set(record, property, entry.Value, "Option");
                    found = true;
                }
            }
            if (found)
                continue;
            if (s_parameters.Take(3).FirstOrDefault(name => name.Equals(key, StringComparison.OrdinalIgnoreCase)) is { } own)
                throw new SettingException("UnknownOptionKey", $"{own} is a parameter of its own: -{own}.", key);
            string[] known = [.. records.SelectMany(record => Records.Keys(record.GetType())).Distinct().Except(s_parameters).Order(StringComparer.Ordinal)];
            throw new SettingException("UnknownOptionKey", Names.Unknown("-Option", key, known), key);
        }
    }
}
