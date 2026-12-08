using System.Text.RegularExpressions;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Share;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Share;

/// <summary>分享链接生成与解析。</summary>
internal sealed partial class ShareService : PhoenixFeatureService
{
    internal ShareService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<ShareLink> CreateShareLinkAsync(
        ShareTarget target,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(target);

        (string entrance, string key, string groupId, AppMultiShareItemData itemData) =
            BuildShareRequest(target);

        AppMultiShareInfoPayload payload = new()
        {
            Entrance = entrance,
            ShareRequireInfos = new Dictionary<string, AppMultiShareRequireInfo>(
                StringComparer.Ordinal
            )
            {
                [key] = new AppMultiShareRequireInfo
                {
                    GroupId = groupId,
                    ItemData = JsonAotSerializer.Serialize(itemData),
                    PosterData = "{}",
                },
            },
        };

        AppResponse<Dictionary<string, AppMultiShareEntry>> infoResponse = await _appTransport
            .PostAsync<AppMultiShareInfoPayload, Dictionary<string, AppMultiShareEntry>>(
                "/reading/user/multi_share_info/v",
                payload,
                commentRequest: false,
                cancellationToken
            )
            .ConfigureAwait(false);

        AppMultiShareEntry? entry = null;
        if (infoResponse.Data is { Count: > 0 } entries)
        {
            if (!entries.TryGetValue(key, out entry))
            {
                entry = entries.Values.FirstOrDefault();
            }
        }

        string longUrl = entry?.ShareUrl ?? string.Empty;
        string shortUrl = entry?.ShortUrl ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(longUrl) && string.IsNullOrWhiteSpace(shortUrl))
        {
            try
            {
                AppResponse<string> shortResponse = await _appTransport
                    .GetAsync<string>(
                        "/reading/user/share/short_url/",
                        [new("target", longUrl)],
                        cancellationToken
                    )
                    .ConfigureAwait(false);

                if (!string.IsNullOrWhiteSpace(shortResponse.Data))
                {
                    shortUrl = shortResponse.Data.Trim();
                }
            }
            catch (PhoenixReadApiHttpException exception) when (exception.StatusCode == 404) { }
        }

        string resolvedUrl = ValueNormalizer.First(longUrl, shortUrl);
        string resolvedShortUrl = ValueNormalizer.First(shortUrl, longUrl);

        return new ShareLink
        {
            Url = resolvedUrl,
            ShortUrl = resolvedShortUrl,
            Title = target.Title,
        };
    }

    internal async Task<ShareLinkTarget?> ResolveShareLinkAsync(
        string value,
        CancellationToken cancellationToken
    )
    {
        if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out Uri? uri))
        {
            throw new ArgumentException("分享链接不是有效的绝对 URL。", nameof(value));
        }

        ShareLinkTarget? direct = ParseTarget(uri);
        if (direct is not null)
        {
            return direct;
        }

        if (!IsShortShareUrl(uri))
        {
            return null;
        }

        Uri? expanded = await ResolveShortUrlAsync(uri, cancellationToken).ConfigureAwait(false);
        return expanded is not null ? ParseTarget(expanded) : null;
    }

    private async Task<Uri?> ResolveShortUrlAsync(Uri uri, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, uri);
        using HttpResponseMessage response = await Runtime
            .HttpTransport.SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        if (response.Headers.Location is { } location)
        {
            return location.IsAbsoluteUri ? location : new Uri(uri, location);
        }

        Uri? finalUri = response.RequestMessage?.RequestUri;
        if (finalUri is not null && !Equals(finalUri, uri))
        {
            return finalUri;
        }

        return null;
    }

    private static bool IsShortShareUrl(Uri uri) =>
        (
            uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
        ) && uri.AbsolutePath.StartsWith("/s/", StringComparison.OrdinalIgnoreCase);

    private static ShareLinkTarget? ParseTarget(Uri uri)
    {
        Dictionary<string, string> query = ParseQuery(uri.Query);
        string dramaId = FirstQuery(query, "series_id", "video_series_id", "book_id", "group_id");
        string videoId = FirstQuery(query, "video_id", "vid", "item_id");
        string postId = FirstQuery(query, "post_id");
        if (postId.Length == 0)
        {
            postId = ExtractPostIdFromEmbeddedParams(query);
        }

        bool hasDrama = ValueNormalizer.IsNumericId(dramaId);
        bool hasVideo = ValueNormalizer.IsNumericId(videoId);
        bool hasPost = ValueNormalizer.IsNumericId(postId);

        if (hasPost && !hasDrama)
        {
            return new PostShareTarget(postId);
        }

        if (hasDrama)
        {
            return new DramaShareTarget(dramaId, hasVideo ? videoId : string.Empty);
        }

        if (hasVideo)
        {
            return new ShortVideoShareTarget(videoId);
        }

        return null;
    }

    private static (
        string Entrance,
        string Key,
        string GroupId,
        AppMultiShareItemData ItemData
    ) BuildShareRequest(ShareTarget target)
    {
        switch (target.Kind)
        {
            case ShareTargetKind.Drama:
            {
                string dramaId = NormalizeDramaId(target.DramaId);
                string videoId = string.IsNullOrWhiteSpace(target.VideoId)
                    ? string.Empty
                    : NormalizeVideoId(target.VideoId);
                string key = videoId.Length > 0 ? $"{dramaId}_{videoId}" : dramaId;
                return (
                    "video_player_share_button",
                    key,
                    dramaId,
                    new AppMultiShareItemData
                    {
                        Title = NullIfEmpty(target.Title),
                        CurrentChapterId = NullIfEmpty(videoId),
                        FirstChapterId = NullIfEmpty(videoId),
                        CoverImage = NullIfEmpty(target.CoverUrl),
                        Description = NullIfEmpty(target.Description),
                    }
                );
            }

            case ShareTargetKind.ShortVideo:
            {
                string videoId = NormalizeVideoId(target.VideoId);
                return (
                    "video_player_share_button",
                    videoId,
                    videoId,
                    new AppMultiShareItemData
                    {
                        Author = NullIfEmpty(target.Author),
                        Title = NullIfEmpty(target.Title),
                        CurrentChapterId = videoId,
                        CoverImage = NullIfEmpty(target.CoverUrl),
                        Description = NullIfEmpty(target.Description),
                    }
                );
            }

            case ShareTargetKind.Post:
            {
                string postId = ValueNormalizer.IsNumericId(target.PostId)
                    ? target.PostId
                    : throw new ArgumentException("帖子 ID 必须为纯数字。", nameof(target));
                return (
                    "post_share_button",
                    postId,
                    postId,
                    new AppMultiShareItemData
                    {
                        Title = NullIfEmpty(target.Title),
                        CoverImage = NullIfEmpty(target.CoverUrl),
                    }
                );
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(target));
        }
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static string ExtractPostIdFromEmbeddedParams(IReadOnlyDictionary<string, string> query)
    {
        foreach (string key in new[] { "zlink", "report_params" })
        {
            if (!query.TryGetValue(key, out string? raw) || string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string decoded = Uri.UnescapeDataString(raw);
            Match match = EmbeddedPostIdRegex().Match(decoded);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }
        }

        return string.Empty;
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        Dictionary<string, string> values = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (
            string item in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
        )
        {
            string[] parts = item.Split('=', 2);
            if (parts.Length == 2)
            {
                values[Uri.UnescapeDataString(parts[0])] = Uri.UnescapeDataString(parts[1]);
            }
        }
        return values;
    }

    private static string FirstQuery(
        IReadOnlyDictionary<string, string> values,
        params string[] names
    )
    {
        foreach (string name in names)
        {
            if (values.TryGetValue(name, out string? value) && value.Length > 0)
            {
                return value;
            }
        }
        return string.Empty;
    }

    [GeneratedRegex(@"""post_id""\s*:\s*""(\d+)""")]
    private static partial Regex EmbeddedPostIdRegex();
}
