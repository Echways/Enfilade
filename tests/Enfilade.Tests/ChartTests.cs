using System.Globalization;
using MudBlazor;

namespace Enfilade.Tests;

public class ChartTests : PanelContext
{
    [Fact]
    public void RendersAllHourlyReadingsInAccessibleDetailsTable()
    {
        var at = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var firstValue = 1.25;
        var cut = Render<Chart>(p => p
            .Add(c => c.Trends, [new Trend("A", [new Reading(at, firstValue), new Reading(at.AddHours(24), 2.5)])])
            .Add(c => c.Step, Period.Hour));

        var rows = cut.FindAll("details table tbody tr");

        Assert.Equal(25, rows.Count);
        Assert.Equal(at.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), rows[0].QuerySelector("th")!.TextContent);
        Assert.Equal(at.AddHours(24).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), rows[^1].QuerySelector("th")!.TextContent);
        Assert.NotEqual(rows[0].QuerySelector("th")!.TextContent, rows[^1].QuerySelector("th")!.TextContent);
        Assert.Equal(firstValue.ToString("R", CultureInfo.CurrentCulture), rows[0].QuerySelector("td")!.TextContent);
    }

    [Fact]
    public void Month_labels_use_one_calendar_when_the_first_start_is_out_of_range()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            var culture = new CultureInfo("ar-SA", false);
            var calendar = new UmAlQuraCalendar();
            culture.DateTimeFormat.Calendar = calendar;
            CultureInfo.CurrentCulture = culture;
            var min = calendar.MinSupportedDateTime;
            var start = new DateTime(min.Year, min.Month, 1);
            Assert.True(start < min);

            string[] Labels(params DateTime[] dates)
            {
                var readings = dates.Select(date => new Reading(
                    new DateTimeOffset(date, TimeSpan.Zero).AddHours(6), 1)).ToArray();
                var chart = Render<Chart>(parameters => parameters
                    .Add(chart => chart.Trends, [new Trend("A", readings)])
                    .Add(chart => chart.Step, Period.Month));
                return chart.FindComponent<MudChart<double>>().Instance.ChartLabels;
            }

            var next = start.AddMonths(1);
            var first = start.ToString("MMM yyyy", CultureInfo.InvariantCulture);
            var second = next.ToString("MMM yyyy", CultureInfo.InvariantCulture);
            Assert.Equal([first], Labels(min));
            Assert.Equal([first, second], Labels(min, next.AddDays(14)));
            Assert.Equal([next.ToString("MMM yyyy", culture)], Labels(next.AddDays(14)));
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public void Excessive_hour_range_shows_a_controlled_message()
    {
        var first = Reading(1, 1);
        var last = first with { At = first.At.AddDays(365) };
        var chart = Render<Chart>(parameters => parameters
            .Add(chart => chart.Trends, [new Trend("A", [first, last])])
            .Add(chart => chart.Step, Period.Hour));

        Assert.Empty(chart.FindComponents<MudChart<double>>());
        var message = chart.Find("[role='status']").TextContent;
        Assert.Contains(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? "шаг" : "interval", message);
    }

    [Fact]
    public void Chart_renders_one_series_per_trend_with_labels()
    {
        var orders = new Trend("Заказы", [Reading(1, 4), Reading(3, 6)]);
        var refunds = new Trend("Возвраты", [Reading(2, 1)]);

        var chart = Render<Chart>(parameters => parameters.Add(chart => chart.Trends, [orders, refunds]));

        var mud = chart.FindComponent<MudChart<double>>().Instance;
        Assert.Equal(["Заказы", "Возвраты"], mud.ChartSeries.Select(series => series.Name));
        Assert.Equal([4.0, 0.0, 6.0], mud.ChartSeries[0].Data.Values);
        Assert.Equal(
            Enumerable.Range(1, 3).Select(day => new DateTime(2026, 10, day).ToString("d MMM", CultureInfo.CurrentCulture)),
            mud.ChartLabels);
        Assert.Equal(ChartType.Line, mud.ChartType);
    }

    [Fact]
    public void Bars_and_months_change_the_kind_and_labels()
    {
        var chart = Render<Chart>(parameters => parameters
            .Add(chart => chart.Trends, [new Trend("Заказы", [Reading(1, 4)])])
            .Add(chart => chart.Kind, ChartKind.Bars)
            .Add(chart => chart.Step, Period.Month));

        var mud = chart.FindComponent<MudChart<double>>().Instance;
        Assert.Equal(ChartType.Bar, mud.ChartType);
        Assert.Equal([new DateTime(2026, 10, 1).ToString("MMM yyyy", CultureInfo.CurrentCulture)], mud.ChartLabels);
    }

    [Fact]
    public void Long_axes_keep_only_every_few_labels_so_they_stay_readable()
    {
        var readings = Enumerable.Range(1, 30).Select(day => Reading(day, day)).ToList();

        var chart = Render<Chart>(parameters => parameters.Add(chart => chart.Trends, [new Trend("Заказы", readings)]));

        var mud = chart.FindComponent<MudChart<double>>().Instance;
        Assert.Equal(30, mud.ChartLabels.Length);
        Assert.Equal(10, mud.ChartLabels.Count(label => label.Length > 0));
        Assert.Equal(new DateTime(2026, 10, 1).ToString("d MMM", CultureInfo.CurrentCulture), mud.ChartLabels[0]);
        Assert.Equal("", mud.ChartLabels[1]);
    }

    private static Reading Reading(int day, double value) => new(new DateTimeOffset(2026, 10, day, 12, 0, 0, TimeSpan.Zero), value);
}
