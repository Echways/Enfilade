using System.Linq.Expressions;

namespace Enfilade.Tests;

public class QueryPagingTests
{
    [Fact]
    public void Numeric_conversion_preserves_ties_and_the_unique_secondary_key()
    {
        Amount[] rows = [new(1, 1.9), new(2, 1.1), new(3, 0.5)];
        Expression<Func<Amount, int>> integer = row => (int)row.Value;
        Expression<Func<Amount, object>> boxed = row => (int)row.Value;
        var expected = rows.OrderBy(integer.Compile()).ThenBy(row => row.Id).ToArray();
        Assert.Equal([3, 1, 2], expected.Select(row => row.Id));

        foreach (var order in new LambdaExpression[] { integer, boxed })
        {
            var query = new ListQuery<Amount> { Order = order };
            Assert.Equal(expected, rows.ToPage(query).Items);
            var reversed = rows.Reverse().AsQueryable();
            Assert.Equal(expected, reversed.ToPage(query, row => row.Id).Items);
        }
    }

    [Fact]
    public void Checked_conversion_still_throws_on_overflow()
    {
        int[] rows = [1, 256];
        var query = new ListQuery<int> { Order = (Expression<Func<int, byte>>)(value => checked((byte)value)) };

        Assert.Throws<OverflowException>(() => rows.ToPage(query));
        Assert.Throws<OverflowException>(() => rows.AsQueryable().ToPage(query));
    }

    [Fact]
    public void User_defined_conversion_is_part_of_the_sort_key()
    {
        Rank[] rows = [new(1), new(2)];
        Expression<Func<Rank, int>> key = row => (int)row;
        var query = new ListQuery<Rank> { Order = key };

        Assert.Same(key.Body, MemberKey.Unboxed(key.Body));
        Assert.Equal(rows.Reverse(), rows.ToPage(query).Items);
        Assert.Equal(rows.Reverse(), rows.AsQueryable().ToPage(query).Items);
    }

    [Fact]
    public void Column_names_and_executable_conversions_are_independent()
    {
        Expression<Func<Amount, int>> key = row => (int)row.Value;
        Assert.Equal("value", MemberKey.Of(key));
        Assert.Same(key.Body, MemberKey.Unboxed(key.Body));
        var reference = Expression.Convert(Expression.Parameter(typeof(string)), typeof(object));
        Assert.Same(reference, MemberKey.Unboxed(reference));
    }

    [Theory]
    [InlineData(60, 1, 1, 25, 25)]
    [InlineData(60, 2, 26, 25, 50)]
    [InlineData(60, 3, 51, 10, 60)]
    [InlineData(60, 4, 1, 0, 0)]
    [InlineData(60, int.MaxValue, 1, 0, 0)]
    [InlineData(0, 1, 1, 0, 0)]
    public void Simple_slice_only_visits_the_required_prefix(int count, int page, int first, int length, int visited)
    {
        var rows = new Counted(count);
        var result = rows.ToPage(new ListQuery<int> { Page = page, Size = 25 });

        Assert.Equal(Enumerable.Range(first, length), result.Items);
        Assert.Equal((long)count, result.Total);
        Assert.Equal(visited, rows.Visited);
    }

    [Fact]
    public void Conditions_and_order_still_apply_to_the_entire_collection()
    {
        var rows = new Counted(60);
        Expression<Func<int, int>> order = value => -value;
        var filtered = rows.ToPage(new ListQuery<int> { Conditions = [value => value % 2 == 0], Size = 2 });
        var sorted = rows.ToPage(new ListQuery<int> { Order = order, Size = 2 });

        Assert.Equal(30, filtered.Total);
        Assert.Equal([2, 4], filtered.Items);
        Assert.Equal(60, sorted.Total);
        Assert.Equal([60, 59], sorted.Items);
    }

    private sealed record Amount(int Id, double Value);

    private readonly record struct Rank(int Value)
    {
        public static explicit operator int(Rank rank) => -rank.Value;
    }

    private sealed class Counted(int count) : IReadOnlyCollection<int>
    {
        public int Count { get; } = count;

        public int Visited { get; private set; }

        public IEnumerator<int> GetEnumerator()
        {
            for (var item = 1; item <= Count; item++)
            {
                Visited++;
                yield return item;
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
