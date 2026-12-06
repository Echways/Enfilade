namespace Enfilade;

public interface IVersionUpdates
{
    Task<VersionUpdate?> CheckAsync(string currentVersion, CancellationToken cancellationToken);
}
