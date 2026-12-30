using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using MudBlazor;

namespace Enfilade.Layout;

public sealed partial class VersionDialog : IDisposable
{
    [Inject]
    private ILogger<VersionDialog> Logger { get; set; } = default!;

    private readonly CancellationTokenSource _lifetime = new();
    private VersionUpdate? _update;
    private string? _status;
    private bool _installing;
    private bool _requested;

    private string Status => _status ?? EnfiladeText.CheckingForUpdates;

    [CascadingParameter]
    private IMudDialogInstance Dialog { get; set; } = default!;

    [Parameter, EditorRequired]
    public string CurrentVersion { get; set; } = default!;

    [Parameter]
    public IVersionUpdates? Updates { get; set; }

    protected override async Task OnInitializedAsync()
    {
        if (Updates is null)
            return;

        var ct = _lifetime.Token;
        try
        {
            _update = await Updates.CheckAsync(CurrentVersion, ct);
            _status = _update is null
                ? EnfiladeText.UpToDate
                : Words.Format(EnfiladeText.UpdateAvailable, _update.Version);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception failure)
        {
            CheckFailed(Logger, failure);
            _status = EnfiladeText.UpdateCheckFailed;
        }
    }

    private async Task InstallAsync()
    {
        if (_installing || _requested || _update?.InstallAsync is not { } install)
            return;

        _installing = true;
        _status = EnfiladeText.RequestingUpdate;
        var ct = _lifetime.Token;
        try
        {
            await install(ct);
            _requested = true;
            _status = EnfiladeText.UpdateRequested;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception failure)
        {
            InstallationFailed(Logger, failure);
            _status = EnfiladeText.UpdateRequestFailed;
        }
        finally
        {
            _installing = false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not check for a new version")]
    private static partial void CheckFailed(ILogger logger, Exception failure);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not start the version update")]
    private static partial void InstallationFailed(ILogger logger, Exception failure);

    public void Dispose()
    {
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
