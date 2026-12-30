using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;

namespace Enfilade;

internal sealed record CellDefinition<TItem>(string Title, string? Key, LambdaExpression? Order, bool Number, RenderFragment<TItem> Render);

internal abstract record FilterDefinition<TItem>(string Name, string Title)
{
    public abstract Expression<Func<TItem, bool>>? ConditionFor(string raw);

    public abstract string? Shown(string raw);

    public virtual bool SameCondition(FilterDefinition<TItem> other, string raw) =>
        other.ConditionFor(raw) is { } condition && ExpressionShape.Same(ConditionFor(raw), condition);
}

internal sealed class ListingContext<TItem>(NavigationManager navigation, Func<string?> prefix, Func<bool> searches)
{
    private ListingAddress? _address;

    private string? _addressUri;
    private ListingAddress? _pending;
    private readonly List<string> _targets = [];

    public void Acknowledge(string uri)
    {
        var index = _targets.LastIndexOf(uri);
        if (index >= 0 && index < _targets.Count - 1)
        {
            _targets.RemoveRange(0, index + 1);
            return;
        }

        ClearPending();
    }

    private void ClearPending()
    {
        _targets.Clear();
        _pending = null;
    }

    public ListingParts<CellDefinition<TItem>> Cells { get; } = new();

    public ListingParts<FilterDefinition<TItem>> Filters { get; } = new(Unique);

    public string? Prefix => prefix();

    public ListingAddress Address
    {
        get
        {
            var uri = navigation.Uri;
            var name = prefix();
            if (_address is null || !ReferenceEquals(uri, _addressUri) || _address.Prefix != name)
            {
                _address = ListingAddress.Read(uri, name);
                _addressUri = uri;
            }

            return _address;
        }
    }

    public bool Searches => searches();

    public Task GoAsync(Func<ListingAddress, ListingAddress> change, bool replace = false)
    {
        if (_pending?.Prefix != prefix())
            ClearPending();

        var next = change(_pending ?? Address);
        var target = UriFor(_ => next);
        _pending = next;
        if (_targets.Count == 32)
            _targets.RemoveAt(0);
        _targets.Add(target);
        try
        {
            navigation.NavigateTo(target, replace: replace);
        }
        catch
        {
            ClearPending();
            throw;
        }
        return Task.CompletedTask;
    }

    public string UriFor(Func<ListingAddress, ListingAddress> change)
    {
        var current = Address;
        var next = change(current);
        var owned = Filters.Select(filter => filter.Name).ToHashSet(StringComparer.Ordinal);
        var query = (next with { Filters = next.Filters.Where(pair => owned.Contains(pair.Key)).ToDictionary(StringComparer.Ordinal) })
            .ToQuery().ToDictionary(StringComparer.Ordinal);
        foreach (var name in owned.Where(name => !next.Filters.ContainsKey(name)))
            query[next.Key(name)] = null;
        return navigation.GetUriWithQueryParameters(query);
    }

    public Task FilterAsync(string name, string? raw) => GoAsync(address => address with
    {
        Page = 1,
        Filters = raw is null
            ? address.Filters.Where(pair => pair.Key != name).ToDictionary(StringComparer.Ordinal)
            : new Dictionary<string, string>(address.Filters, StringComparer.Ordinal) { [name] = raw },
    });

    public string? Raw(FilterDefinition<TItem> filter) =>
        Address.Filters.GetValueOrDefault(filter.Name) is { } raw && filter.ConditionFor(raw) is not null ? raw : null;

    private static void Unique(IReadOnlyList<FilterDefinition<TItem>> filters, FilterDefinition<TItem> filter)
    {
        if (ListingAddress.Reserved(filter.Name))
            throw new InvalidOperationException($"Enfilade: the listing filter \"{filter.Name}\" uses a reserved name");

        if (filters.Any(existing => string.Equals(existing.Name, filter.Name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Enfilade: two filters of one listing are named \"{filter.Name}\"; give one of them another Name");
    }
}
