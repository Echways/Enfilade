namespace Enfilade.Tests;

public class BucketsTests
{
    [Theory]
    [InlineData(Period.Hour)]
    [InlineData(Period.Day)]
    [InlineData(Period.Week)]
    [InlineData(Period.Month)]
    public void Budget_includes_both_ends_and_readings_outside_the_bounds(Period step)
    {
        var start = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset At(int index) => step switch
        {
            Period.Hour => start.AddHours(index),
            Period.Week => start.AddDays(7 * index),
            Period.Month => start.AddMonths(index),
            _ => start.AddDays(index),
        };

        var last = At(Buckets.MaxBuckets - 1);
        var trend = new Trend("A", [new Reading(last, 2), new Reading(start, 3), new Reading(start, 4)]);
        var result = Buckets.Of([trend], step, At(2), At(1), TimeZoneInfo.Utc);

        Assert.Equal(Buckets.MaxBuckets, result.Count);
        Assert.Equal(start.DateTime, result[0].Start);
        Assert.Equal(last.DateTime, result[^1].Start);
        Assert.Equal(7.0, result[0].Sums[0]);
        Assert.Equal(2.0, result[^1].Sums[0]);
        Assert.All(result.Skip(1).SkipLast(1), bucket => Assert.Equal(0.0, bucket.Sums[0]));
        var outside = new Trend("B", [new Reading(At(Buckets.MaxBuckets), 1)]);
        Assert.Throws<BucketLimitException>(() => Buckets.Of(
            [trend, outside], step, At(1), At(2), TimeZoneInfo.Utc));
    }

    [Fact]
    public void Adding_only_a_series_can_exceed_the_budget()
    {
        var from = DateTimeOffset.UnixEpoch;
        var to = from.AddDays(Buckets.MaxBuckets - 1);
        var trends = Enumerable.Range(0, Buckets.MaxUnits / Buckets.MaxBuckets - 1)
            .Select(index => new Trend(index.ToString(), [])).ToArray();

        var result = Buckets.Of(trends, Period.Day, from, to, TimeZoneInfo.Utc);
        Assert.Equal(Buckets.MaxBuckets, result.Count);
        Assert.Equal(trends.Length, result[0].Sums.Count);
        Assert.Throws<BucketLimitException>(() => Buckets.Of(
            [.. trends, new Trend("extra", [])], Period.Day, from, to, TimeZoneInfo.Utc));
    }

    [Fact]
    public void Local_hour_boundaries_count_the_spring_gap_even_without_trends()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        var from = new DateTimeOffset(2026, 3, 29, 0, 40, 0, TimeSpan.Zero);
        var to = from.AddHours(Buckets.MaxBuckets - 1);

        Assert.Throws<BucketLimitException>(() => Buckets.Of(
            [], Period.Hour, from, to, zone));
    }

    [Fact]
    public void Day_buckets_follow_the_viewer_zone()
    {
        var trend = new Trend("Заказы", [Reading(2026, 10, 11, 20, 1), Reading(2026, 10, 11, 18, 2)]);

        var buckets = Buckets.Of([trend], Period.Day, null, null, TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg"));

        Assert.Equal([new DateTime(2026, 10, 11), new DateTime(2026, 10, 12)], buckets.Select(bucket => bucket.Start));
        Assert.Equal([2.0, 1.0], buckets.Select(bucket => bucket.Sums[0]));
    }

    [Fact]
    public void Gaps_are_zero()
    {
        var trend = new Trend("Заказы", [Reading(2026, 10, 1, 9, 4), Reading(2026, 10, 3, 9, 6)]);

        var buckets = Buckets.Of([trend], Period.Day, null, null, TimeZoneInfo.Utc);

        Assert.Equal([4.0, 0.0, 6.0], buckets.Select(bucket => bucket.Sums[0]));
    }

    [Fact]
    public void Weeks_start_on_monday()
    {
        var sunday = Reading(2026, 10, 25, 12, 1);

        var bucket = Assert.Single(Buckets.Of([new Trend("Заказы", [sunday])], Period.Week, null, null, TimeZoneInfo.Utc));

        Assert.Equal(new DateTime(2026, 10, 19), bucket.Start);
        Assert.Equal(DayOfWeek.Monday, bucket.Start.DayOfWeek);
    }

    [Fact]
    public void Months_and_hours_have_their_own_starts()
    {
        var reading = Reading(2026, 10, 25, 12, 1) with { At = new DateTimeOffset(2026, 10, 25, 12, 40, 0, TimeSpan.Zero) };

        Assert.Equal(new DateTime(2026, 10, 1), Assert.Single(Buckets.Of([new Trend("Заказы", [reading])], Period.Month, null, null, TimeZoneInfo.Utc)).Start);
        Assert.Equal(new DateTime(2026, 10, 25, 12, 0, 0), Assert.Single(Buckets.Of([new Trend("Заказы", [reading])], Period.Hour, null, null, TimeZoneInfo.Utc)).Start);
    }

    [Fact]
    public void Range_extends_the_buckets()
    {
        var trend = new Trend("Заказы", [Reading(2026, 10, 2, 9, 5)]);

        var buckets = Buckets.Of([trend], Period.Day, new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 3, 0, 0, 0, TimeSpan.Zero), TimeZoneInfo.Utc);

        Assert.Equal([0.0, 5.0, 0.0], buckets.Select(bucket => bucket.Sums[0]));
    }

    [Fact]
    public void Each_trend_gets_its_own_sum()
    {
        var orders = new Trend("Заказы", [Reading(2026, 10, 1, 9, 2), Reading(2026, 10, 1, 10, 3)]);
        var refunds = new Trend("Возвраты", [Reading(2026, 10, 1, 11, 1)]);

        var bucket = Assert.Single(Buckets.Of([orders, refunds], Period.Day, null, null, TimeZoneInfo.Utc));

        Assert.Equal([5.0, 1.0], bucket.Sums);
    }

    [Fact]
    public void Nothing_to_show_has_no_buckets() => Assert.Empty(Buckets.Of([new Trend("Заказы", [])], Period.Day, null, null, TimeZoneInfo.Utc));

    private static Reading Reading(int year, int month, int day, int hour, double value) =>
        new(new DateTimeOffset(year, month, day, hour, 0, 0, TimeSpan.Zero), value);
}
