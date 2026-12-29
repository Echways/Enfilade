using System.Data.Common;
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
        Assert.Equal(8, commands.Tokens.Count);
        Assert.All(commands.Tokens, seen => Assert.Equal(token, seen));

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.Rows.ToPageAsync(Query(1), row => row.Key, token));
        Assert.Equal(8, commands.Tokens.Count);
    }

    private static ListQuery<Row> Query(int page) => new()
    {
        Page = page,
        Size = 2,
        Sort = SortOrder.Parse("-status"),
        Order = (Expression<Func<Row, int>>)(row => row.Status),
        Conditions = [row => row.Included],
    };

    private static async Task<ListingDatabase> CreateDatabaseAsync(SqliteConnection connection, ReadCommands commands, CancellationToken token)
    {
        await connection.OpenAsync(token);
        var db = new ListingDatabase(new DbContextOptionsBuilder<ListingDatabase>().UseSqlite(connection).AddInterceptors(commands).Options);
        await db.Database.EnsureCreatedAsync(token);
        db.Rows.AddRange(
            new(1, 30, 2, true), new(2, 20, 2, true), new(3, 10, 2, true),
            new(4, 5, 1, true), new(5, 1, 3, false));
        await db.SaveChangesAsync(token);
        commands.Tokens.Clear();
        return db;
    }

    private sealed record Row(int Id, int Key, int Status, bool Included);

    private sealed class ListingDatabase(DbContextOptions<ListingDatabase> options) : DbContext(options)
    {
        public DbSet<Row> Rows => Set<Row>();
    }

    private sealed class ReadCommands : DbCommandInterceptor
    {
        public List<CancellationToken> Tokens { get; } = [];

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result) =>
            throw new InvalidOperationException("The adapter must execute database reads asynchronously.");

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Tokens.Add(cancellationToken);
            return ValueTask.FromResult(result);
        }
    }
}
