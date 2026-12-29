using System.Diagnostics.CodeAnalysis;

namespace Enfilade.Account;

/// <summary>
/// Validates billing destinations against an application base and a set of trusted origins.
/// </summary>
public static class BillingDestination
{
    /// <summary>
    /// Resolves a billing destination when it is relative to <paramref name="applicationBase"/>
    /// or an absolute HTTPS URL whose origin appears in <paramref name="trustedOrigins"/>.
    /// </summary>
    public static bool TryResolve(
        Uri? destination,
        Uri applicationBase,
        IEnumerable<Uri> trustedOrigins,
        [NotNullWhen(true)] out Uri? resolved)
    {
        resolved = null;

        if (destination is null ||
            !destination.IsWellFormedOriginalString() ||
            applicationBase is null ||
            trustedOrigins is null ||
            !applicationBase.IsAbsoluteUri ||
            !IsHttpOrHttps(applicationBase) ||
            !applicationBase.AbsolutePath.EndsWith('/') ||
            applicationBase.Query.Length != 0 || applicationBase.Fragment.Length != 0 ||
            !string.IsNullOrEmpty(applicationBase.UserInfo))
        {
            return false;
        }

        if (destination.IsAbsoluteUri)
        {
            if (destination.Scheme != Uri.UriSchemeHttps ||
                !string.IsNullOrEmpty(destination.UserInfo) ||
                !HasTrustedOrigin(destination, trustedOrigins))
            {
                return false;
            }

            resolved = destination;
            return true;
        }

        var text = destination.OriginalString;
        if (string.IsNullOrEmpty(text) ||
            text.StartsWith('/') ||
            HasAmbiguousOrTraversalPath(text))
        {
            return false;
        }

        if (!Uri.TryCreate(applicationBase, destination, out var candidate) ||
            !IsSameOrigin(applicationBase, candidate) ||
            !candidate.AbsolutePath.StartsWith(applicationBase.AbsolutePath, StringComparison.Ordinal))
        {
            return false;
        }

        resolved = candidate;
        return true;
    }

    private static bool HasTrustedOrigin(Uri destination, IEnumerable<Uri> trustedOrigins)
    {
        foreach (var origin in trustedOrigins)
        {
            if (origin is not null &&
                origin.IsAbsoluteUri &&
                origin.Scheme == Uri.UriSchemeHttps &&
                origin.AbsolutePath == "/" && origin.Query.Length == 0 && origin.Fragment.Length == 0 &&
                string.IsNullOrEmpty(origin.UserInfo) &&
                IsSameOrigin(destination, origin))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsHttpOrHttps(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;

    private static bool IsSameOrigin(Uri left, Uri right) =>
        string.Equals(left.Scheme, right.Scheme, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(left.IdnHost, right.IdnHost, StringComparison.OrdinalIgnoreCase) &&
        left.Port == right.Port;

    private static bool HasAmbiguousOrTraversalPath(string value)
    {
        var pathEnd = value.IndexOfAny(['?', '#']);
        var path = pathEnd >= 0 ? value[..pathEnd] : value;

        // Inspect each path segment after decoding once. Encoded separators can change
        // path boundaries downstream, and encoded dot segments can escape the base.
        foreach (var segment in path.Split('/'))
        {
            var decoded = Uri.UnescapeDataString(segment);
            if (decoded is "." or ".." || decoded.Contains('/') || decoded.Contains('\\') ||
                decoded != Uri.UnescapeDataString(decoded))
            {
                return true;
            }
        }

        return false;
    }
}
