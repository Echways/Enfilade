using System.Data.Common;
using System.Globalization;
using System.Linq.Expressions;
using Enfilade.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Enfilade.Tests;

public class EfListingTests
{
    [Fact]
    public async Task Relational_listing_filters_counts_and_pages_with_a_unique_order()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Xunit.TestContext.Current.CancellationToken);
        var token = cancellation.Token;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        var commands = new ReadCommands();
        await using var db = await CreateDatabaseAsync(connection, commands, token);

        var first = await db.Rows.ToPageAsync(Query(1), row => row.Key, token);
        var second = await db.Rows.ToPageAsync(Query(2), row => row.Key, token);
        var noOrder = await db.Rows.ToPageAsync(new ListQuery<Row> { Size = 2 }, row => row.Key, token);
        var overflow = await db.Rows.ToPageAsync(Query(1_073_741_825), row => row.Key, token);

        Assert.Collection(first.Items, row => Assert.Equal(10, row.Key), row => Assert.Equal(20, row.Key));
        Assert.Collection(second.Items, row => Assert.Equal(30, row.Key), row => Assert.Equal(5, row.Key));
        Assert.Equal(4, first.Total);
        Assert.Equal(first.Total, second.Total);
        Assert.Equal(new[] { 1, 5 }, noOrder.Items.Select(row => row.Key));
        Assert.Empty(overflow.Items);
        Assert.Equal(first.Total, overflow.Total);
        Assert.NotEmpty(commands.Tokens);
        Assert.All(commands.Tokens, seen => Assert.Equal(token, seen));

        var reads = commands.Tokens.Count;
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.Rows.ToPageAsync(Query(1), row => row.Key, token));
        Assert.Equal(reads, commands.Tokens.Count);
    }

    [Fact]
    public async Task Cancellation_while_the_first_read_is_pending_stops_the_page()
    {
        var testToken = Xunit.TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(testToken);
        await using var connection = new SqliteConnection("Data Source=:memory:");
        var commands = new ReadCommands();
        await using var db = await CreateDatabaseAsync(connection, commands, testToken);
        var entered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        commands.BeforeRead = token =>
        {
            entered.TrySetResult(token);
            return release.Task.WaitAsync(token);
        };

        var reading = db.Rows.ToPageAsync(Query(1), row => row.Key, cancellation.Token);
        var timeout = TimeSpan.FromSeconds(10);
        try
        {
            Assert.Equal(cancellation.Token, await entered.Task.WaitAsync(timeout, testToken));
            Assert.False(reading.IsCompleted);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reading.WaitAsync(timeout, testToken));
            Assert.True(reading.IsCanceled);
            Assert.Single(commands.Tokens);
        }
        finally
        {
            release.TrySetResult();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Synchronous_pages_cover_the_same_rows_in_a_unique_order(bool sorted)
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await using var db = await CreateDatabaseAsync(connection, null, token);
        int[] expected = sorted ? [10, 20, 30, 5] : [1, 5, 10, 20, 30];

        for (var run = 0; run < 2; run++)
        {
            var keys = new List<int>();
            for (var page = 1; page <= 3; page++)
            {
                var query = sorted ? Query(page) : new ListQuery<Row> { Page = page, Size = 2 };
                var slice = db.Rows.AsNoTracking().ToPage(query, row => row.Key);
                Assert.Equal(expected.LongLength, slice.Total);
                Assert.Equal(expected.Skip((page - 1) * 2).Take(2), slice.Items.Select(row => row.Key));
                keys.AddRange(slice.Items.Select(row => row.Key));
            }

            Assert.Equal(expected, keys);
        }
    }

    [Fact]
    public async Task Relational_sort_preserves_the_typed_numeric_conversion()
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await using var db = await CreateDatabaseAsync(connection, new ReadCommands(), token);
        Expression<Func<Row, int>> key = row => (int)row.Amount;
        var expected = await db.Rows.Where(row => row.Included).OrderBy(key).ThenBy(row => row.Key)
            .Select(row => row.Key).ToArrayAsync(token);
        Assert.Equal(new[] { 10, 20, 30, 5 }, expected);

        var query = new ListQuery<Row> { Order = key, Conditions = [row => row.Included], Size = 2 };
        var first = await db.Rows.ToPageAsync(query, row => row.Key, token);
        Assert.Equal(expected.Take(2), first.Items.Select(row => row.Key));
        Assert.Equal(expected.LongLength, first.Total);
    }

    [Theory]
    [InlineData("en-US", "I", new int[] { 20, 30 })]
    [InlineData("tr-TR", "I", new int[] { 10 })]
    [InlineData("tr-TR", "ı", new int[] { 10 })]
    [InlineData("tr-TR", "i", new int[] { 20, 30 })]
    [InlineData("ru-RU", "ЁЖ", new int[] { 10, 20 })]
    public async Task Sqlite_search_uses_the_captured_term_and_database_lower(string culture, string term, int[] expected)
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await using var db = await CreateDatabaseAsync(connection, new ReadCommands(), token);
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            var search = Conditions.Search<Row>([row => row.Name], term);
            for (var index = 0; index <= expected.Length; index++)
            {
                var query = new ListQuery<Row> { Conditions = [search], Page = index + 1, Size = 1 };
                var slice = await db.Rows.ToPageAsync(query, row => row.Key, token);
                Assert.Equal(expected.LongLength, slice.Total);
                Assert.Equal(expected.Skip(index).Take(1), slice.Items.Select(row => row.Key));
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static ListQuery<Row> Query(int page) => new()
    {
        Page = page,
        Size = 2,
        Sort = SortOrder.Parse("-status"),
        Order = (Expression<Func<Row, int>>)(row => row.Status),
        Conditions = [row => row.Included],
    };

    private static async Task<ListingDatabase> CreateDatabaseAsync(SqliteConnection connection, ReadCommands? commands, CancellationToken token)
    {
        await connection.OpenAsync(token);
        var options = new DbContextOptionsBuilder<ListingDatabase>().UseSqlite(connection);
        if (commands is not null)
            options.AddInterceptors(commands);
        var db = new ListingDatabase(options.Options);
        await db.Database.EnsureCreatedAsync(token);
        db.Rows.AddRange(
            new(1, 30, 2, true, 1.1, "I-Ёж"),
            new(2, 20, 2, true, 1.2, "i-ёж"),
            new(3, 10, 2, true, 1.9, "ı-ёж"),
            new(4, 5, 1, true, 2.1, "İ-Ёж"),
            new(5, 1, 3, false, 0.5, null));
        await db.SaveChangesAsync(token);
        commands?.Tokens.Clear();
        return db;
    }

    private sealed record Row(int Id, int Key, int Status, bool Included, double Amount, string? Name);

    private sealed class ListingDatabase(DbContextOptions<ListingDatabase> options) : DbContext(options)
    {
        public DbSet<Row> Rows => Set<Row>();
    }

    private sealed class ReadCommands : DbCommandInterceptor
    {
        public List<CancellationToken> Tokens { get; } = [];

        public Func<CancellationToken, Task>? BeforeRead { get; set; }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result) =>
            throw new InvalidOperationException("The adapter must execute database reads asynchronously.");

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Tokens.Add(cancellationToken);
            if (BeforeRead is { } beforeRead)
                await beforeRead(cancellationToken);
            return result;
        }
    }
}
