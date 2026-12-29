# Enfilade.EntityFrameworkCore

Asynchronous paging for Enfilade listings backed by an EF Core query. Reference the package and import `Enfilade.EntityFrameworkCore`.

```csharp
public async Task<ListPage<Order>> PageAsync(ListQuery<Order> query, CancellationToken token)
{
    await using var db = await factory.CreateDbContextAsync(token);
    return await db.Orders.AsNoTracking().ToPageAsync(query, order => order.Id, token);
}
```

Pass a unique, SQL-translatable key. It is the ascending secondary order when the listing selects a sort and the entire order otherwise. The adapter runs the page query and filtered count sequentially with the same cancellation token. Use a fresh context per load so overlapping listing requests can finish or cancel independently.

See [Listings](https://github.com/Echways/Enfilade/blob/main/docs/en/listings.md).
