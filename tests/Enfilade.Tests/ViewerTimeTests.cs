using Microsoft.Extensions.Options;

namespace Enfilade.Tests;

public class ViewerTimeTests
{
    private readonly ViewerTime _berlin = Settled("Europe/Berlin");

    [Theory]
    [InlineData("Europe/Berlin", true)]
    [InlineData("America/New_York", false)]
    public void Utc_boundary_preserves_the_last_representable_tick(string zone, bool minimum)
    {
        var time = Settled(zone);
        var edge = minimum ? DateTimeOffset.MinValue : DateTimeOffset.MaxValue;
        var offset = time.Zone.GetUtcOffset(edge);
        Assert.True(minimum ? offset > TimeSpan.Zero : offset < TimeSpan.Zero);
        var wall = edge.UtcDateTime.Add(offset);

        Assert.Equal(edge, time.FromViewer(wall));
        Assert.Throws<ArgumentOutOfRangeException>(() => time.FromViewer(wall.AddTicks(minimum ? -1 : 1)));
    }

    [Fact]
    public void Lord_Howe_has_a_half_hour_gap_and_overlap()
    {
        var time = Settled("Australia/Lord_Howe");
        var gap = new DateTime(2026, 10, 4, 2, 15, 0);
        var fold = new DateTime(2026, 4, 5, 1, 45, 0);
        Assert.True(time.Zone.IsInvalidTime(gap));
        Assert.True(time.Zone.IsAmbiguousTime(fold));

        var stored = time.FromViewer(gap);
        Assert.Equal(new DateTimeOffset(2026, 10, 3, 15, 45, 0, TimeSpan.Zero), stored);
        Assert.Equal(new DateTime(2026, 10, 4, 2, 45, 0), time.ToViewer(stored));
        Assert.Equal(new DateTimeOffset(2026, 4, 4, 15, 15, 0, TimeSpan.Zero), time.FromViewer(fold));
    }

    [Fact]
    public void Viewer_sees_wall_clock_time() =>
        Assert.Equal(new DateTime(2026, 7, 1, 12, 0, 0), _berlin.ToViewer(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void Entered_time_is_stored_in_utc()
    {
        var stored = _berlin.FromViewer(new DateTime(2026, 7, 1, 12, 0, 0));

        Assert.Equal(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero), stored);
        Assert.Equal(TimeSpan.Zero, stored.Offset);
    }

    [Fact]
    public void Time_inside_the_spring_gap_moves_past_it()
    {
        var stored = _berlin.FromViewer(new DateTime(2026, 3, 29, 2, 30, 0));

        Assert.Equal(new DateTimeOffset(2026, 3, 29, 1, 30, 0, TimeSpan.Zero), stored);
        Assert.Equal(new DateTime(2026, 3, 29, 3, 30, 0), _berlin.ToViewer(stored));
    }

    [Fact]
    public void Ambiguous_autumn_time_takes_standard_time()
    {
        var stored = _berlin.FromViewer(new DateTime(2026, 10, 25, 2, 30, 0));

        Assert.Equal(new DateTimeOffset(2026, 10, 25, 1, 30, 0, TimeSpan.Zero), stored);
        Assert.Equal(new DateTime(2026, 10, 25, 2, 30, 0), _berlin.ToViewer(stored));
    }

    [Fact]
    public void Apia_uses_the_historical_standard_offset()
    {
        var time = Settled("Pacific/Apia");
        var local = new DateTime(2011, 4, 2, 3, 30, 0);
        var standard = new DateTimeOffset(2011, 4, 2, 14, 30, 0, TimeSpan.Zero);
        var daylight = standard.AddHours(-1);

        Assert.True(time.Zone.IsAmbiguousTime(local), "The time zone database must include Apia's 2011 overlap.");
        Assert.Equal(TimeSpan.FromHours(-10), time.Zone.GetUtcOffset(daylight));
        Assert.Equal(TimeSpan.FromHours(-11), time.Zone.GetUtcOffset(standard));
        Assert.True(time.Zone.IsDaylightSavingTime(daylight));
        Assert.False(time.Zone.IsDaylightSavingTime(standard));

        var stored = time.FromViewer(local);

        Assert.Equal(standard, stored);
        Assert.Equal(TimeSpan.Zero, stored.Offset);
        Assert.Equal(local, time.ToViewer(stored));
    }

    [Fact]
    public void Formats_follow_the_viewer_zone()
    {
        var moment = new DateTimeOffset(2026, 7, 1, 22, 30, 0, TimeSpan.Zero);

        Assert.Equal("2026-07-02", _berlin.Day(moment));
        Assert.Equal("2026-07-02 00:30", _berlin.Minute(moment));
        Assert.Equal("00:30", _berlin.Clock(moment));
        Assert.Equal("2026-07-02 00:30", _berlin.Of(moment));
    }

    [Fact]
    public void Configured_zone_is_known_at_once()
    {
        var time = new ViewerTime(Options.Create(new EnfiladeOptions { TimeZone = "UTC" }));

        Assert.True(time.Known);
        Assert.Equal(TimeZoneInfo.Utc, time.Zone);
    }

    [Fact]
    public void Browser_zone_settles_the_viewer()
    {
        var time = new ViewerTime(Options.Create(new EnfiladeOptions()));
        Assert.False(time.Known);

        time.Settle("Asia/Tokyo");

        Assert.True(time.Known);
        Assert.Equal(TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo").Id, time.Zone.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Mars/Olympus")]
    public void Unknown_or_missing_browser_zone_falls_back_to_utc(string? id)
    {
        var time = new ViewerTime(Options.Create(new EnfiladeOptions()));

        time.Settle(id);

        Assert.True(time.Known);
        Assert.Equal(TimeZoneInfo.Utc, time.Zone);
    }

    private static ViewerTime Settled(string zone)
    {
        var time = new ViewerTime(Options.Create(new EnfiladeOptions()));
        time.Settle(zone);
        return time;
    }
}
