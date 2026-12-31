using Diagramma.Charts;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Guide;

/// <summary>The charts of docs/guide/gallery-charts.md. They stand apart from the tests, because the program that draws the pictures has them too.</summary>
internal static class GalleryCharts {
    /// <summary>Each chart by the name of its picture, with the size it is drawn at.</summary>
    internal static readonly Dictionary<string, (Func<ChartModel> Chart, int Width, int Height)> All = new() {
        ["chart-line"] = (Line, 640, 320),
        ["chart-area"] = (Area, 640, 320),
        ["chart-bars"] = (Bars, 640, 320),
        ["chart-stacked"] = (Stacked, 640, 320),
        ["chart-horizontal"] = (Horizontal, 640, 280),
        ["chart-step"] = (Step, 640, 280),
        ["chart-scatter"] = (Scatter, 640, 340),
        ["chart-histogram"] = (Histogram, 640, 300),
        ["chart-pie"] = (Pie, 520, 320),
        ["chart-mixed"] = (Mixed, 640, 320),
        ["chart-sparkline"] = (Sparkline, 240, 60),
    };

    private static ChartModel Line() {
        // example: GalleryLine
        var chart = new ChartModel { Title = "Visitors per month" };
        chart.XAxis.Categories = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug"];
        chart.YAxis.Minimum = 0;
        chart.Add(ChartKind.Line, "this year", [4200, 4650, 5100, 5900, 6400, 6100, 7200, 7900]);
        chart.Add(ChartKind.Line, "last year", [3100, 3300, 3700, 3600, 4100, 4300, 4200, 4800]);
        // end
        return chart;
    }

    private static ChartModel Area() {
        // example: GalleryArea
        var chart = new ChartModel { Title = "Memory in use" };
        chart.XAxis.Categories = ["08:00", "09:00", "10:00", "11:00", "12:00", "13:00", "14:00", "15:00"];
        chart.YAxis.Unit = "GB";
        chart.Add(ChartKind.Area, null, [2.1, 3.4, 5.2, 5.8, 4.1, 5.5, 6.7, 6.2]);
        // end
        return chart;
    }

    private static ChartModel Bars() {
        // example: GalleryBars
        var chart = new ChartModel { Title = "Orders per quarter" };
        chart.XAxis.Categories = ["Q1", "Q2", "Q3", "Q4"];
        chart.Add(ChartKind.Bars, "web", [320, 410, 380, 560]);
        chart.Add(ChartKind.Bars, "phone app", [140, 220, 310, 470]);
        // end
        return chart;
    }

    private static ChartModel Stacked() {
        // example: GalleryStacked
        var chart = new ChartModel { Title = "Tests per build", Stacking = ChartStacking.Stacked };
        chart.XAxis.Categories = ["101", "102", "103", "104", "105", "106"];
        chart.Add(ChartKind.Bars, "passed", [410, 425, 398, 440, 452, 460]);
        chart.Add(ChartKind.Bars, "skipped", [30, 28, 28, 20, 14, 12]);
        chart.Add(ChartKind.Bars, "failed", [12, 4, 41, 9, 3, 0]);
        // end
        return chart;
    }

    private static ChartModel Horizontal() {
        // example: GalleryHorizontal
        var chart = new ChartModel { Title = "Time to build", Horizontal = true };
        chart.XAxis.Categories = ["Library", "Command line", "Editor", "Tests"];
        chart.YAxis.Unit = "s";
        chart.Add(ChartKind.Bars, null, [14, 6, 22, 31]);
        // end
        return chart;
    }

    private static ChartModel Step() {
        // example: GalleryStep
        var chart = new ChartModel { Title = "Servers running" };
        chart.XAxis.Title = "Hour of the day";
        chart.YAxis.Minimum = 0;
        chart.Add(ChartKind.Step, null, [0, 6, 8, 12, 14, 18, 22, 24], [2, 3, 5, 8, 6, 4, 2, 2]);
        // end
        return chart;
    }

    private static ChartModel Scatter() {
        // example: GalleryScatter
        var chart = new ChartModel { Title = "Size and time of 16 downloads" };
        chart.XAxis.Title = "Megabytes";
        chart.YAxis.Title = "Seconds";
        chart.Add(ChartKind.Scatter, "cable", [12, 25, 38, 47, 60, 72, 85, 96], [1.1, 2.0, 3.2, 3.6, 5.1, 5.6, 7.2, 7.7]);
        chart.Add(ChartKind.Scatter, "wireless", [10, 22, 35, 44, 58, 70, 82, 94], [2.4, 3.1, 6.0, 5.2, 9.4, 8.1, 12.6, 11.9]);
        // end
        return chart;
    }

    private static ChartModel Histogram() {
        // example: GalleryHistogram
        var chart = new ChartModel { Title = "How long 40 requests took" };
        chart.XAxis.Unit = "ms";
        chart.Add(ChartKind.Histogram, null, [
            12, 18, 21, 23, 25, 26, 28, 29, 31, 31, 32, 33, 34, 34, 35, 36, 36, 37, 38, 39,
            40, 41, 41, 42, 43, 44, 45, 47, 48, 50, 52, 54, 57, 59, 63, 66, 71, 78, 86, 97,
        ]);
        // end
        return chart;
    }

    private static ChartModel Pie() {
        // example: GalleryDataPie
        ChartModel chart = ChartModel.Pie(["Paid", "Open", "Late", "Returned"], [64, 21, 9, 6], "Invoices");
        // end
        return chart;
    }

    private static ChartModel Mixed() {
        // example: GalleryMixed
        var chart = new ChartModel { Title = "Rain, and the average" };
        chart.XAxis.Categories = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
        chart.YAxis.Unit = "mm";
        chart.Add(ChartKind.Bars, "rain", [4, 0, 11, 7, 2, 0, 9]);
        chart.Add(ChartKind.Line, "average", [5, 5, 5, 5, 5, 5, 5]);
        // end
        return chart;
    }

    private static ChartModel Sparkline() {
        // example: GallerySparkline
        var chart = new ChartModel { ShowAxes = false, ShowLegend = false };
        chart.Add(ChartKind.Line, null, [5, 6, 4, 7, 8, 6, 9, 12, 10, 13, 12, 15]);
        // end
        return chart;
    }
}
