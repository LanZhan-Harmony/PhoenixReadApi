using System.Globalization;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Audiobook;
using PhoenixReadApi.Internal.Contracts.App.Book;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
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
    private const int SameCopyrightOwnerCellShowType = 365;
    private const string SameCopyrightOwnerEntrance = "same_publishing_house_books";
    private const int MaxBookListPageSize = 50;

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

    internal Task<NovelPage> GetNovelSameAuthorNovelsAsync(
        string novelId,
        int offset,
        int count,
        CancellationToken cancellationToken
    ) =>
        FetchBookListCellPageAsync(
            novelId,
            SameAuthorCellShowType,
            entrance: null,
            offset,
            count,
            cancellationToken
        );

    internal Task<NovelPage> GetNovelSameCopyrightOwnerNovelsAsync(
        string novelId,
        int offset,
        int count,
        CancellationToken cancellationToken
    ) =>
        FetchBookListCellPageAsync(
            novelId,
            SameCopyrightOwnerCellShowType,
            SameCopyrightOwnerEntrance,
            offset,
            count,
            cancellationToken
        );

    private async Task<NovelPage> FetchBookListCellPageAsync(
        string novelId,
        int showType,
        string? entrance,
        int offset,
        int count,
        CancellationToken cancellationToken
    )
    {
        novelId = NormalizeBookId(novelId, nameof(novelId));
        if (offset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "偏移量不能为负数。");
        }

        if (count is < 1 or > MaxBookListPageSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count),
                $"每页数量必须在 1 到 {MaxBookListPageSize} 之间。"
            );
        }

        AppResponse<IReadOnlyList<AppRecommendCellData>> planResponse = await _appTransport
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

        AppRecommendCellData? cell = (planResponse.Data ?? []).FirstOrDefault(item =>
            item.ShowType == showType
        );
        if (cell is null)
        {
            return new NovelPage { NextOffset = offset };
        }

        BookListCellTarget target = ParseBookListCellTarget(cell);
        if (
            ValueNormalizer.IsNumericId(target.CellId) && ValueNormalizer.IsNumericId(target.PlanId)
        )
        {
            List<KeyValuePair<string, string>> query =
            [
                new("cell_id", target.CellId),
                new("plan_id", target.PlanId),
                new("cell_name", target.CellName),
                new("related_book_id", novelId),
                new("tab_type", target.TabType),
                new("cell_gender", target.CellGender),
                new("book_type", "0"),
                new("change_type", "1"),
                new("offset", offset.ToString(CultureInfo.InvariantCulture)),
                new("limit", count.ToString(CultureInfo.InvariantCulture)),
                new("client_req_type", offset == 0 ? "1" : "2"),
            ];
            if (offset == 0)
            {
                query.Add(new("filter_ids", "0"));
            }

            if (!string.IsNullOrEmpty(entrance))
            {
                query.Add(new("entrance", entrance));
            }

            AppResponse<AppBookCellChangeData> pageResponse = await _appTransport
                .GetAsync<AppBookCellChangeData>(
                    "/reading/bookapi/bookmall/cell/change/v1/",
                    query,
                    cancellationToken
                )
                .ConfigureAwait(false);

            AppBookCellChangeData data = pageResponse.Data ?? new();
            IReadOnlyList<Novel> items = MapUniqueNovels(data.CellView.BookData);
            return new NovelPage
            {
                Name = ValueNormalizer.First(
                    data.CellView.CellName,
                    target.CellName,
                    cell.CellName
                ),
                Items = items,
                NextOffset = data.HasMore
                    ? (data.NextOffset > offset ? data.NextOffset : offset + items.Count)
                    : offset + items.Count,
                HasMore = data.HasMore,
            };
        }

        // 缺少 cell_id 或 plan_id 时无法请求翻页接口，仅在首页回退为 plan/v 自带条目。
        if (offset > 0)
        {
            return new NovelPage
            {
                Name = cell.CellName,
                NextOffset = offset,
                HasMore = false,
            };
        }

        IReadOnlyList<Novel> fallbackItems = MapUniqueNovels(cell.BookData, count);
        return new NovelPage
        {
            Name = cell.CellName,
            Items = fallbackItems,
            NextOffset = fallbackItems.Count,
            HasMore = false,
        };
    }

    private static IReadOnlyList<Novel> MapUniqueNovels(
        IReadOnlyList<AppBookDetailInfoDto> source,
        int limit = int.MaxValue
    )
    {
        if (source.Count == 0 || limit <= 0)
        {
            return [];
        }

        List<Novel> novels = new(Math.Min(source.Count, limit));
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        for (int i = 0; i < source.Count && novels.Count < limit; i++)
        {
            AppBookDetailInfoDto item = source[i];
            if (!string.IsNullOrWhiteSpace(item.BookId) && seen.Add(item.BookId))
            {
                novels.Add(MapNovel(item, item.BookId));
            }
        }

        return novels;
    }

    private static BookListCellTarget ParseBookListCellTarget(AppRecommendCellData cell)
    {
        string cellId = cell.CellId;
        string planId = string.Empty;
        string cellName = cell.CellName;
        string tabType = "0";
        string cellGender = "0";

        string current = cell.CellUrl;
        for (int depth = 0; depth < 3 && !string.IsNullOrWhiteSpace(current); depth++)
        {
            Dictionary<string, string> parameters = ParseQueryParameters(current);
            if (
                parameters.TryGetValue("cell_id", out string? parsedCellId)
                && ValueNormalizer.IsNumericId(parsedCellId)
            )
            {
                cellId = parsedCellId;
            }

            if (
                parameters.TryGetValue("plan_id", out string? parsedPlanId)
                && ValueNormalizer.IsNumericId(parsedPlanId)
            )
            {
                planId = parsedPlanId;
            }

            if (
                parameters.TryGetValue("cell_name", out string? parsedCellName)
                && !string.IsNullOrWhiteSpace(parsedCellName)
            )
            {
                cellName = parsedCellName;
            }

            if (
                parameters.TryGetValue("tab_type", out string? parsedTabType)
                && !string.IsNullOrWhiteSpace(parsedTabType)
            )
            {
                tabType = parsedTabType;
            }

            if (
                parameters.TryGetValue("cell_gender", out string? parsedCellGender)
                && !string.IsNullOrWhiteSpace(parsedCellGender)
            )
            {
                cellGender = parsedCellGender;
            }

            if (
                parameters.TryGetValue("surl", out string? nextUrl)
                || parameters.TryGetValue("url", out nextUrl)
                || parameters.TryGetValue("fallbackUrl", out nextUrl)
            )
            {
                current = nextUrl;
            }
            else
            {
                break;
            }
        }

        return new BookListCellTarget(cellId, planId, cellName, tabType, cellGender);
    }

    private static Dictionary<string, string> ParseQueryParameters(string url)
    {
        Dictionary<string, string> result = new(StringComparer.Ordinal);
        int queryIndex = url.IndexOf('?');
        if (queryIndex < 0 || queryIndex + 1 >= url.Length)
        {
            return result;
        }

        ReadOnlySpan<char> query = url.AsSpan(queryIndex + 1);
        foreach (Range range in query.Split('&'))
        {
            ReadOnlySpan<char> part = query[range];
            int eq = part.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            string key = Uri.UnescapeDataString(part[..eq]);
            string value = Uri.UnescapeDataString(part[(eq + 1)..]);
            result[key] = value;
        }

        return result;
    }

    private readonly record struct BookListCellTarget(
        string CellId,
        string PlanId,
        string CellName,
        string TabType,
        string CellGender
    );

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
            foreach (DramaDto video in cell.VideoData)
            {
                Drama drama = DramaMapper.FromDto(video, category: string.Empty);
                if (drama.Id.Length > 0)
                {
                    items.Add(drama);
                }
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
            Description = authorInfo?.Description ?? string.Empty,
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
            CopyrightOwner = info.Source,
            Publisher = info.PublishingHouse,
            Isbn = info.Isbn,
            PublishedAtUnixSeconds = Math.Max(0, info.PublishTime),
            CreatedAtUnixSeconds = ParseUnixSeconds(info.CreateTime),
            UpdatedAtUnixSeconds = ResolveUpdatedAtUnixSeconds(info, null),
            LatestChapterTitle = info.LastChapterTitle,
            Description = ValueNormalizer.First(info.Abstract, info.BookAbstractV2),
            Category = info.Category,
            Status = status,
            StatusText = statusText,
            CoverUrl = ValueNormalizer.First(info.DetailPageThumbUrl, info.ThumbUrl),
            Score = ValueNormalizer.Score(ValueNormalizer.First(info.FinalScoreV2, info.Score)),
            ActiveReaderCount = Math.Max(0, info.ReadCount),
            TotalReadCount = Math.Max(0, info.ReadCountAll),
            FavoriteCount = Math.Max(0, info.ShelfCntHistory),
            ChapterCount = Math.Max(0, info.SerialCount),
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
            SourceNovelId = ValueNormalizer.First(
                primary?.RelatedNovelBookId,
                fallback?.RelatedNovelBookId
            ),
            Title = ValueNormalizer.First(primary?.BookName, fallback?.BookName),
            ShortTitle = ValueNormalizer.First(primary?.BookShortName, fallback?.BookShortName),
            Author = MapAuthor(primary, fallback),
            CopyrightOwner = ValueNormalizer.First(primary?.Source, fallback?.Source),
            CreatedAtUnixSeconds = ParseUnixSeconds(
                ValueNormalizer.First(primary?.CreateTime, fallback?.CreateTime)
            ),
            UpdatedAtUnixSeconds = ResolveUpdatedAtUnixSeconds(primary, fallback),
            LatestChapterTitle = ValueNormalizer.First(
                primary?.LastChapterTitle,
                fallback?.LastChapterTitle
            ),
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
            ActiveReaderCount = Math.Max(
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
            ChapterCount = Math.Max(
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
        User author = MapAuthor(primary, fallback);
        return new Audiobook
        {
            Id = id,
            SourceNovelId = ValueNormalizer.First(
                primary?.RelatedNovelBookId,
                fallback?.RelatedNovelBookId
            ),
            Title = ValueNormalizer.First(primary?.BookName, fallback?.BookName),
            Author = author,
            OriginalAuthorName = ValueNormalizer.First(
                primary?.OriginalAuthor,
                fallback?.OriginalAuthor,
                author.Name
            ),
            CopyrightOwner = ValueNormalizer.First(primary?.Source, fallback?.Source),
            CreatedAtUnixSeconds = ParseUnixSeconds(
                ValueNormalizer.First(primary?.CreateTime, fallback?.CreateTime)
            ),
            UpdatedAtUnixSeconds = ResolveUpdatedAtUnixSeconds(primary, fallback),
            LatestChapterTitle = ValueNormalizer.First(
                primary?.LastChapterTitle,
                fallback?.LastChapterTitle
            ),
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
            ActiveListenerCount = Math.Max(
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
            ChapterCount = Math.Max(
                0,
                Math.Max(primary?.SerialCount ?? 0, fallback?.SerialCount ?? 0)
            ),
            WordCount = Math.Max(0, Math.Max(primary?.WordNumber ?? 0, fallback?.WordNumber ?? 0)),
            Duration = TimeSpan.FromSeconds(
                Math.Max(0, Math.Max(primary?.DurationSeconds ?? 0, fallback?.DurationSeconds ?? 0))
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

    private static long ParseUnixSeconds(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 0;
        }

        string trimmed = raw.Trim();
        if (
            long.TryParse(
                trimmed,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out long seconds
            )
        )
        {
            return Math.Max(0, seconds);
        }

        return DateTimeOffset.TryParse(
            trimmed,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out DateTimeOffset dto
        )
            ? Math.Max(0, dto.ToUnixTimeSeconds())
            : 0;
    }

    private static long ResolveUpdatedAtUnixSeconds(
        AppBookDetailInfoDto? primary,
        AppBookDetailInfoDto? fallback
    ) =>
        (primary?.LastChapterUpdateTime ?? 0) > 0 ? primary!.LastChapterUpdateTime
        : (fallback?.LastChapterUpdateTime ?? 0) > 0 ? fallback!.LastChapterUpdateTime
        : (primary?.LastPublishTime ?? 0) > 0 ? primary!.LastPublishTime
        : Math.Max(0, fallback?.LastPublishTime ?? 0);

    private static IReadOnlyList<string> SplitTags(string tags) =>
        string.IsNullOrWhiteSpace(tags)
            ? []
            : tags.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );
}
