using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Enfilade.Account;

public static class EnfiladeAccountBuilder
{
    /// <summary>Adds the stylesheet for the account components.</summary>
    public static EnfiladeBuilder AddAccount(this EnfiladeBuilder builder) =>
        builder.AddStylesheet("_content/Enfilade.Account/account.css");

    /// <summary>Adds the stylesheet and registers a default scoped account service.</summary>
    public static EnfiladeBuilder AddAccount<TService>(this EnfiladeBuilder builder)
        where TService : class, IAccountService
    {
        builder.Services.TryAddScoped<IAccountService, TService>();
        return builder.AddAccount();
    }
}
