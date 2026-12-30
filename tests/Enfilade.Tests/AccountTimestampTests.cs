using System.Globalization;
using System.Reflection;
using Enfilade.Account;

namespace Enfilade.Tests;

public class AccountTimestampTests
{
    [Theory]
    [InlineData("en-US", 330, "2026-01-01T00:15:00.123+05:30")]
    [InlineData("ru-RU", 330, "2026-01-01T00:15:00.123+05:30")]
    [InlineData("en-US", -210, "2026-01-01T00:15:00.123-03:30")]
    [InlineData("ru-RU", 0, "2026-01-01T00:15:00.123+00:00")]
    public void Html_timestamp_preserves_offset_and_truncates_fraction(string culture, int minutes, string expected)
    {
        var display = typeof(AccountOverview).Assembly.GetType("Enfilade.Account.AccountDisplay", throwOnError: true)!;
        var timestamp = display.GetMethod("Timestamp", BindingFlags.Static | BindingFlags.NonPublic)!;
        var value = new DateTimeOffset(2026, 1, 1, 0, 15, 0, TimeSpan.FromMinutes(minutes)).AddTicks(1234567);
        var originalTicks = value.Ticks;
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
            Assert.Equal(expected, Assert.IsType<string>(timestamp.Invoke(null, [value])));
            Assert.Equal(originalTicks, value.Ticks);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }
}
