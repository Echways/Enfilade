# Действия

[English](../en/actions.md) · [Русский](actions.md) · [Документация](README.md)

`Button` выполняет действие через `Act`: спрашивает подтверждение, блокирует повторные нажатия, пока действие идёт, сообщает об успехе и показывает понятную ошибку.

```razor
<Button Kind="ButtonKind.Danger" OnClick="() => Store.DeleteAsync(order)" Done="Order deleted"
        Confirm="@(new Confirm("Delete the order?", "The customer is notified.", "Delete", Danger: true))">
    Delete
</Button>
```

Из кода внедрите `Act`:

```csharp
await Act.RunAsync(() => Store.DeleteAsync(order), done: "Order deleted");
```

- `PanelException(message)` показывает своё сообщение пользователю как есть. Так же ведёт себя любое исключение, зарегистрированное через [`ShowMessageOf`](errors.md). Остальные исключения показывают общее сообщение и попадают в лог.
- После `Done` или `Failed` сервис `Act` запрашивает одно обновление страницы. При отказе в подтверждении или отмене действия обновления нет. Чтобы пропустить обновление, передайте `Refresh="false"` (`refresh: false`).
- `RunAsync` возвращает исход действия в `ActResult` даже при ошибке или отмене обработчика обновления. О неполной синхронизации сообщает предупреждение.

| `ActResult` | Что произошло                                                    | Обновление по умолчанию |
| ----------- | ---------------------------------------------------------------- | ---------------------- |
| `Done`      | Действие дошло до конца.                                         | Да                     |
| `Declined`  | Пользователь отказался в вопросе `Confirm`, ничего не выполнялось. | Нет                  |
| `Cancelled` | Действие отменено, например пользователь ушёл со страницы.       | Нет                    |
| `Failed`    | Действие выбросило исключение, пользователь об этом уведомлён.   | Да                     |

Подтверждение тоже выполняет `Act`, поэтому спрашивать отдельно и перезагружать вручную не нужно:

```csharp
var result = await Act.RunAsync(
    () => Store.IssueAsync(client),
    confirm: new Confirm("Reissue the key?", "The old key stops working.", "Reissue"));

if (result is ActResult.Done)
    await Dialogs.ShowConnectionAsync(client);
```

## Параметры Button

| Параметр          | Описание                                                                 |
| ----------------- | ------------------------------------------------------------------------ |
| `Kind`          | `Primary` (по умолчанию) для основного действия, `Danger` для опасного, `Quiet` для второстепенного.                        |
| `OnClick`       | Действие. Пока оно идёт, кнопка отключена и показывает занятость.       |
| `Confirm`       | `Confirm(Question, Message, Yes, Danger)` — вопрос перед действием.    |
| `Done`          | Сообщение после успеха.                                                  |
| `Refresh`       | Запрашивает одно обновление после успеха или ошибки. По умолчанию `true`. |
| `Submit`        | Рисует кнопку отправки и оставляет работу форме.                        |
| `Busy`, `Disabled` | Показывают кнопку занятой или отключённой снаружи.                  |

Остальные атрибуты, например `class` или `aria-label`, передаются в `<button>`.

## Отказ с сообщением

Если пользователю нужно объяснить, почему не получилось, бросьте из действия `PanelException`:

```csharp
public async Task CancelAsync(Order order)
{
    if (order.Shipped)
        throw new PanelException("A shipped order cannot be cancelled.");

    await Repository.CancelAsync(order);
}
```

Пользователь увидит фразу как есть. `Act` вернёт `Failed` и по умолчанию запросит обновление, поскольку данные могли измениться. О зарегистрированных исключениях см. [Сообщения об ошибках](errors.md).

## Текущая страница

`CurrentPage` — scoped-сервис, на котором держится обновление. Он связывает то, что на странице загружает данные, с тем, что их меняет.

- Собственный блок подключается так: `using var source = CurrentPage.Track(ReloadAsync)`, а после каждой загрузки вызывает `source.Report(count, at)`.
- `PageHead` показывает итог и время загрузки первого зарегистрированного источника, приславшего отчёт.
- `RefreshAsync()` обходит источники в порядке регистрации, затем вызывает обработчики `Refreshed`. Каждый источник выполняет свои обновления последовательно.
- После освобождения источник пропускается при ожидающем обходе. Отчёты освобождённого источника и запоздалые отчёты завершённых обработчиков обновления игнорируются.
- `Changed` срабатывает при принятом отчёте и при удалении источника.
- Ошибка или отмена обработчика не прерывает независимые обработчики. Страница записывает проблему в журнал и предупреждает о неполном обновлении. Обработчик источника не должен ожидать повторного обновления этой же страницы.

`Listing` и счётчики в навигации уже являются источниками. Собственный блок, например карточка с живыми числами, делает то же самое в несколько строк:

```razor
@implements IDisposable
@inject CurrentPage CurrentPage
@inject OrderStore Store

<Figure Value="_pending" First="Pending" Second="orders" />

@code {
    private PageSource? _source;
    private long _pending;

    protected override async Task OnInitializedAsync()
    {
        _source = CurrentPage.Track(LoadAsync);
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _pending = await Store.CountPendingAsync();
        _source?.Report(_pending, DateTimeOffset.UtcNow);
        await InvokeAsync(StateHasChanged);
    }

    public void Dispose() => _source?.Dispose();
}
```
