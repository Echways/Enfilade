using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Enfilade.EntityFrameworkCore;

public static class EfListQueryExtensions
{
    public static async Task<ListPage<TItem>> ToPageAsync<TItem, TKey>(this IQueryable<TItem> source, ListQuery<TItem> query,
        Expression<Func<TItem, TKey>> uniqueKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uniqueKey);
        cancellationToken.ThrowIfCancellationRequested();

        var filtered = source.Filter(query);
        var items = await filtered.Slice(query, uniqueKey).ToListAsync(cancellationToken);
        var total = await filtered.LongCountAsync(cancellationToken);
        return new ListPage<TItem>(items, total);
    }
}
