using Microsoft.Extensions.DependencyInjection;

namespace Enfilade.Account;

public static class EnfiladeAccountBuilder
{
    public static EnfiladeBuilder AddAccount<TService>(this EnfiladeBuilder builder)
        where TService : class, IAccountService
    {
        builder.Services.AddScoped<IAccountService, TService>();
        return builder.AddSection<AccountPage>(() => AccountText.Account)
            .AddStylesheet("_content/Enfilade.Account/account.css");
    }
}
