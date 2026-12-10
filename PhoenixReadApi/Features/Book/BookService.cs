using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Book;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Book;

using User = PhoenixReadApi.User;

/// <summary>小说、漫画与有声听书详情及批量元数据查询服务。</summary>
internal sealed class BookService : PhoenixFeatureService
{
    private const int MaxBatchSize = 50;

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

        return new ComicDetails { Comic = comic, Chapters = chapters };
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
        return [.. items.Select(static item => MapNovel(item, item.BookId))];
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
        return [.. items.Select(static item => MapComic(item, null, item.BookId))];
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
        return [.. items.Select(static item => MapAudiobook(item, null, item.BookId))];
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
        (NovelCreationStatus status, string statusText) = ValueNormalizer.NovelStatus(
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
            ReadCount = Math.Max(0, Math.Max(info.ReadCount, info.ReadCountAll)),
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
        (NovelCreationStatus status, string statusText) = ValueNormalizer.NovelStatus(creation);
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
                Math.Max(
                    Math.Max(primary?.ReadCount ?? 0, primary?.ReadCountAll ?? 0),
                    Math.Max(fallback?.ReadCount ?? 0, fallback?.ReadCountAll ?? 0)
                )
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
        (NovelCreationStatus status, string statusText) = ValueNormalizer.NovelStatus(creation);
        string id = ValueNormalizer.First(primary?.BookId, fallback?.BookId, fallbackId);
        return new Audiobook
        {
            Id = id,
            ListenBookId = id,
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
                Math.Max(
                    Math.Max(primary?.ListenCount ?? 0, primary?.ReadCount ?? 0),
                    Math.Max(fallback?.ListenCount ?? 0, fallback?.ReadCount ?? 0)
                )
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
        };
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
