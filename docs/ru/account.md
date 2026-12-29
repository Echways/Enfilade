# Личный кабинет

[English](../en/account.md) · [Русский](account.md) · [Документация](README.md)

`Enfilade.Account` — библиотека Razor-компонентов для сборки клиентских страниц в Enfilade. Приложение определяет маршруты, компоновку страниц, правила доступа и интеграцию с оплатой. Компоненты используют тему оболочки, часовой пояс пользователя и подписи на русском или английском.

![Обзор личного кабинета в демо Fieldwork](../screenshots/account-overview.png)

## Установка и регистрация

```sh
dotnet add package Enfilade.Account
```

Пакет подключает `Enfilade` как зависимость и требует .NET 10. Если `Enfilade` уже указан в зависимостях приложения, используйте один выпуск обоих пакетов.

```csharp
using Enfilade;
using Enfilade.Account;

// Настройте аутентификацию и авторизацию хоста.
builder.Services.AddEnfilade(shell => shell.LoginPath = "login")
    .AddAccount<CustomerAccountService>()
    .AddSection<CustomerPage>("Кабинет");

// После UseAuthentication() и UseAuthorization():
app.MapEnfilade();
```

`AddAccount<CustomerAccountService>()` подключает стили и регистрирует scoped-сервис `IAccountService`, если приложение ещё его не зарегистрировало. Используйте `AddAccount()`, чтобы подключить только стили и передавать данные напрямую. Зарегистрируйте страницы в Enfilade и задайте для них `[Authorize]` или политику доступа. Маршрут `/account` в примере объявлен на странице `AccountPage` самого демо. Подробнее в [документации по аутентификации](authentication.md).

## Сборка страницы

Импортируйте `Enfilade.Account` в Razor и разместите нужные блоки. В этом фрагменте приложение уже загрузило данные вошедшего клиента.

```razor
@using Enfilade.Account

<AccountOverview Snapshot="snapshot" />

<AccountSubscriptionPanel Subscription="snapshot.Subscription" />

<AccountPaymentPanel PaymentMethod="@snapshot.PaymentMethod">
    <Actions>
        @if (snapshot.CanManagePayment)
        {
            <Button OnClick="OpenPaymentPortalAsync" Refresh="false">Управлять способом оплаты</Button>
        }
    </Actions>
</AccountPaymentPanel>

<AccountInvoicesPanel Invoices="snapshot.Invoices" />
<AccountProfilePanel Profile="snapshot.Profile" />
```

| Компонент | Содержимое и настройка |
| --- | --- |
| `AccountOverview` | Сводка по подписке, следующему платежу и профилю. Через `SubscriptionLink`, `PaymentLink` и `ProfileLink` можно добавить ссылки на свои страницы или вкладки. |
| `AccountSubscriptionPanel` | Название плана, статус, период и следующий платёж. При просрочке или отключённом автопродлении появится пояснение. Передайте `Actions` для выбора плана или управления продлением. |
| `AccountPaymentPanel` | Маскированный способ оплаты или сообщение об отсутствии способа оплаты. В `Actions` можно добавить переход к настройкам оплаты. |
| `AccountInvoicesPanel` | Последние счета, новые первыми, с локализованными статусами и ссылками на документы. В `Actions` можно добавить ссылку на полную историю счетов. |

Задайте `RecentLimit="3"`, чтобы сразу показать три новых счёта, а остальные переданные счета поместить под строку **Предыдущие счета**.
| `AccountProfilePanel` | Имя, почта и необязательная ссылка на редактор профиля. Передайте `Actions`, чтобы заменить ссылку `ManageUrl` своими действиями. |

![Оплата и счета в демо Fieldwork на телефоне](../screenshots/account-billing-mobile.png)

## Данные и платежи

- `LoadAsync` возвращает профиль, текущую подписку, маскированное название способа оплаты и последние счета. Передавайте суммы в основных единицах валюты через `AccountMoney`, например `new(24.00m, "USD")`. Число знаков после запятой берётся из переданного значения. Ограничивайте число счетов при загрузке.
- Определяйте клиента по стабильному идентификатору вошедшего пользователя. Проверяйте права и принадлежность данных при каждой загрузке и операции, включая обращения к счетам и профилю. Передавайте доверенные HTTPS-ссылки или пути относительно приложения, например `invoices/42`. Ссылки на счета должны требовать проверки доступа или иметь ограниченный срок действия.
- Используйте `CanSubscribe`, `CanManageSubscription` и `CanManagePayment`, чтобы показать доступные действия. В `OpenBillingAsync` проверьте право на операцию и создайте новую сессию оформления подписки или управления оплатой. В обработчике действия проверяйте адрес по списку доверенных платёжных адресов перед переходом. Настройте возврат на страницу кабинета и заново загружайте данные по возвращении.
- При работе с EF Core создавайте контекст на каждую операцию через фабрику. Scoped-сервис в интерактивном Blazor Server живёт между действиями.

Проверяйте адрес в обработчике через `BillingDestination.TryResolve`. Передайте базовый адрес приложения с завершающим слешем и точные HTTPS-адреса источников платёжного провайдера с портом, если он отличается от стандартного. Переходите по возвращённому URI только при успешной проверке.

```csharp
var destination = await account.OpenBillingAsync(user, purpose, token);
if (!BillingDestination.TryResolve(destination, new Uri(navigation.BaseUri),
        [new Uri("https://billing.example/")], out var validated))
    throw new PanelException("Не удалось открыть страницу оплаты.");

navigation.NavigateTo(validated.AbsoluteUri, forceLoad: true);
```

Проверяйте владельца счёта и разрешение на операцию в `IAccountService` и в эндпоинтах оплаты и счетов. [Контрактные тесты демо-сервиса](../../tests/Enfilade.Tests/AccountServiceContractTests.cs) проверяют владельца, пользователя другого аккаунта и гостя.

## Запуск демо

```sh
ASPNETCORE_ENVIRONMENT=Development dotnet run --project samples/Enfilade.Account.Demo -- --urls http://127.0.0.1:5186
```

Откройте `http://127.0.0.1:5186/account` и войдите под тестовым пользователем. Попробуйте отключить и возобновить автопродление, изменить тестовый способ оплаты или скопировать адрес почты из профиля. Чтобы проверить оформление первой подписки, добавьте `--Demo:WithoutSubscription=true` к аргументам приложения. В [исходниках демо](../../samples/Enfilade.Account.Demo) видно, как приложение собирает вкладки из компонентов и обрабатывает эти действия.
