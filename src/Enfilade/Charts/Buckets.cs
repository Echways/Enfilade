namespace Enfilade;

internal sealed record Bucket(DateTime Start, IReadOnlyList<double> Sums);

internal sealed class BucketLimitException() : InvalidOperationException("Chart bucket budget exceeded.")
{
}

internal static class Buckets
{
    internal const int MaxBuckets = 4_096;
    internal const int MaxUnits = 32_768;

    public static IReadOnlyList<Bucket> Of(IReadOnlyList<Trend> trends, Period step, DateTimeOffset? from, DateTimeOffset? to, TimeZoneInfo zone)
    {
        DateTime? first = null;
        var last = DateTime.MinValue;
        void Include(DateTimeOffset moment)
        {
            var start = Start(moment, step, zone);
            if (first is null || start < first.Value)
                first = start;
            if (start > last)
                last = start;
        }

        foreach (var bound in new[] { from, to }.OfType<DateTimeOffset>())
            Include(bound);
        foreach (var trend in trends)
        {
            foreach (var reading in trend.Readings)
                Include(reading.At);
        }
        if (first is not { } origin)
            return [];

        var count = Distance(origin, last, step) + 1;
        if (count > MaxBuckets || count * (trends.Count + 1L) > MaxUnits)
            throw new BucketLimitException();

        var sums = new double[(int)count][];
        var result = new Bucket[sums.Length];
        var current = origin;
        for (var i = 0; i < result.Length; i++)
        {
            sums[i] = new double[trends.Count];
            result[i] = new Bucket(current, sums[i]);
            if (i + 1 < result.Length)
                current = Next(current, step);
        }

        for (var index = 0; index < trends.Count; index++)
        {
            foreach (var reading in trends[index].Readings)
            {
                var start = Start(reading.At, step, zone);
                sums[(int)Distance(origin, start, step)][index] += reading.Value;
            }
        }
        return result;
    }

    private static long Distance(DateTime first, DateTime last, Period step) => step switch
    {
        Period.Hour => (last.Ticks - first.Ticks) / TimeSpan.TicksPerHour,
        Period.Week => (last.Ticks - first.Ticks) / (7L * TimeSpan.TicksPerDay),
        Period.Month => (last.Year - first.Year) * 12L + last.Month - first.Month,
        _ => (last.Ticks - first.Ticks) / TimeSpan.TicksPerDay,
    };

    private static DateTime Start(DateTimeOffset moment, Period step, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTime(moment, zone).DateTime;
        return step switch
        {
            Period.Hour => local.Date.AddHours(local.Hour),
            Period.Week => local.Date.AddDays(-(((int)local.DayOfWeek + 6) % 7)),
            Period.Month => new DateTime(local.Year, local.Month, 1),
            _ => local.Date,
        };
    }

    private static DateTime Next(DateTime start, Period step) => step switch
    {
        Period.Hour => start.AddHours(1),
        Period.Week => start.AddDays(7),
        Period.Month => start.AddMonths(1),
        _ => start.AddDays(1),
    };
}
