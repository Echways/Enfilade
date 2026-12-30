using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Enfilade.Account;

public static class EnfiladeAccountBuilder
{
    public static EnfiladeBuilder AddAccount(this EnfiladeBuilder builder) =>
        builder.AddStylesheet("_content/Enfilade.Account/account.css");

    public static EnfiladeBuilder AddAccount<TService>(this EnfiladeBuilder builder)
        where TService : class, IAccountService
    {
        builder.Services.TryAddScoped<IAccountService, TService>();
        return builder.AddAccount();
    }
}
