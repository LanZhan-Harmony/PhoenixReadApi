using System.Globalization;
using System.Text.RegularExpressions;
using PhoenixReadApi.Internal.Contracts.App.Discover;
using PhoenixReadApi.Internal.Contracts.App.Search;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Leaderboard;

using User = PhoenixReadApi.User;

/// <summary>小说与漫画排行榜查询服务（动态解析并缓存榜单 cell_id / plan_id）。</summary>
internal sealed partial class LeaderboardService : PhoenixFeatureService
{
    private const int NovelTabType = 2;
    private const int NovelRankShowType = 355;
    private const int ComicTabType = 9;
    private const int ComicRankShowType = 319;

    private readonly Lock _metaLock = new();
    private string _novelRankCellId = string.Empty;
    private string _comicRankCellId = string.Empty;
    private string _comicRankPlanId = string.Empty;

    internal LeaderboardService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<NovelLeaderboardPage> GetNovelLeaderboardAsync(
        NovelLeaderboardType type,
        NovelLeaderboardCategory category,
        AudienceChannel? audience,
        string? sessionId,
        CancellationToken cancellationToken
    )
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "不支持的小说排行榜类型。");
        }

        if (!Enum.IsDefined(category))
        {
            throw new ArgumentOutOfRangeException(
                nameof(category),
                category,
                "不支持的小说排行榜分类。"
            );
        }

        if (audience.HasValue && !Enum.IsDefined(audience.Value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(audience),
                audience,
                "不支持的受众频道筛选。"
            );
        }

        if (audience == AudienceChannel.All)
        {
            throw new ArgumentException(
                "小说排行榜男女切换仅支持 Male 或 Female（或传 null 使用默认）。",
                nameof(audience)
            );
        }

        int algoType = ResolveNovelAlgoType(type, category);
        string cellId = await EnsureNovelRankCellIdAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(cellId))
        {
            return new NovelLeaderboardPage();
        }

        string genderListType = audience == AudienceChannel.Female ? "0" : "1";
        bool isRefresh = !string.IsNullOrWhiteSpace(sessionId);

        List<KeyValuePair<string, string>> query =
        [
            new("cell_id", cellId),
            new("tab_type", NovelTabType.ToString(CultureInfo.InvariantCulture)),
            new("book_type", "0"),
            new("change_type", "1"),
            new("offset", "0"),
            new("limit", "12"),
            new("algo_type", algoType.ToString(CultureInfo.InvariantCulture)),
            new("category_id", ((int)category).ToString(CultureInfo.InvariantCulture)),
            new("gender_list_type", genderListType),
            new("list_type", "daily"),
            new("client_req_type", isRefresh ? "2" : "1"),
            new("genre_type", "0"),
            new("support_gender_list", "true"),
            new("web_page_key", "common-rank-list"),
            new("web_page_version_code", "1"),
            new("user_is_login", UserIsLogin),
        ];

        if (isRefresh)
        {
            query.Add(new("session_id", sessionId!.Trim()));
        }

        AppBookmallCellChangeResponse response = await _appTransport
            .GetRootAsync<AppBookmallCellChangeResponse>(
                "/reading/bookapi/bookmall/cell/change/v1/",
                query,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<Novel> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        AppBookmallCellViewDto view = response.Data.CellView;
        foreach (AppSearchBookDto book in view.BookData ?? [])
        {
            AddNovel(book, items, seen);
        }

        foreach (AppBookmallCellDto cell in view.CellData ?? [])
        {
            foreach (AppSearchBookDto book in cell.BookData ?? [])
            {
                AddNovel(book, items, seen);
            }
        }

        return new NovelLeaderboardPage
        {
            Items = items,
            CanRefresh = response.Data.HasMore,
            SupportsAudienceFilter = view.ShowGenderType,
            SessionId = response.Data.SessionId,
        };
    }

    internal async Task<IReadOnlyList<Comic>> GetComicLeaderboardAsync(
        ComicLeaderboardType type,
        CancellationToken cancellationToken
    )
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "不支持的漫画排行榜类型。");
        }

        (string cellId, string planId) = await EnsureComicRankMetaAsync(cancellationToken)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(cellId))
        {
            return [];
        }

        List<KeyValuePair<string, string>> query =
        [
            new("cell_name", "排行榜"),
            new("book_type", "2"),
            new("offset", "0"),
            new("change_type", "1"),
            new("algo_type", ((int)type).ToString(CultureInfo.InvariantCulture)),
            new("tab_type", ComicTabType.ToString(CultureInfo.InvariantCulture)),
            new("limit", "30"),
            new("tab_style", "old"),
            new("cell_id", cellId),
            new("client_req_type", "1"),
            new("user_is_login", UserIsLogin),
        ];

        if (!string.IsNullOrWhiteSpace(planId))
        {
            query.Add(new("plan_id", planId));
        }

        AppBookmallCellChangeResponse response = await _appTransport
            .GetRootAsync<AppBookmallCellChangeResponse>(
                "/reading/bookapi/bookmall/cell/change/v1/",
                query,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<Comic> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (AppSearchBookDto book in response.Data.CellView.BookData ?? [])
        {
            AddComic(book, items, seen);
        }

        return items;
    }

    private async Task<string> EnsureNovelRankCellIdAsync(CancellationToken cancellationToken)
    {
        lock (_metaLock)
        {
            if (_novelRankCellId.Length > 0)
            {
                return _novelRankCellId;
            }
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                NovelTabType,
                clientTemplate: "0",
                cancellationToken
            )
            .ConfigureAwait(false);
        AppBookmallCellDto? rankCell = tab?.CellData.FirstOrDefault(static c =>
            c.ShowType == NovelRankShowType
        );
        string cellId = rankCell is null ? string.Empty : ResolveCellId(rankCell);
        if (cellId.Length > 0)
        {
            lock (_metaLock)
            {
                _novelRankCellId = cellId;
            }
        }

        return cellId;
    }

    private async Task<(string CellId, string PlanId)> EnsureComicRankMetaAsync(
        CancellationToken cancellationToken
    )
    {
        lock (_metaLock)
        {
            if (_comicRankCellId.Length > 0)
            {
                return (_comicRankCellId, _comicRankPlanId);
            }
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                ComicTabType,
                clientTemplate: "4",
                cancellationToken
            )
            .ConfigureAwait(false);
        AppBookmallCellDto? rankCell = tab?.CellData.FirstOrDefault(static c =>
            c.ShowType == ComicRankShowType
        );
        if (rankCell is null)
        {
            return (string.Empty, string.Empty);
        }

        string cellId = ResolveCellId(rankCell);
        string planId = ParsePlanIdFromUrl(rankCell.CellUrl);
        if (cellId.Length > 0)
        {
            lock (_metaLock)
            {
                _comicRankCellId = cellId;
                if (planId.Length > 0)
                {
                    _comicRankPlanId = planId;
                }
            }
        }

        return (cellId, planId);
    }

    private async Task<AppBookmallTabItemDto?> FetchTabAsync(
        int tabType,
        string clientTemplate,
        CancellationToken cancellationToken
    )
    {
        AppBookmallTabResponse response = await _appTransport
            .GetRootAsync<AppBookmallTabResponse>(
                "/reading/bookapi/bookmall/tab/v",
                [
                    new("tab_type", tabType.ToString(CultureInfo.InvariantCulture)),
                    new("bottom_tab_type", "0"),
                    new("bottom_tab_type_list", "7,0,1,5,2,4"),
                    new("offset", "0"),
                    new("client_req_type", "4"),
                    new("client_template", clientTemplate),
                    new("user_is_login", UserIsLogin),
                ],
                cancellationToken,
                skipDeviceAndSignature: true
            )
            .ConfigureAwait(false);

        IReadOnlyList<AppBookmallTabItemDto> tabItems = response.Data?.TabItems ?? [];
        return tabItems.FirstOrDefault(t => t.TabType == tabType && t.CellData is { Count: > 0 })
            ?? tabItems.FirstOrDefault(t => t.TabType == tabType)
            ?? tabItems.FirstOrDefault();
    }

    private static int ResolveNovelAlgoType(
        NovelLeaderboardType type,
        NovelLeaderboardCategory category
    )
    {
        bool isAll = category == NovelLeaderboardCategory.All;
        return type switch
        {
            NovelLeaderboardType.Recommend => isAll ? 101 : 135,
            NovelLeaderboardType.Completed => isAll ? 100 : 116,
            NovelLeaderboardType.Reputation => 104,
            NovelLeaderboardType.Read => 111,
            NovelLeaderboardType.HighScore => 115,
            NovelLeaderboardType.Following when isAll => 109,
            NovelLeaderboardType.DarkHorse when isAll => 102,
            NovelLeaderboardType.HotSearch when isAll => 103,
            NovelLeaderboardType.Following
            or NovelLeaderboardType.DarkHorse
            or NovelLeaderboardType.HotSearch => throw new ArgumentException(
                $"榜单类型 {type} 仅支持全部（All）分类。",
                nameof(type)
            ),
            _ => throw new ArgumentOutOfRangeException(
                nameof(type),
                type,
                "不支持的小说排行榜类型。"
            ),
        };
    }

    private static void AddNovel(AppSearchBookDto book, List<Novel> items, HashSet<string> seen)
    {
        if (
            string.IsNullOrWhiteSpace(book.BookId)
            || string.IsNullOrWhiteSpace(book.BookName)
            || !seen.Add(book.BookId)
        )
        {
            return;
        }

        (ReleaseStatus status, string statusText) = ValueNormalizer.NovelStatus(
            book.CreationStatus
        );
        items.Add(
            new Novel
            {
                Id = book.BookId,
                Title = book.BookName,
                ShortTitle = book.BookShortName,
                Author = new User { Name = book.Author },
                Description = book.Abstract,
                Category = book.Category,
                Status = status,
                StatusText = statusText,
                CoverUrl = book.CoverUrl,
                Score = ValueNormalizer.Score(book.Score),
                SerialCount = book.SerialCount,
                ReadCount = book.ReadCount,
                Tags = CollectTags(book),
            }
        );
    }

    private static void AddComic(AppSearchBookDto book, List<Comic> items, HashSet<string> seen)
    {
        if (
            string.IsNullOrWhiteSpace(book.BookId)
            || string.IsNullOrWhiteSpace(book.BookName)
            || !seen.Add(book.BookId)
        )
        {
            return;
        }

        (ReleaseStatus status, string statusText) = ValueNormalizer.NovelStatus(
            book.CreationStatus
        );
        items.Add(
            new Comic
            {
                Id = book.BookId,
                Title = book.BookName,
                ShortTitle = book.BookShortName,
                Author = new User { Name = book.Author },
                Description = book.Abstract,
                Category = book.Category,
                Status = status,
                StatusText = statusText,
                CoverUrl = book.CoverUrl,
                Score = ValueNormalizer.Score(book.Score),
                SerialCount = book.SerialCount,
                ReadCount = book.ReadCount,
                Tags = CollectTags(book),
            }
        );
    }

    private static List<string> CollectTags(AppSearchBookDto book)
    {
        List<string> tags = [];
        foreach (DramaTagDto tag in book.Tags ?? [])
        {
            if (!string.IsNullOrWhiteSpace(tag?.Name))
            {
                string trimmed = tag.Name.Trim();
                if (!tags.Contains(trimmed, StringComparer.Ordinal))
                {
                    tags.Add(trimmed);
                }
            }
        }

        foreach (string schemaTag in book.CategorySchema ?? [])
        {
            if (!string.IsNullOrWhiteSpace(schemaTag))
            {
                string trimmed = schemaTag.Trim();
                if (!tags.Contains(trimmed, StringComparer.Ordinal))
                {
                    tags.Add(trimmed);
                }
            }
        }

        return tags;
    }

    private static string ResolveCellId(AppBookmallCellDto cell) =>
        !string.IsNullOrWhiteSpace(cell.CellIdStr) ? cell.CellIdStr : cell.CellId;

    private static string ParsePlanIdFromUrl(string cellUrl)
    {
        if (string.IsNullOrWhiteSpace(cellUrl))
        {
            return string.Empty;
        }

        string decoded = cellUrl;
        for (int i = 0; i < 3; i++)
        {
            string next = Uri.UnescapeDataString(decoded);
            if (string.Equals(next, decoded, StringComparison.Ordinal))
            {
                break;
            }
            decoded = next;
        }

        Match match = PlanIdRegex().Match(decoded);
        return match.Success ? match.Groups[1].Value : string.Empty;
    }

    [GeneratedRegex(@"[?&]plan_id=(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex PlanIdRegex();
}
