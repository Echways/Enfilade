namespace Enfilade;

public sealed record VersionUpdate(string Version, Uri ReleaseNotes, Func<CancellationToken, Task>? InstallAsync = null);
