using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Audiobook;
using PhoenixReadApi.Internal.Contracts.App.Book;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Book;

using Audiobook = PhoenixReadApi.Audiobook;
using Drama = PhoenixReadApi.Drama;
using User = PhoenixReadApi.User;

/// <summary>小说、漫画与有声听书详情及批量元数据查询服务。</summary>
internal sealed class BookService : PhoenixFeatureService
{
    private const int MaxBatchSize = 50;
    private const int MaxComicThumbnailBatchSize = 100;
    private const int SameAuthorCellShowType = 362;

    internal BookService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<NovelDetails> GetNovelDetailsAsync(
        string novelId,
        CancellationToken cancellationToken
    )
    {
        novelId = NormalizeBookId(novelId, nameof(novelId));
        AppBookDirectoryData data = await FetchDirectoryAsync(
                novelId,
                bookType: "0",
                cancellationToken
            )
            .ConfigureAwait(false);

        AppBookDetailInfoDto info = data.BookInfo ?? new();
        Novel novel = MapNovel(info, novelId);
        if (novel.Id.Length == 0 || (novel.Title.Length == 0 && data.ItemDataList.Count == 0))
        {
            throw new PhoenixReadApiResponseException(
                "服务端未返回有效的小说详情。",
                "novel_detail"
            );
        }

        List<NovelChapter> chapters = new(data.ItemDataList.Count);
        int index = 0;
        foreach (AppBookChapterDto ch in data.ItemDataList)
        {
            if (string.IsNullOrWhiteSpace(ch.ItemId))
            {
                continue;
            }

            index++;
            chapters.Add(
                new NovelChapter
                {
                    Id = ch.ItemId,
                    Title = ch.Title,
                    VolumeName = ch.VolumeName,
                    ChapterNumber = index,
                    WordCount = Math.Max(0, ch.ChapterWordNumber),
                    PublishedAtUnixSeconds = Math.Max(0, ch.FirstPassTime),
                }
            );
        }

        return new NovelDetails { Novel = novel, Chapters = chapters };
    }

    internal async Task<ComicDetails> GetComicDetailsAsync(
        string comicId,
        CancellationToken cancellationToken
    )
    {
        comicId = NormalizeBookId(comicId, nameof(comicId));

        Task<AppResponse<AppComicDetailData>> comicTask =
            _appTransport.GetAsync<AppComicDetailData>(
                "/reading/bookapi/comic_tab/comic_detail/v",
                [new("lite", "false"), new("book_id", comicId)],
                cancellationToken
            );
        Task<AppBookDirectoryData> dirTask = FetchDirectoryAsync(
            comicId,
            bookType: "0",
            cancellationToken
        );

        await Task.WhenAll(comicTask, dirTask).ConfigureAwait(false);
        AppBookDetailInfoDto? primary = comicTask.Result.Data?.ComicData;
        AppComicRecData? recData = comicTask.Result.Data?.RecData;
        AppBookDirectoryData dir = dirTask.Result;
        AppBookDetailInfoDto? fallback = dir.BookInfo;

        Comic comic = MapComic(primary, fallback, comicId);
        if (comic.Id.Length == 0 || (comic.Title.Length == 0 && dir.ItemDataList.Count == 0))
        {
            throw new PhoenixReadApiResponseException(
                "服务端未返回有效的漫画详情。",
                "comic_detail"
            );
        }

        List<ComicChapter> chapters = new(dir.ItemDataList.Count);
        int index = 0;
        foreach (AppBookChapterDto ch in dir.ItemDataList)
        {
            if (string.IsNullOrWhiteSpace(ch.ItemId))
            {
                continue;
            }

            index++;
            chapters.Add(
                new ComicChapter
                {
                    Id = ch.ItemId,
                    Title = ch.Title,
                    VolumeName = ch.VolumeName,
                    ChapterNumber = index,
                    PublishedAtUnixSeconds = Math.Max(0, ch.FirstPassTime),
                }
            );
        }

        IReadOnlyList<Comic> recommendedComics = MapBooks(
            recData?.RecComicData,
            static item => MapComic(item, null, item.BookId),
            requireId: true
        );
        IReadOnlyList<Novel> relatedNovels = MapBooks(
            recData?.RecBookData,
            static item => MapNovel(item, item.BookId),
            requireId: true
        );

        return new ComicDetails
        {
            Comic = comic,
            Chapters = chapters,
            RecommendedComics = recommendedComics,
            RelatedNovels = relatedNovels,
        };
    }

    internal async Task<IReadOnlyDictionary<string, string>> GetComicChapterThumbnailsAsync(
        IEnumerable<string> chapterIds,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(chapterIds);
        List<string> normalizedIds = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (string? raw in chapterIds)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string id = NormalizeBookId(raw, nameof(chapterIds));
            if (seen.Add(id))
            {
                normalizedIds.Add(id);
            }
        }

        if (normalizedIds.Count == 0)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        Dictionary<string, string> thumbnails = new(normalizedIds.Count, StringComparer.Ordinal);
        for (int i = 0; i < normalizedIds.Count; i += MaxComicThumbnailBatchSize)
        {
            List<string> batch = normalizedIds.GetRange(
                i,
                Math.Min(MaxComicThumbnailBatchSize, normalizedIds.Count - i)
            );
            AppResponse<IReadOnlyList<AppChapterToneInfoData>> response = await _appTransport
                .GetAsync<IReadOnlyList<AppChapterToneInfoData>>(
                    "/reading/bookapi/directory/all_infos/v",
                    [
                        new("item_ids", string.Join(",", batch)),
                        new("with_virtual_directory", "false"),
                        new("with_chapter_abstract", "false"),
                        new("without_tone_infos", "true"),
                        new("ug_lock_mode", "0"),
                        new("directory_source", "1"),
                    ],
                    cancellationToken
                )
                .ConfigureAwait(false);

            foreach (AppChapterToneInfoData item in response.Data ?? [])
            {
                if (
                    !string.IsNullOrWhiteSpace(item.ItemId)
                    && !string.IsNullOrWhiteSpace(item.ChapterThumbUrl)
                )
                {
                    thumbnails[item.ItemId.Trim()] = item.ChapterThumbUrl.Trim();
                }
            }
        }

        return thumbnails;
    }

    internal async Task<AudiobookDetails> GetAudiobookDetailsAsync(
        string audiobookId,
        CancellationToken cancellationToken
    )
    {
        audiobookId = NormalizeBookId(audiobookId, nameof(audiobookId));

        Task<AppResponse<AppBookDetailInfoDto>> audioTask =
            _appTransport.GetAsync<AppBookDetailInfoDto>(
                "/reading/bookapi/audio/detail/",
                [new("book_id", audiobookId)],
                cancellationToken
            );
        Task<AppBookDirectoryData> dirTask = FetchDirectoryAsync(
            audiobookId,
            bookType: "1",
            cancellationToken
        );
        await Task.WhenAll(audioTask, dirTask).ConfigureAwait(false);
        AppBookDetailInfoDto? primary = audioTask.Result.Data;
        AppBookDirectoryData dir = dirTask.Result;
        AppBookDetailInfoDto? fallback = dir.BookInfo;

        Audiobook audiobook = MapAudiobook(primary, fallback, audiobookId);
        if (
            audiobook.Id.Length == 0
            || (audiobook.Title.Length == 0 && dir.ItemDataList.Count == 0)
        )
        {
            throw new PhoenixReadApiResponseException(
                "服务端未返回有效的有声书详情。",
                "audio_detail"
            );
        }

        List<AudiobookChapter> chapters = new(dir.ItemDataList.Count);
        int index = 0;
        foreach (AppBookChapterDto ch in dir.ItemDataList)
        {
            if (string.IsNullOrWhiteSpace(ch.ItemId))
            {
                continue;
            }

            index++;
            chapters.Add(
                new AudiobookChapter
                {
                    Id = ch.ItemId,
                    Title = ch.Title,
                    VolumeName = ch.VolumeName,
                    ChapterNumber = index,
                    PublishedAtUnixSeconds = Math.Max(0, ch.FirstPassTime),
                }
            );
        }

        return new AudiobookDetails { Audiobook = audiobook, Chapters = chapters };
    }

    internal async Task<IReadOnlyList<Novel>> GetNovelSameAuthorNovelsAsync(
        string novelId,
        CancellationToken cancellationToken
    )
    {
        novelId = NormalizeBookId(novelId, nameof(novelId));
        AppResponse<IReadOnlyList<AppRecommendCellData>> response = await _appTransport
            .GetAsync<IReadOnlyList<AppRecommendCellData>>(
                "/reading/bookapi/plan/v:version/",
                [
                    new("scene", "10"),
                    new("from", "detailpage_booklist"),
                    new("book_id", novelId),
                    new("limit", "0"),
                    new("offset", "0"),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);

        List<Novel> novels = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (AppRecommendCellData cell in response.Data ?? [])
        {
            if (cell.ShowType != SameAuthorCellShowType || cell.BookData.Count == 0)
            {
                continue;
            }

            foreach (AppBookDetailInfoDto item in cell.BookData)
            {
                if (!string.IsNullOrWhiteSpace(item.BookId) && seen.Add(item.BookId))
                {
                    novels.Add(MapNovel(item, item.BookId));
                }
            }
        }

        return novels;
    }

    internal async Task<IReadOnlyList<Novel>> GetNovelRelatedNovelsAsync(
        string novelId,
        CancellationToken cancellationToken
    )
    {
        novelId = NormalizeBookId(novelId, nameof(novelId));
        AppResponse<IReadOnlyList<AppBookDetailInfoDto>> response = await _appTransport
            .GetAsync<IReadOnlyList<AppBookDetailInfoDto>>(
                "/reading/reader/book/lastpage/recommend/v:version/",
                [
                    new("book_id", novelId),
                    new("change_type", "3"),
                    new("from", "detailpage"),
                    new("limit", "10"),
                    new("type", "0"),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);

        return MapBooks(response.Data, static item => MapNovel(item, item.BookId), requireId: true);
    }

    internal async Task<IReadOnlyList<NovelAdaptationItem>> GetNovelAdaptationsAsync(
        string novelId,
        CancellationToken cancellationToken
    )
    {
        novelId = NormalizeBookId(novelId, nameof(novelId));
        AppResponse<AppRecommendDataPlanData> response = await _appTransport
            .GetAsync<AppRecommendDataPlanData>(
                "/reading/reader/book/recommend_data_plan/v:version/",
                [new("source", "5"), new("book_id", novelId)],
                cancellationToken
            )
            .ConfigureAwait(false);

        List<NovelAdaptationItem> items = [];
        foreach (AppRecommendCellData cell in response.Data?.CellData ?? [])
        {
            foreach (AppRecommendVideoData video in cell.VideoData)
            {
                if (string.IsNullOrWhiteSpace(video.SeriesId))
                {
                    continue;
                }

                items.Add(
                    new Drama
                    {
                        Id = video.SeriesId,
                        Title = video.Title,
                        Description = video.VideoDescription,
                        CoverUrl = video.Cover,
                        Score = ValueNormalizer.Score(video.Score),
                        EpisodeCount = Math.Max(0, video.EpisodeCount),
                        PlayCount = Math.Max(0, video.PlayCount),
                    }
                );
            }

            foreach (AppBookDetailInfoDto book in cell.BookData)
            {
                if (!string.IsNullOrWhiteSpace(book.BookId))
                {
                    items.Add(MapAudiobook(book, null, book.BookId));
                }
            }
        }

        return items;
    }

    internal async Task<AudiobookRecommendations> GetAudiobookRecommendationsAsync(
        string audiobookId,
        CancellationToken cancellationToken
    )
    {
        audiobookId = NormalizeBookId(audiobookId, nameof(audiobookId));
        AppAudiobookRecommendResponse response = await _appTransport
            .GetRootAsync<AppAudiobookRecommendResponse>(
                "/reading/reader/recommend/book/",
                [
                    new("book_id", audiobookId),
                    new("enable_page", "false"),
                    new("genre_type", "1"),
                    new("offset", "0"),
                    new("book_num", "12"),
                    new("recommend_type", "1"),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(response.Code) && response.Code != "0")
        {
            throw new PhoenixReadApiProviderException(
                string.IsNullOrWhiteSpace(response.Message)
                    ? $"有声听书推荐接口返回业务错误（{response.Code}）。"
                    : $"有声听书推荐接口返回业务错误（{response.Code}：{response.Message}）。",
                "audio_recommend",
                response.Code,
                isTransient: false
            );
        }

        List<Audiobook> narratorOthers = [];
        foreach (AppRecommendCellData cell in response.PlanData?.CellData ?? [])
        {
            foreach (AppBookDetailInfoDto book in cell.BookData)
            {
                if (!string.IsNullOrWhiteSpace(book.BookId))
                {
                    narratorOthers.Add(MapAudiobook(book, null, book.BookId));
                }
            }
        }

        IReadOnlyList<Audiobook> recommended = MapBooks(
            response.Data,
            static item => MapAudiobook(item, null, item.BookId),
            requireId: true
        );

        return new AudiobookRecommendations
        {
            NarratorOtherAudiobooks = narratorOthers,
            RecommendedAudiobooks = recommended,
        };
    }

    internal async Task<IReadOnlyList<Novel>> GetBatchNovelsAsync(
        IEnumerable<string> novelIds,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<AppBookDetailInfoDto> items = await FetchBatchRawAsync(
                novelIds,
                bookType: "0",
                nameof(novelIds),
                cancellationToken
            )
            .ConfigureAwait(false);
        return MapBooks(items, static item => MapNovel(item, item.BookId));
    }

    internal async Task<IReadOnlyList<Comic>> GetBatchComicsAsync(
        IEnumerable<string> comicIds,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<AppBookDetailInfoDto> items = await FetchBatchRawAsync(
                comicIds,
                bookType: "0",
                nameof(comicIds),
                cancellationToken
            )
            .ConfigureAwait(false);
        return MapBooks(items, static item => MapComic(item, null, item.BookId));
    }

    internal async Task<IReadOnlyList<Audiobook>> GetBatchAudiobooksAsync(
        IEnumerable<string> audiobookIds,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<AppBookDetailInfoDto> items = await FetchBatchRawAsync(
                audiobookIds,
                bookType: "1",
                nameof(audiobookIds),
                cancellationToken
            )
            .ConfigureAwait(false);
        return MapBooks(items, static item => MapAudiobook(item, null, item.BookId));
    }

    private async Task<AppBookDirectoryData> FetchDirectoryAsync(
        string bookId,
        string bookType,
        CancellationToken cancellationToken
    )
    {
        AppResponse<AppBookDirectoryData> response = await _appTransport
            .GetAsync<AppBookDirectoryData>(
                "/reading/bookapi/directory/all_items/v",
                [
                    new("book_type", bookType),
                    new("book_id", bookId),
                    new("need_version", "true"),
                    new("filter_copyright_page", "false"),
                    new("ug_lock_mode", "0"),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);
        return response.Data ?? new();
    }

    private async Task<IReadOnlyList<AppBookDetailInfoDto>> FetchBatchRawAsync(
        IEnumerable<string> ids,
        string bookType,
        string paramName,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        List<string> normalized =
        [
            .. ids.Select(id => NormalizeBookId(id, paramName))
                .Distinct(StringComparer.Ordinal)
                .Take(MaxBatchSize),
        ];

        if (normalized.Count == 0)
        {
            return [];
        }

        string joined = string.Join(",", normalized);
        List<KeyValuePair<string, string>> query =
        [
            new("book_type", bookType),
            new("use_shelf_book_type", "0"),
            new("from", "2"),
            new("book_id", joined),
            new("get_related_audio_infos", "1"),
            new("need_special_url", "false"),
        ];

        AppResponse<IReadOnlyList<AppBookDetailInfoDto>> response = await _appTransport
            .GetAsync<IReadOnlyList<AppBookDetailInfoDto>>(
                "/reading/bookapi/multi-detail/v",
                query,
                cancellationToken
            )
            .ConfigureAwait(false);
        return response.Data ?? [];
    }

    private static IReadOnlyList<T> MapBooks<T>(
        IReadOnlyList<AppBookDetailInfoDto>? items,
        Func<AppBookDetailInfoDto, T> map,
        bool requireId = false
    )
    {
        if (items is not { Count: > 0 })
        {
            return [];
        }

        List<T> result = new(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            AppBookDetailInfoDto item = items[i];
            if (!requireId || !string.IsNullOrWhiteSpace(item.BookId))
            {
                result.Add(map(item));
            }
        }
        return result;
    }

    private static User MapAuthor(AppBookDetailInfoDto? primary, AppBookDetailInfoDto? fallback)
    {
        AppBookAuthorInfoDto? authorInfo = primary?.AuthorInfo ?? fallback?.AuthorInfo;
        string name = ValueNormalizer.First(
            authorInfo?.UserName,
            primary?.Author,
            fallback?.Author
        );
        return new User
        {
            Id = ValueNormalizer.IsNumericId(authorInfo?.UserId)
                ? authorInfo!.UserId
                : string.Empty,
            Name = name,
            AvatarUrl = authorInfo?.UserAvatar ?? string.Empty,
            Introduction = authorInfo?.Description ?? string.Empty,
        };
    }

    private static Novel MapNovel(AppBookDetailInfoDto info, string fallbackId)
    {
        (ReleaseStatus status, string statusText) = ValueNormalizer.NovelStatus(
            info.CreationStatus
        );
        return new Novel
        {
            Id = ValueNormalizer.First(info.BookId, fallbackId),
            Title = info.BookName,
            ShortTitle = info.BookShortName,
            Author = MapAuthor(info, null),
            Description = ValueNormalizer.First(info.Abstract, info.BookAbstractV2),
            Category = info.Category,
            Status = status,
            StatusText = statusText,
            CoverUrl = ValueNormalizer.First(info.DetailPageThumbUrl, info.ThumbUrl),
            Score = ValueNormalizer.Score(ValueNormalizer.First(info.FinalScoreV2, info.Score)),
            ReadCount = Math.Max(0, info.ReadCount),
            TotalReadCount = Math.Max(0, info.ReadCountAll),
            FavoriteCount = Math.Max(0, info.ShelfCntHistory),
            SerialCount = Math.Max(0, info.SerialCount),
            WordCount = Math.Max(0, info.WordNumber),
            Tags = SplitTags(info.Tags),
        };
    }

    private static Comic MapComic(
        AppBookDetailInfoDto? primary,
        AppBookDetailInfoDto? fallback,
        string fallbackId
    )
    {
        string creation = ValueNormalizer.First(primary?.CreationStatus, fallback?.CreationStatus);
        (ReleaseStatus status, string statusText) = ValueNormalizer.NovelStatus(creation);
        return new Comic
        {
            Id = ValueNormalizer.First(primary?.BookId, fallback?.BookId, fallbackId),
            Title = ValueNormalizer.First(primary?.BookName, fallback?.BookName),
            ShortTitle = ValueNormalizer.First(primary?.BookShortName, fallback?.BookShortName),
            Author = MapAuthor(primary, fallback),
            Description = ValueNormalizer.First(
                primary?.Abstract,
                primary?.BookAbstractV2,
                fallback?.Abstract,
                fallback?.BookAbstractV2
            ),
            Category = ValueNormalizer.First(primary?.Category, fallback?.Category),
            Status = status,
            StatusText = statusText,
            CoverUrl = ValueNormalizer.First(
                primary?.DetailPageThumbUrl,
                primary?.ThumbUrl,
                fallback?.DetailPageThumbUrl,
                fallback?.ThumbUrl
            ),
            Score = ValueNormalizer.Score(
                ValueNormalizer.First(
                    primary?.FinalScoreV2,
                    primary?.Score,
                    fallback?.FinalScoreV2,
                    fallback?.Score
                )
            ),
            ReadCount = Math.Max(
                0,
                (primary?.ReadCount ?? 0) > 0 ? primary!.ReadCount : fallback?.ReadCount ?? 0
            ),
            TotalReadCount = Math.Max(
                0,
                (primary?.ReadCountAll ?? 0) > 0
                    ? primary!.ReadCountAll
                    : fallback?.ReadCountAll ?? 0
            ),
            FavoriteCount = Math.Max(
                0,
                (primary?.ShelfCntHistory ?? 0) > 0
                    ? primary!.ShelfCntHistory
                    : fallback?.ShelfCntHistory ?? 0
            ),
            SerialCount = Math.Max(
                0,
                Math.Max(primary?.SerialCount ?? 0, fallback?.SerialCount ?? 0)
            ),
            WordCount = Math.Max(0, Math.Max(primary?.WordNumber ?? 0, fallback?.WordNumber ?? 0)),
            Tags = SplitTags(ValueNormalizer.First(primary?.Tags, fallback?.Tags)),
        };
    }

    private static Audiobook MapAudiobook(
        AppBookDetailInfoDto? primary,
        AppBookDetailInfoDto? fallback,
        string fallbackId
    )
    {
        string creation = ValueNormalizer.First(primary?.CreationStatus, fallback?.CreationStatus);
        (ReleaseStatus status, string statusText) = ValueNormalizer.NovelStatus(creation);
        string id = ValueNormalizer.First(primary?.BookId, fallback?.BookId, fallbackId);
        return new Audiobook
        {
            Id = id,
            RelatedNovelId = ValueNormalizer.First(
                primary?.RelatedNovelBookId,
                fallback?.RelatedNovelBookId
            ),
            Title = ValueNormalizer.First(primary?.BookName, fallback?.BookName),
            Author = MapAuthor(primary, fallback),
            Description = ValueNormalizer.First(
                primary?.Abstract,
                primary?.BookAbstractV2,
                fallback?.Abstract,
                fallback?.BookAbstractV2
            ),
            Category = ValueNormalizer.First(primary?.Category, fallback?.Category),
            Status = status,
            StatusText = statusText,
            CoverUrl = ValueNormalizer.First(
                primary?.AudioThumbUrlHd,
                primary?.AudioThumbUri,
                primary?.DetailPageThumbUrl,
                primary?.ThumbUrl,
                fallback?.AudioThumbUrlHd,
                fallback?.AudioThumbUri,
                fallback?.DetailPageThumbUrl,
                fallback?.ThumbUrl
            ),
            ListenCount = Math.Max(
                0,
                (primary?.ListenCount ?? 0) > 0 ? primary!.ListenCount
                    : (fallback?.ListenCount ?? 0) > 0 ? fallback!.ListenCount
                    : (primary?.ReadCount ?? 0) > 0 ? primary!.ReadCount
                    : fallback?.ReadCount ?? 0
            ),
            TotalListenCount = Math.Max(
                0,
                (primary?.ReadCountAll ?? 0) > 0
                    ? primary!.ReadCountAll
                    : fallback?.ReadCountAll ?? 0
            ),
            FavoriteCount = Math.Max(
                0,
                (primary?.ShelfCntHistory ?? 0) > 0
                    ? primary!.ShelfCntHistory
                    : fallback?.ShelfCntHistory ?? 0
            ),
            Score = ValueNormalizer.Score(
                ValueNormalizer.First(
                    primary?.FinalScoreV2,
                    primary?.Score,
                    fallback?.FinalScoreV2,
                    fallback?.Score
                )
            ),
            SerialCount = Math.Max(
                0,
                Math.Max(primary?.SerialCount ?? 0, fallback?.SerialCount ?? 0)
            ),
            WordCount = Math.Max(0, Math.Max(primary?.WordNumber ?? 0, fallback?.WordNumber ?? 0)),
            DurationSeconds = Math.Max(
                0,
                Math.Max(primary?.DurationSeconds ?? 0, fallback?.DurationSeconds ?? 0)
            ),
            Tags = SplitTags(ValueNormalizer.First(primary?.Tags, fallback?.Tags)),
            ToneIds = ParseToneIds(ValueNormalizer.First(primary?.Tones, fallback?.Tones)),
            SupportsTextToSpeech = string.Equals(
                ValueNormalizer.First(primary?.TtsStatus, fallback?.TtsStatus),
                "1",
                StringComparison.Ordinal
            ),
        };
    }

    private static IReadOnlyList<int> ParseToneIds(string tones)
    {
        if (string.IsNullOrWhiteSpace(tones))
        {
            return [];
        }

        string[] parts = tones.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        List<int> ids = new(parts.Length);
        foreach (string part in parts)
        {
            if (
                int.TryParse(
                    part,
                    System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out int id
                )
            )
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    private static string NormalizeBookId(string id, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id, paramName);
        string trimmed = id.Trim();
        return ValueNormalizer.IsNumericId(trimmed)
            ? trimmed
            : throw new ArgumentException("作品 ID 必须为纯数字。", paramName);
    }

    private static IReadOnlyList<string> SplitTags(string tags) =>
        string.IsNullOrWhiteSpace(tags)
            ? []
            : tags.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );
}
