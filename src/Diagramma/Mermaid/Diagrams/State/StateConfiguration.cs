using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.State;

/// <summary>State geometry.</summary>
internal static class StateConfiguration {
    internal static (float? WrappingWidth, float? MinNodeWidth, float? NodeSpacing, float? RankSpacing, CurveSetting Curve) StateGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        if (document.Filled<StateGeometryValues>() is not { } cache) {
            using var caching = document.CacheConfiguration();
            cache = document.Table<StateGeometryValues>();
            if (!cache.Filled) {
                cache.Items.Clear();
                Span<Setting> values = stackalloc Setting[(int)Key.Count];
                values.Clear();
                Found found = Read(document, values);
                cache.Items.Add(new(Length(document, values, Key.StateWrappingWidth), Length(document, values, Key.StateMinNodeWidth),
                    Length(document, values, Key.StateNodeSpacing), Length(document, values, Key.StateRankSpacing), StateCurve(document, found)));
                cache.Filled = true;
            }
        }
        StateGeometryValues geometry = cache.Items[0];
        return (geometry.WrappingWidth, geometry.MinNodeWidth, geometry.NodeSpacing, geometry.RankSpacing, geometry.Curve);
    }
}
