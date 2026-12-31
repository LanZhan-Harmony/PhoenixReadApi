using System.Buffers;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using PhoenixReadApi.Internal.Infrastructure.Http;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Shared;

using Drama = PhoenixReadApi.Drama;

/// <summary>
/// 功能服务的通用辅助方法。此类不保存功能状态，也不负责转发公共 API
/// 只提供统一的运行时依赖和共享校验规则。
/// </summary>
internal abstract class PhoenixFeatureService(PhoenixReadClientRuntime runtime)
{
    private static readonly SearchValues<char> InvalidSessionIdChars = SearchValues.Create([
        '\r',
        '\n',
        '\0',
    ]);
    protected PhoenixReadClientRuntime Runtime { get; } = runtime;

    protected PhoenixReadApiOptions _options => Runtime.Options;

    protected PhoenixReadAppTransport _appTransport => Runtime.AppTransport;

    protected PhoenixReadPlaybackTransport _playbackTransport => Runtime.PlaybackTransport;

    protected PhoenixReadWebTransport _webTransport => Runtime.WebTransport;

    protected string UserIsLogin => Runtime.IsAuthenticated ? "1" : "0";

    protected Task<string> GetTextAsync(
        Uri endpoint,
        Uri refererBase,
        string logicalEndpoint,
        CancellationToken cancellationToken,
        int? maxBytes = null
    ) => Runtime.GetTextAsync(endpoint, refererBase, logicalEndpoint, cancellationToken, maxBytes);

    protected static (string Genre, string Scene, string Category) CategoryInfo(
        CatalogCategory category
    ) =>
        category switch
        {
            CatalogCategory.LiveDrama => CategoryInfo(DramaType.LiveDrama),
            CatalogCategory.MotionComic => CategoryInfo(DramaType.MotionComic),
            CatalogCategory.AiDrama => CategoryInfo(DramaType.AiDrama),
            _ => throw new ArgumentException("该分类不支持 App 推荐接口。", nameof(category)),
        };

    protected static (string Genre, string Scene, string Category) CategoryInfo(DramaType type) =>
        type switch
        {
            DramaType.LiveDrama => ("short_play", "default", "真人剧"),
            DramaType.MotionComic => ("comic_series", "comic_series", "漫剧"),
            DramaType.AiDrama => ("ai_series", "ai_series", "AI剧"),
            _ => throw new ArgumentException("短剧内容大类无效。", nameof(type)),
        };

    protected static void ValidateCategory(CatalogCategory category)
    {
        if (!Enum.IsDefined(category))
        {
            throw new ArgumentOutOfRangeException(nameof(category));
        }
    }

    protected static void ValidateRecommendationQuery(RecommendationQuery query)
    {
        _ = CategoryInfo(query.Type);
        if (
            query.Offset is < 0 or > 1_000_000
            || query.SessionId.Length > 4096
            || query.SessionId.AsSpan().ContainsAny(InvalidSessionIdChars)
            || query.SeenIds.Count > 540
        )
        {
            throw new ArgumentException("推荐分类或分页参数无效。", nameof(query));
        }

        foreach (string id in query.SeenIds)
        {
            string value = id.StartsWith("hongguo:", StringComparison.Ordinal) ? id[8..] : id;
            if (!ValueNormalizer.IsNumericId(value))
            {
                throw new ArgumentException("推荐分页含无效剧集 ID。", nameof(query));
            }
        }
    }

    protected static string NormalizeNumericId(
        string value,
        string displayName,
        string? prefix = null,
        string paramName = "value"
    )
    {
        value = (value ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(prefix) && value.StartsWith(prefix, StringComparison.Ordinal))
        {
            value = value[prefix.Length..];
        }

        if (!ValueNormalizer.IsNumericId(value))
        {
            throw new ArgumentException($"{displayName}无效。", paramName);
        }

        return value;
    }

    protected static string NormalizeDramaId(string value) =>
        NormalizeNumericId(value, "红果剧集 ID", "hongguo:", nameof(value));

    protected static string NormalizeVideoId(string value) =>
        NormalizeNumericId(value, "红果视频 ID", "hongguo-cenc://", nameof(value));

    protected static string NormalizeUserId(string value)
    {
        value = (value ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            throw new ArgumentException("账号 ID 不能为空。", nameof(value));
        }

        if (!ValueNormalizer.IsNumericId(value))
        {
            throw new ArgumentException("账号 ID 必须是由数字构成的字符串。", nameof(value));
        }

        return value;
    }

    protected static string NormalizeKeyword(string value)
    {
        value = (value ?? string.Empty).Normalize(NormalizationForm.FormKC).Trim();
        if (value.Length == 0)
        {
            throw new ArgumentException("请输入 1 至 80 个字符的搜索词。", nameof(value));
        }

        int runeCount = 0;
        foreach (Rune rune in value.EnumerateRunes())
        {
            if (Rune.IsControl(rune) || ++runeCount > 80)
            {
                throw new ArgumentException("请输入 1 至 80 个字符的搜索词。", nameof(value));
            }
        }

        return value;
    }

    protected static Task<T> GetOrStartSharedTask<T>(
        ConcurrentDictionary<string, Lazy<Task<T>>> pendingMap,
        string key,
        Func<Task<T>> factory,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        Lazy<Task<T>>? mine = null;
        Lazy<Task<T>> pending = pendingMap.GetOrAdd(key, _ =>
        {
            mine = new Lazy<Task<T>>(factory, LazyThreadSafetyMode.ExecutionAndPublication);
            return mine;
        });

        Task<T> task;
        try
        {
            task = pending.Value;
        }
        catch
        {
            if (ReferenceEquals(pending, mine))
            {
                pendingMap.TryRemove(new KeyValuePair<string, Lazy<Task<T>>>(key, pending));
            }

            throw;
        }

        if (ReferenceEquals(pending, mine))
        {
            _ = task.ContinueWith(
                static (_, state) =>
                {
                    var (map, k, entry) = ((
                        ConcurrentDictionary<string, Lazy<Task<T>>>,
                        string,
                        Lazy<Task<T>>
                    ))
                        state!;
                    map.TryRemove(new KeyValuePair<string, Lazy<Task<T>>>(k, entry));
                },
                (pendingMap, key, pending),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default
            );
        }

        return task;
    }

    protected static bool IsRecoverable(Exception exception) =>
        exception
            is HttpRequestException
                or TimeoutException
                or PhoenixReadApiTransportException
                or PhoenixReadApiHttpException
                or PhoenixReadApiProviderException
                or PhoenixReadApiDeserializationException
                or PhoenixReadApiResponseException
                or PhoenixReadApiMediaException
                or PhoenixReadApiFallbackException;

    protected static string PublicError(Exception? exception) =>
        exception switch
        {
            null => "未执行",
            PhoenixReadApiException api => api.Message,
            OperationCanceledException => "请求已取消",
            TimeoutException => "请求超时",
            _ => string.IsNullOrWhiteSpace(exception.Message) ? "请求失败" : exception.Message,
        };

    protected static PhoenixReadApiException ToApiException(
        string message,
        string endpoint,
        Exception? exception
    )
    {
        if (exception is PhoenixReadApiException api)
        {
            return api;
        }

        return exception switch
        {
            HttpRequestException => new PhoenixReadApiTransportException(
                message,
                endpoint,
                innerException: exception
            ),
            TimeoutException => new PhoenixReadApiTransportException(
                message,
                endpoint,
                innerException: exception
            ),
            JsonException => new PhoenixReadApiDeserializationException(
                message,
                endpoint,
                exception
            ),
            _ => new PhoenixReadApiException(message, endpoint, null, exception),
        };
    }

    protected static List<Drama> MergeDramas(
        IEnumerable<Drama> original,
        IEnumerable<Drama> additions
    )
    {
        List<Drama> output = [];
        Dictionary<string, int> positions = [with(StringComparer.Ordinal)];
        foreach (Drama? drama in original.Concat(additions))
        {
            if (drama.Id.Length == 0)
            {
                continue;
            }

            if (positions.TryGetValue(drama.Id, out int position))
            {
                output[position] = MergeDrama(output[position], drama);
            }
            else
            {
                positions[drama.Id] = output.Count;
                output.Add(drama);
            }
        }

        return output;
    }

    private static Drama MergeDrama(Drama first, Drama second) =>
        new()
        {
            Id = first.Id,
            Title = ValueNormalizer.First(first.Title, second.Title),
            Description = ValueNormalizer.First(first.Description, second.Description),
            CoverUrl = ValueNormalizer.First(first.CoverUrl, second.CoverUrl),
            Category = ValueNormalizer.First(first.Category, second.Category),
            Remark = ValueNormalizer.First(first.Remark, second.Remark),
            Score = first.Score > 0 ? first.Score : second.Score,
            Heat = first.Heat > 0 ? first.Heat : second.Heat,
            OnlineDate = ValueNormalizer.First(first.OnlineDate, second.OnlineDate),
            CreatedAtUnixSeconds =
                first.CreatedAtUnixSeconds > 0
                    ? first.CreatedAtUnixSeconds
                    : second.CreatedAtUnixSeconds,
            EpisodeCount = Math.Max(first.EpisodeCount, second.EpisodeCount),
            Status = first.Status != ReleaseStatus.Unknown ? first.Status : second.Status,
            Tags =
            [
                .. first
                    .Tags.Concat(second.Tags)
                    .Where(static tag => !string.IsNullOrWhiteSpace(tag))
                    .Distinct(StringComparer.Ordinal),
            ],
            Credits = MergeCredits(first.Credits, second.Credits),
            IsAiGenerated = first.IsAiGenerated || second.IsAiGenerated,
            TrailerVideoIds =
                first.TrailerVideoIds.Count > 0 ? first.TrailerVideoIds : second.TrailerVideoIds,
        };

    private static IReadOnlyList<DramaCredit> MergeCredits(
        IReadOnlyList<DramaCredit> first,
        IReadOnlyList<DramaCredit> second
    )
    {
        List<DramaCredit> output = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (DramaCredit? credit in first.Concat(second))
        {
            if (credit?.User is null || credit.User.Id.Length == 0 || !seen.Add(credit.User.Id))
            {
                continue;
            }

            output.Add(credit);
        }

        return output;
    }
}
