using System.Globalization;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Library;
using PhoenixReadApi.Internal.Infrastructure.Http;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Library;

using Audiobook = PhoenixReadApi.Audiobook;
using Drama = PhoenixReadApi.Drama;
using Post = PhoenixReadApi.Post;
using ShortVideo = PhoenixReadApi.ShortVideo;
using User = PhoenixReadApi.User;
using VideoAlbum = PhoenixReadApi.VideoAlbum;

/// <summary>阅读历史及播放进度上报服务。</summary>
internal sealed class HistoryService : LibraryServiceBase
{
    internal HistoryService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal Task<HistoryPage<Drama>> GetDramaHistoryAsync(
        int offset,
        bool querySoftDeleted,
        long minReadAtUnixMilliseconds,
        CancellationToken cancellationToken
    ) =>
        FetchHistoryAsync(
            bookType: "2",
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            static (item, id, videoId, ep, title, cover) =>
                videoId.Length == 0 && id.Length == 0
                    ? null
                    : new Drama
                    {
                        Id = id,
                        Title = title,
                        CoverUrl = cover,
                        EpisodeCount = Math.Max(0, item.EpisodeCount),
                    },
            cancellationToken
        );

    internal Task<HistoryPage<VideoAlbum>> GetVideoAlbumHistoryAsync(
        int offset,
        bool querySoftDeleted,
        long minReadAtUnixMilliseconds,
        CancellationToken cancellationToken
    ) =>
        FetchHistoryAsync(
            bookType: "3",
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            static (item, id, _, _, title, cover) =>
                id.Length == 0
                    ? null
                    : new VideoAlbum
                    {
                        Id = id,
                        Title = title,
                        CoverUrl = cover,
                        VideoCount = Math.Max(0, item.EpisodeCount),
                    },
            cancellationToken
        );

    internal Task<HistoryPage<ShortVideo>> GetShortVideoHistoryAsync(
        int offset,
        bool querySoftDeleted,
        long minReadAtUnixMilliseconds,
        CancellationToken cancellationToken
    ) =>
        FetchHistoryAsync(
            bookType: "4",
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            static (item, id, videoId, _, title, cover) =>
            {
                string effectiveVid = ValueNormalizer.First(videoId, id);
                return effectiveVid.Length == 0
                    ? null
                    : new ShortVideo
                    {
                        Id = ValueNormalizer.First(id, effectiveVid),
                        Title = title,
                        CoverUrl = cover,
                        Author = new User
                        {
                            Name = item.PugcUserName,
                            AvatarUrl = item.PugcUserAvatar,
                        },
                        LikeCount = Math.Max(0, item.DiggCount),
                        PlayCount = Math.Max(0, item.PlayCount),
                    };
            },
            cancellationToken
        );

    internal Task<HistoryPage<Post>> GetPostHistoryAsync(
        int offset,
        bool querySoftDeleted,
        long minReadAtUnixMilliseconds,
        CancellationToken cancellationToken
    ) =>
        FetchHistoryAsync(
            bookType: "5",
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            static (item, id, _, _, title, cover) =>
                id.Length == 0
                    ? null
                    : new Post
                    {
                        Id = id,
                        Title = title,
                        Text = title,
                        Images = !string.IsNullOrWhiteSpace(cover)
                            ? [new PostImage { Url = cover }]
                            : [],
                        Author = new User
                        {
                            Name = item.PugcUserName,
                            AvatarUrl = item.PugcUserAvatar,
                        },
                    },
            cancellationToken
        );

    internal async Task<HistoryPage<BookHistoryItem>> GetBookHistoryAsync(
        int offset,
        bool querySoftDeleted,
        long minReadAtUnixMilliseconds,
        CancellationToken cancellationToken
    )
    {
        AppHistoryData data = await FetchHistoryDataAsync(
                bookType: "0",
                offset,
                querySoftDeleted,
                minReadAtUnixMilliseconds,
                cancellationToken
            )
            .ConfigureAwait(false);
        List<HistoryItem<BookHistoryItem>> items =
            data.Items.Count > 0 ? new(data.Items.Count) : [];
        foreach (AppHistoryItem raw in data.Items)
        {
            if (raw is null)
            {
                continue;
            }

            string id = ResolveTargetId(raw, raw.Video ?? new());
            if (id.Length == 0)
            {
                continue;
            }

            string title = ValueNormalizer.First(
                raw.BookName,
                raw.Title,
                raw.Video?.Title ?? string.Empty
            );
            string cover = ValueNormalizer.First(
                raw.ThumbUrl,
                raw.CoverUrl,
                raw.Video?.CoverUrl ?? string.Empty
            );
            BookHistoryItem target =
                raw.GenreType == 110
                    ? new BookHistoryItem(
                        new Comic
                        {
                            Id = id,
                            Title = title,
                            CoverUrl = cover,
                        }
                    )
                    : new BookHistoryItem(
                        new Novel
                        {
                            Id = id,
                            Title = title,
                            CoverUrl = cover,
                        }
                    );

            items.Add(
                MapHistoryItem(
                    raw,
                    target,
                    videoId: string.Empty,
                    episodeNumber: 0,
                    chapterIndex: Math.Max(0, raw.ChapterIndex)
                )
            );
        }

        return new HistoryPage<BookHistoryItem>
        {
            Items = items,
            Total = data.Total,
            NextOffset = data.NextOffset,
            HasMore = data.HasMore,
        };
    }

    internal Task<HistoryPage<Audiobook>> GetAudiobookHistoryAsync(
        int offset,
        bool querySoftDeleted,
        long minReadAtUnixMilliseconds,
        CancellationToken cancellationToken
    ) =>
        FetchHistoryAsync(
            bookType: "1",
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            static (item, id, _, _, title, cover) =>
                id.Length == 0
                    ? null
                    : new Audiobook
                    {
                        Id = id,
                        Title = title,
                        CoverUrl = cover,
                        SourceNovelId =
                            !string.IsNullOrWhiteSpace(item.ListenBookId)
                            && !string.Equals(item.ListenBookId, id, StringComparison.Ordinal)
                                ? item.ListenBookId
                                : string.Empty,
                    },
            cancellationToken
        );

    private async Task<HistoryPage<T>> FetchHistoryAsync<T>(
        string bookType,
        int offset,
        bool querySoftDeleted,
        long minReadAtUnixMilliseconds,
        Func<AppHistoryItem, string, string, int, string, string, T?> targetMapper,
        CancellationToken cancellationToken
    )
        where T : class
    {
        AppHistoryData data = await FetchHistoryDataAsync(
                bookType,
                offset,
                querySoftDeleted,
                minReadAtUnixMilliseconds,
                cancellationToken
            )
            .ConfigureAwait(false);
        List<HistoryItem<T>> items = data.Items.Count > 0 ? new(data.Items.Count) : [];
        foreach (AppHistoryItem raw in data.Items)
        {
            if (raw is null)
            {
                continue;
            }

            AppHistoryVideoData video = raw.Video ?? new();
            string targetId = ResolveTargetId(raw, video);
            string videoId = ValueNormalizer.First(raw.VideoId, raw.VideoIdAlias, video.VideoId);
            int ep = raw.EpisodeNumber > 0 ? raw.EpisodeNumber : video.EpisodeNumber;
            string title = ValueNormalizer.First(raw.BookName, raw.Title, video.Title);
            string cover = ValueNormalizer.First(raw.ThumbUrl, raw.CoverUrl, video.CoverUrl);
            T? target = targetMapper(raw, targetId, videoId, ep, title, cover);
            if (target is null)
            {
                continue;
            }

            items.Add(MapHistoryItem(raw, target, videoId, ep, Math.Max(0, raw.ChapterIndex)));
        }

        return new HistoryPage<T>
        {
            Items = items,
            Total = data.Total,
            NextOffset = data.NextOffset,
            HasMore = data.HasMore,
        };
    }

    private async Task<AppHistoryData> FetchHistoryDataAsync(
        string bookType,
        int offset,
        bool querySoftDeleted,
        long minReadAtUnixMilliseconds,
        CancellationToken cancellationToken
    )
    {
        if (offset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "偏移量不能为负数。");
        }
        AppResponse<AppHistoryData> response = await _appTransport
            .GetAsync<AppHistoryData>(
                "/reading/bookapi/read_history/list/v",
                [
                    new("book_type", bookType),
                    new("limit", "0"),
                    new("is_first_load", "false"),
                    new("offset", offset.ToString(CultureInfo.InvariantCulture)),
                    new("query_soft_deleted", querySoftDeleted ? "true" : "false"),
                    new(
                        "last_min_read_timestamp_ms",
                        minReadAtUnixMilliseconds.ToString(CultureInfo.InvariantCulture)
                    ),
                    new("full_field", "false"),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);
        return response.Data ?? new();
    }

    private static string ResolveTargetId(AppHistoryItem raw, AppHistoryVideoData video) =>
        ValueNormalizer.First(raw.BookIdString, raw.SeriesId, raw.BookId, video.SeriesId);

    private static HistoryItem<T> MapHistoryItem<T>(
        AppHistoryItem raw,
        T target,
        string videoId,
        int episodeNumber,
        int chapterIndex
    ) =>
        new()
        {
            Id = raw.Id,
            Target = target,
            VideoId = videoId,
            EpisodeNumber = episodeNumber,
            ChapterIndex = chapterIndex,
            CurrentPositionMs = Math.Max(raw.CurrentPositionMs, raw.CurrentPositionAlias),
            AccumulatedPlayTimeMs = Math.Max(0, raw.AccumulatedPlayTimeMs),
            DurationMs = Math.Max(0, raw.DurationMs),
            UpdatedAtUnixMilliseconds = Math.Max(
                Math.Max(0, raw.UpdatedAtUnixMilliseconds),
                Math.Max(0, raw.ReadTimestampMilliseconds)
            ),
        };

    internal async Task<ProgressRecord?> GetProgressAsync(
        ProgressQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!Enum.IsDefined(query.ContentType))
        {
            throw new ArgumentOutOfRangeException(nameof(query), "不支持的进度查询内容类型。");
        }

        string normalizedTargetId = NormalizeNumericId(
            query.TargetId,
            "目标作品 ID",
            query.ContentType is PhoenixContentType.Drama ? "hongguo:" : null,
            nameof(query)
        );
        long numericTargetId = ParseInt64Id(normalizedTargetId, "目标作品 ID", nameof(query));
        IReadOnlyList<ProgressRecord> records = await GetProgressAsync([query], cancellationToken)
            .ConfigureAwait(false);
        return records.FirstOrDefault(r =>
            r.ContentType == query.ContentType
            && long.TryParse(
                r.TargetId,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out long recordTargetId
            )
            && recordTargetId == numericTargetId
        );
    }

    internal async Task<IReadOnlyList<ProgressRecord>> GetProgressAsync(
        IEnumerable<ProgressQuery> queries,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(queries);
        Dictionary<string, List<long>> grouped = [];
        int count = 0;

        foreach (ProgressQuery query in queries)
        {
            if (query is null)
            {
                continue;
            }

            if (!Enum.IsDefined(query.ContentType))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(queries),
                    "不支持的进度查询内容类型。"
                );
            }

            string targetId = NormalizeNumericId(
                query.TargetId,
                "目标作品 ID",
                query.ContentType is PhoenixContentType.Drama ? "hongguo:" : null,
                nameof(queries)
            );
            long numericId = ParseInt64Id(targetId, "目标作品 ID", nameof(queries));
            string key = ((int)query.ContentType).ToString(CultureInfo.InvariantCulture);
            if (!grouped.TryGetValue(key, out List<long>? ids))
            {
                ids = [];
                grouped[key] = ids;
            }

            if (!ids.Contains(numericId))
            {
                ids.Add(numericId);
            }

            count++;
        }

        if (count == 0)
        {
            throw new ArgumentException("至少需要指定一个待查询的作品。", nameof(queries));
        }

        Dictionary<string, IReadOnlyList<long>> bookIds = [];
        foreach (KeyValuePair<string, List<long>> pair in grouped)
        {
            bookIds[pair.Key] = pair.Value;
        }

        AppReadProgressGetPayload payload = new() { BookIds = bookIds };
        byte[] body = JsonAotSerializer.SerializeToUtf8Bytes(payload);
        string rawJson = await _appTransport
            .PostRawStringAsync("/reading/bookapi/read_progress/get/v", body, cancellationToken)
            .ConfigureAwait(false);
        AppReadProgressGetData? response = JsonAotSerializer.Deserialize<AppReadProgressGetData>(
            rawJson
        );
        if (response is null)
        {
            throw new PhoenixReadApiResponseException(
                "进度查询响应解析失败。",
                "read_progress_get"
            );
        }

        if (response.Code != 0)
        {
            throw new PhoenixReadApiProviderException(
                string.IsNullOrWhiteSpace(response.Message) ? "进度查询失败。" : response.Message,
                response.Code.ToString(CultureInfo.InvariantCulture),
                "read_progress_get"
            );
        }

        List<ProgressRecord> records = [];
        foreach (AppReadProgressBookItem item in response.Data ?? [])
        {
            if (item is null || string.IsNullOrWhiteSpace(item.BookId))
            {
                continue;
            }

            records.Add(
                new ProgressRecord
                {
                    ContentType = Enum.IsDefined((PhoenixContentType)item.BookType)
                        ? (PhoenixContentType)item.BookType
                        : PhoenixContentType.Book,
                    TargetId = item.BookId,
                    ChapterId = item.ItemId,
                    Title = item.Title,
                    ChapterNumber = Math.Max(0, item.RealChapterOrder),
                    GenreType = item.GenreType,
                    OverallProgressRate = item.ProgressRate,
                    PageProgressRate = float.TryParse(
                        item.PageProgressRate,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out float parsedPageRate
                    )
                        ? parsedPageRate
                        : 0f,
                    ParagraphId = item.ParagraphId,
                    ParagraphOffset = Math.Max(0, item.ParagraphOffset),
                    Position = item.ProgressPosInfoV2 is { } pos
                        ? new ReadingPosition
                        {
                            StartContainerIndex = pos.StartContainerIndex,
                            StartElementIndex = pos.StartElementIndex,
                            StartElementOffset = pos.StartElementOffset,
                        }
                        : null,
                    UpdatedAtUnixMilliseconds =
                        item.ReadTimestampMs > 0
                            ? item.ReadTimestampMs
                            : Math.Max(0, item.ReadTimestampSeconds) * 1000L,
                }
            );
        }

        foreach (AppReadProgressVideoItem video in response.VideoData ?? [])
        {
            if (video is null || string.IsNullOrWhiteSpace(video.SeriesId))
            {
                continue;
            }

            records.Add(
                new ProgressRecord
                {
                    ContentType = Enum.IsDefined((PhoenixContentType)video.BookType)
                        ? (PhoenixContentType)video.BookType
                        : PhoenixContentType.Drama,
                    TargetId = video.SeriesId,
                    VideoId = video.VideoId,
                    EpisodeNumber = Math.Max(0, video.VideoIndex),
                    CurrentPositionMs = Math.Max(0, video.CurrentPlayTime),
                    DurationMs = Math.Max(0, video.CurrentTotalTime),
                    AccumulatedPlayTimeMs = Math.Max(0, video.PlayerCumulativeTotalDuration),
                    UpdatedAtUnixMilliseconds = Math.Max(0, video.LastWatchTime),
                }
            );
        }

        return records;
    }

    internal async Task<PhoenixOperationResult> ReportHistoryAsync(
        IEnumerable<HistoryUpdate> updates,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(updates);
        List<AppReadHistoryUpdateItem> items = [];
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        foreach (HistoryUpdate update in updates)
        {
            if (update is null)
            {
                continue;
            }

            if (!Enum.IsDefined(update.ContentType))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(updates),
                    "不支持的历史记录内容类型。"
                );
            }

            string targetId = NormalizeNumericId(
                update.TargetId,
                "目标作品 ID",
                update.ContentType is PhoenixContentType.Drama ? "hongguo:" : null,
                nameof(updates)
            );
            long bookId = ParseInt64Id(targetId, "目标作品 ID", nameof(updates));
            bool isVideoType =
                update.ContentType
                is PhoenixContentType.Drama
                    or PhoenixContentType.VideoAlbum
                    or PhoenixContentType.ShortVideo;

            long videoId = 0;
            if (isVideoType)
            {
                string rawVid =
                    update.ContentType == PhoenixContentType.ShortVideo
                        ? ValueNormalizer.First(update.VideoId, targetId)
                        : update.VideoId;
                videoId = ParseInt64Id(NormalizeVideoId(rawVid), "视频 ID", nameof(updates));
            }

            long timestamp =
                update.UpdatedAtUnixMilliseconds > 0 ? update.UpdatedAtUnixMilliseconds : nowMs;
            long currentPosition = isVideoType ? Math.Max(0, update.CurrentPositionMs) : 0;
            long accumulated = isVideoType
                ? (
                    update.AccumulatedPlayTimeMs > 0
                        ? update.AccumulatedPlayTimeMs
                        : currentPosition
                )
                : 0;
            bool isTextOrAudioBook =
                update.ContentType is PhoenixContentType.Book or PhoenixContentType.Audiobook;

            items.Add(
                new AppReadHistoryUpdateItem
                {
                    BookId = bookId,
                    BookType = (int)update.ContentType,
                    ChapterIndex = isTextOrAudioBook ? Math.Max(0, update.ChapterIndex) : 0,
                    CurrentPlayPosition = currentPosition,
                    IsDelete = false,
                    ListenBookId =
                        update.ContentType == PhoenixContentType.Audiobook
                        && !string.IsNullOrWhiteSpace(update.AudiobookId)
                            ? update.AudiobookId.Trim()
                            : null,
                    PlayerAccumulateTotalTime = accumulated,
                    ReadTimestampMs = timestamp,
                    ToneId =
                        update.ContentType == PhoenixContentType.Audiobook
                            ? Math.Max(0, update.ToneId)
                            : 0,
                    UpdateTimestampMs = isTextOrAudioBook ? timestamp : 0,
                    UseSoftDelete = false,
                    VideoId = videoId,
                    VideoIndex = isVideoType
                        ? (update.EpisodeNumber > 0 ? update.EpisodeNumber : 1)
                        : 0,
                }
            );
        }

        if (items.Count == 0)
        {
            throw new ArgumentException("至少需要指定一条待上报的历史记录。", nameof(updates));
        }

        AppReadHistoryUpdatePayload payload = new() { Items = items };
        AppResponse<AppOperationResponse> response = await _appTransport
            .PostAsync<AppReadHistoryUpdatePayload, AppOperationResponse>(
                "/reading/bookapi/read_history/update/v",
                payload,
                commentRequest: false,
                cancellationToken,
                retryMode: AppRequestRetryMode.NoRetry
            )
            .ConfigureAwait(false);
        return Succeeded(response.Message);
    }

    internal async Task<PhoenixOperationResult> ReportProgressAsync(
        IEnumerable<ProgressUpdate> updates,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(updates);
        List<AppReadProgressUploadItem> books = [];
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        foreach (ProgressUpdate update in updates)
        {
            if (update is null)
            {
                continue;
            }

            if (
                !Enum.IsDefined(update.ContentType)
                || update.ContentType == PhoenixContentType.Post
            )
            {
                throw new ArgumentOutOfRangeException(
                    nameof(updates),
                    "精细进度上报仅支持小说、漫画、有声书、短剧、合集与短视频。"
                );
            }

            string bookId = NormalizeNumericId(
                update.TargetId,
                "目标作品 ID",
                update.ContentType is PhoenixContentType.Drama ? "hongguo:" : null,
                nameof(updates)
            );
            bool isVideoType =
                update.ContentType
                is PhoenixContentType.Drama
                    or PhoenixContentType.VideoAlbum
                    or PhoenixContentType.ShortVideo;
            string rawItemId = isVideoType
                ? (
                    update.ContentType == PhoenixContentType.ShortVideo
                        ? ValueNormalizer.First(update.VideoId, bookId)
                        : update.VideoId
                )
                : update.ChapterId;
            string itemId = NormalizeNumericId(
                rawItemId,
                isVideoType ? "视频 ID" : "章节 ID",
                isVideoType ? "hongguo-cenc://" : null,
                nameof(updates)
            );
            long timestamp =
                update.UpdatedAtUnixMilliseconds > 0 ? update.UpdatedAtUnixMilliseconds : nowMs;

            books.Add(
                new AppReadProgressUploadItem
                {
                    BookId = bookId,
                    BookType = (int)update.ContentType,
                    ChannelId = update.ChannelId,
                    CheckTimestamp = false,
                    CurrentChannelId = update.CurrentChannelId,
                    CurrentPlayTime = Math.Max(0, update.CurrentPositionMs),
                    GenreType = update.GenreType,
                    IsListenMode = false,
                    IsLocalBook = false,
                    ItemId = itemId,
                    ItemProgressRate = update.ChapterProgressPercent,
                    ListenAndRead = false,
                    PageIndex = Math.Max(0, update.PageIndex),
                    PageProgressRate = update.PageProgressRate,
                    ParagraphId = update.ParagraphId,
                    ParagraphOffset = Math.Max(0, update.ParagraphOffset),
                    PlayerCumulativeTotalDuration = Math.Max(0, update.AccumulatedPlayTimeMs),
                    ProgressPosInfoV2 = update.Position is { } pos
                        ? new AppReadProgressPosition
                        {
                            StartContainerIndex = pos.StartContainerIndex,
                            StartElementIndex = pos.StartElementIndex,
                            StartElementOffset = pos.StartElementOffset,
                        }
                        : null,
                    ProgressRate = update.OverallProgressRate,
                    ProgressType = 0,
                    ReadTimestampMs = timestamp,
                    ToneId = update.ToneId,
                    VideoIndex = 0,
                }
            );
        }

        if (books.Count == 0)
        {
            throw new ArgumentException("至少需要指定一条待上报的精细进度。", nameof(updates));
        }

        AppReadProgressUploadPayload payload = new() { Books = books };
        AppResponse<AppOperationResponse> response = await _appTransport
            .PostAsync<AppReadProgressUploadPayload, AppOperationResponse>(
                "/reading/bookapi/read_progress/upload/v",
                payload,
                commentRequest: false,
                cancellationToken,
                retryMode: AppRequestRetryMode.NoRetry
            )
            .ConfigureAwait(false);
        return Succeeded(response.Message);
    }

    internal async Task<PhoenixOperationResult> DeleteHistoryAsync(
        IEnumerable<HistoryDeleteEntry> entries,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(entries);
        List<AppReadHistoryUpdateItem> items = [];
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        foreach (HistoryDeleteEntry entry in entries)
        {
            if (entry is null)
            {
                continue;
            }

            if (!Enum.IsDefined(entry.ContentType))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(entries),
                    "不支持的历史记录内容类型。"
                );
            }

            string targetId = NormalizeNumericId(
                entry.TargetId,
                "目标作品 ID",
                entry.ContentType is PhoenixContentType.Drama ? "hongguo:" : null,
                nameof(entries)
            );
            long bookId = ParseInt64Id(targetId, "目标作品 ID", nameof(entries));
            bool isVideoType =
                entry.ContentType
                is PhoenixContentType.Drama
                    or PhoenixContentType.VideoAlbum
                    or PhoenixContentType.ShortVideo;

            long videoId =
                entry.ContentType == PhoenixContentType.ShortVideo
                    ? ParseInt64Id(NormalizeVideoId(targetId), "视频 ID", nameof(entries))
                    : 0;

            items.Add(
                new AppReadHistoryUpdateItem
                {
                    BookId = bookId,
                    BookType = (int)entry.ContentType,
                    ChapterIndex = 0,
                    CurrentPlayPosition = 0,
                    IsDelete = true,
                    ListenBookId = null,
                    PlayerAccumulateTotalTime = 0,
                    ReadTimestampMs = 0,
                    UpdateTimestampMs = nowMs,
                    UseSoftDelete = isVideoType,
                    VideoId = videoId,
                    VideoIndex = isVideoType
                        ? (entry.EpisodeNumber > 0 ? entry.EpisodeNumber : 1)
                        : 0,
                }
            );
        }

        if (items.Count == 0)
        {
            throw new ArgumentException("至少需要指定一条待删除的历史记录。", nameof(entries));
        }

        AppReadHistoryUpdatePayload payload = new() { Items = items };
        AppResponse<AppOperationResponse> response = await _appTransport
            .PostAsync<AppReadHistoryUpdatePayload, AppOperationResponse>(
                "/reading/bookapi/read_history/update/v",
                payload,
                commentRequest: false,
                cancellationToken,
                retryMode: AppRequestRetryMode.NoRetry
            )
            .ConfigureAwait(false);
        return Succeeded(response.Message);
    }

    internal Task<PhoenixOperationResult> DeleteHistoryAsync(
        string dramaId,
        string videoId,
        CancellationToken cancellationToken
    ) => DeleteHistoryAsync([HistoryDeleteEntry.FromDrama(dramaId)], cancellationToken);

    private static long ParseInt64Id(string normalizedId, string displayName, string paramName)
    {
        if (
            !long.TryParse(
                normalizedId,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out long value
            )
        )
        {
            throw new ArgumentException($"{displayName}超出 64 位整数范围。", paramName);
        }

        return value;
    }
}
