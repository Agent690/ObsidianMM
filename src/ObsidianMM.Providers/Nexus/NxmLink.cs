using System.Globalization;
using System.Text.RegularExpressions;

namespace ObsidianMM.Providers.Nexus;

/// <summary>
/// A Nexus Mods "Mod Manager Download" link: <c>nxm://&lt;game&gt;/mods/&lt;mod&gt;/files/&lt;file&gt;?key=…&amp;expires=…&amp;user_id=…</c>.
/// Parsed strictly: anything unexpected is rejected rather than guessed. The key is a short-lived download token and
/// is never stored or logged; use <see cref="Redacted"/> for display.
/// </summary>
public sealed partial record NxmLink(string GameDomain, long ModId, long FileId, string? Key, long? Expires, long? UserId)
{
    public const int MaxLength = 2048;

    public string Redacted => string.Create(CultureInfo.InvariantCulture, $"nxm://{GameDomain}/mods/{ModId}/files/{FileId}");

    public bool HasDownloadKey => Key is not null && Expires is not null;

    public bool IsExpired(DateTimeOffset now) => Expires is { } expires && now.ToUnixTimeSeconds() >= expires;

    public static bool TryParse(string? text, out NxmLink? link, out string error)
    {
        link = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            error = "The link is empty.";
            return false;
        }

        text = text.Trim();
        if (text.Length > MaxLength)
        {
            error = "The link is too long.";
            return false;
        }

        var match = Shape().Match(text);
        if (!match.Success)
        {
            error = "This is not a Nexus Mods download link (expected nxm://game/mods/ID/files/ID).";
            return false;
        }

        if (!long.TryParse(match.Groups["mod"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var modId) || modId <= 0
            || !long.TryParse(match.Groups["file"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var fileId) || fileId <= 0)
        {
            error = "The mod or file number in the link is not valid.";
            return false;
        }

        string? key = null;
        long? expires = null;
        long? userId = null;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var query = match.Groups["query"].Value;
        foreach (var pair in query.Length == 0 ? Array.Empty<string>() : query.Split('&'))
        {
            var eq = pair.IndexOf('=', StringComparison.Ordinal);
            var name = eq < 0 ? pair : pair[..eq];
            var value = eq < 0 ? string.Empty : Uri.UnescapeDataString(pair[(eq + 1)..]);
            if (!seen.Add(name))
            {
                error = $"The link repeats \"{Clip(name)}\".";
                return false;
            }

            switch (name.ToLowerInvariant())
            {
                case "key":
                    if (!KeyShape().IsMatch(value))
                    {
                        error = "The download key in the link is not valid.";
                        return false;
                    }

                    key = value;
                    break;
                case "expires":
                    if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var e))
                    {
                        error = "The expiry in the link is not valid.";
                        return false;
                    }

                    expires = e;
                    break;
                case "user_id":
                    if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var u))
                    {
                        error = "The user number in the link is not valid.";
                        return false;
                    }

                    userId = u;
                    break;
                default:
                    break; // Unknown parameters are ignored and never used.
            }
        }

        if ((key is null) != (expires is null))
        {
            error = "The link has a download key without an expiry, or the other way round.";
            return false;
        }

        link = new NxmLink(match.Groups["game"].Value.ToLowerInvariant(), modId, fileId, key, expires, userId);
        return true;
    }

    private static string Clip(string value) => value.Length > 20 ? value[..20] + "…" : value;

    [GeneratedRegex(@"^nxm://(?<game>[A-Za-z0-9]{1,64})/mods/(?<mod>[0-9]{1,12})/files/(?<file>[0-9]{1,12})/?(\?(?<query>[A-Za-z0-9_\-.=&%+/]*))?\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, 200)]
    private static partial Regex Shape();

    [GeneratedRegex(@"^[A-Za-z0-9_\-+/=]{1,256}\z", RegexOptions.CultureInvariant, 200)]
    private static partial Regex KeyShape();
}
