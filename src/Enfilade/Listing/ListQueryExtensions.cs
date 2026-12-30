using System.Linq.Expressions;
using System.Reflection;

namespace Enfilade;

public static class ListQueryExtensions
{
    private static readonly MethodInfo Ascending = Sorter(nameof(Queryable.OrderBy));

    private static readonly MethodInfo Descending = Sorter(nameof(Queryable.OrderByDescending));

    private static readonly MethodInfo AscendingInMemory = Sorter(typeof(Enumerable), nameof(Enumerable.OrderBy));

    private static readonly MethodInfo DescendingInMemory = Sorter(typeof(Enumerable), nameof(Enumerable.OrderByDescending));

    public static IQueryable<TItem> Filter<TItem>(this IQueryable<TItem> source, ListQuery<TItem> query) =>
        query.Conditions.Aggregate(source, (filtered, condition) => filtered.Where(condition));

    public static IQueryable<TItem> Slice<TItem>(this IQueryable<TItem> source, ListQuery<TItem> query)
    {
        var size = Math.Max(1, query.Size);
        var offset = Offset(query.Page, size);
        if (offset > int.MaxValue)
            return source.Take(0);

        return (source.Ordered(query) ?? source).Skip((int)offset).Take(size);
    }

    public static IQueryable<TItem> Slice<TItem, TKey>(this IQueryable<TItem> source, ListQuery<TItem> query,
        Expression<Func<TItem, TKey>> uniqueKey)
    {
        ArgumentNullException.ThrowIfNull(uniqueKey);
        var size = Math.Max(1, query.Size);
        var offset = Offset(query.Page, size);
        if (offset > int.MaxValue)
            return source.Take(0);

        var ordered = source.Ordered(query)?.ThenBy(uniqueKey) ?? source.OrderBy(uniqueKey);
        return ordered.Skip((int)offset).Take(size);
    }

    /// <summary>
    /// Loads a filtered page and its total. Stable pagination requires a unique
    /// effective order. A listing order replaces any previous source ordering.
    /// </summary>
    public static ListPage<TItem> ToPage<TItem>(this IQueryable<TItem> source, ListQuery<TItem> query)
    {
        var filtered = source.Filter(query);
        return new ListPage<TItem>([.. filtered.Slice(query)], filtered.LongCount());
    }

    /// <summary>
    /// Loads a filtered page and its total. The unique key breaks ties in the listing sort
    /// and supplies the entire order when the listing has no sort.
    /// </summary>
    public static ListPage<TItem> ToPage<TItem, TKey>(this IQueryable<TItem> source, ListQuery<TItem> query,
        Expression<Func<TItem, TKey>> uniqueKey)
    {
        ArgumentNullException.ThrowIfNull(uniqueKey);
        var filtered = source.Filter(query);
        return new ListPage<TItem>([.. filtered.Slice(query, uniqueKey)], filtered.LongCount());
    }

    internal static ListPage<TItem> ToPage<TItem>(this IEnumerable<TItem> source, ListQuery<TItem> query)
    {
        IReadOnlyCollection<TItem> filtered;
        if (query.Conditions.Count == 0 && query.Order is null && source is IReadOnlyCollection<TItem> items)
        {
            filtered = items;
        }
        else
        {
            var conditions = query.Conditions.Select(condition => condition.Compile()).ToArray();
            filtered = [.. conditions.Length == 0 ? source : source.Where(item => Matches(conditions, item))];
        }

        var size = Math.Max(1, query.Size);
        var offset = Offset(query.Page, size);
        var total = filtered.Count;
        return offset >= total
            ? new ListPage<TItem>([], total)
            : new ListPage<TItem>([.. OrderedInMemory(filtered, query).Skip((int)offset).Take(size)], total);
    }

    private static long Offset(int page, int size) => (Math.Max(1, page) - 1L) * size;

    private static bool Matches<TItem>(Func<TItem, bool>[] conditions, TItem item)
    {
        foreach (var condition in conditions)
        {
            if (!condition(item))
                return false;
        }

        return true;
    }

    private static IOrderedQueryable<TItem>? Ordered<TItem>(this IQueryable<TItem> source, ListQuery<TItem> query)
    {
        if (query.Order is null)
            return null;

        var (key, sorter) = SorterFor(query, Ascending, Descending);
        return (IOrderedQueryable<TItem>)sorter.Invoke(null, [source, key])!;
    }

    private static IEnumerable<TItem> OrderedInMemory<TItem>(IEnumerable<TItem> source, ListQuery<TItem> query)
    {
        if (query.Order is null)
            return source;

        var (key, sorter) = SorterFor(query, AscendingInMemory, DescendingInMemory);
        return (IEnumerable<TItem>)sorter.Invoke(null, [source, key.Compile()])!;
    }

    private static (LambdaExpression Key, MethodInfo Sorter) SorterFor<TItem>(ListQuery<TItem> query, MethodInfo ascending, MethodInfo descending)
    {
        var key = MemberKey.Unboxed(query.Order!.Body);
        var sorter = (query.Sort?.Descending == true ? descending : ascending).MakeGenericMethod(typeof(TItem), key.Type);
        return (Expression.Lambda(key, query.Order.Parameters), sorter);
    }

    private static MethodInfo Sorter(string name) => Sorter(typeof(Queryable), name);

    private static MethodInfo Sorter(Type owner, string name) =>
        owner.GetMethods().Single(method => method.Name == name && method.GetParameters().Length == 2);
}
