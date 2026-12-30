using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Enfilade;

public static class EnfiladeDialogs
{
    public static async Task<bool> ConfirmAsync(this IDialogService dialogs, string question, string message, string yes, bool danger = false) =>
        await ConfirmAsync(dialogs, question, message, yes, danger, CancellationToken.None);

    private static async Task<bool> ConfirmAsync(IDialogService dialogs, string question, string message, string yes, bool danger, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var parameters = new DialogParameters<ConfirmDialog>
        {
            { dialog => dialog.Message, message },
            { dialog => dialog.Yes, yes },
            { dialog => dialog.Danger, danger },
        };
        var dialog = await dialogs.ShowAsync<ConfirmDialog>(question, parameters, ConfirmDialog.Centered);
        try
        {
            return await dialog.Result.WaitAsync(cancellation) is { Canceled: false };
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            dialog.Close(DialogResult.Cancel());
            throw;
        }
    }

    internal static Task<bool> ConfirmDiscardAsync(this IDialogService dialogs, CancellationToken cancellation = default) =>
        ConfirmAsync(dialogs, EnfiladeText.DiscardQuestion, EnfiladeText.DiscardMessage, EnfiladeText.Discard, true, cancellation);

    public static Task<IDialogReference> ShowSheetAsync<TSheet>(
        this IDialogService dialogs, string title, DialogParameters<TSheet>? parameters = null, bool form = true)
        where TSheet : IComponent =>
        dialogs.ShowAsync<TSheet>(title, parameters ?? new DialogParameters<TSheet>(), form ? Sheet.Form : Sheet.View);

    public static async Task<TModel?> ShowFormAsync<TSheet, TModel>(
        this IDialogService dialogs, string title, DialogParameters<TSheet>? parameters = null)
        where TSheet : IComponent
        => (await dialogs.ShowFormResultAsync<TSheet, TModel>(title, parameters)).Value;

    public static async Task<FormDialogResult<TModel>> ShowFormResultAsync<TSheet, TModel>(
        this IDialogService dialogs, string title, DialogParameters<TSheet>? parameters = null)
        where TSheet : IComponent
    {
        var sheet = await dialogs.ShowSheetAsync(title, parameters);
        var result = await sheet.Result;
        if (result is null || result.Canceled)
            return new(FormDialogStatus.Cancelled, default);
        return result.Data is TModel model
            ? new(FormDialogStatus.Completed, model)
            : new(FormDialogStatus.InvalidResult, default);
    }
}

public enum FormDialogStatus
{
    Cancelled,
    Completed,
    InvalidResult,
}

public readonly record struct FormDialogResult<TModel>(FormDialogStatus Status, TModel? Value);
