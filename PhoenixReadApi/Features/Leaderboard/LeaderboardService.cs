using System.Globalization;
using System.Text.RegularExpressions;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Catalog;
using PhoenixReadApi.Internal.Contracts.App.Discover;
using PhoenixReadApi.Internal.Contracts.App.Search;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Leaderboard;

using Drama = PhoenixReadApi.Drama;
using User = PhoenixReadApi.User;

/// <summary>短剧、小说与漫画排行榜查询服务（动态解析并缓存榜单 cell_id / plan_id 与筛选树）。</summary>
internal sealed partial class LeaderboardService : PhoenixFeatureService
{
    private const int NovelTabType = 2;
    private const int NovelRankShowType = 355;
    private const int ClassicTabType = 11;
    private const int ClassicRankShowType = 169;
    private const int KnowledgeTabType = 12;
    private const int KnowledgeRankShowType = 169;
    private const int ComicTabType = 9;
    private const int ComicRankShowType = 319;
    private const string DefaultShortDramaRankCellId = "7470092475068071998";
    private const string AllCategoryId = "all";
    private const string AiDramaCategoryId = "ai_playlet";
    private const string MotionComicCategoryId = "comic_series_rank";
    private const string DefaultRecommendBoardId = "ranklist_hot_sc";
    private const string ReservationBoardSuffix = "_subscribe";
    private const string PrestigeBoardSuffix = "_prestige";

    private static readonly BookRankConfig NovelRankConfig = new(
        NovelTabType,
        NovelRankShowType,
        GenreType: 0,
        DefaultMainBoardId: "101",
        DefaultSubBoardId: "135"
    );

    private static readonly BookRankConfig ClassicRankConfig = new(
        ClassicTabType,
        ClassicRankShowType,
        GenreType: 160,
        DefaultMainBoardId: "179",
        DefaultSubBoardId: "179"
    );

    private static readonly BookRankConfig KnowledgeRankConfig = new(
        KnowledgeTabType,
        KnowledgeRankShowType,
        GenreType: 160,
        DefaultMainBoardId: "185",
        DefaultSubBoardId: "185"
    );

    private readonly Lock _metaLock = new();
    private readonly Lock _shortDramaSessionLock = new();
    private readonly Dictionary<int, BookRankMeta> _bookRankMeta = [];
    private string _comicRankCellId = string.Empty;
    private string _comicRankPlanId = string.Empty;
    private ShortDramaRankMeta? _shortDramaRankMeta;
    private string? _lastRecommendSessionId;
    private readonly HashSet<string> _lastRecommendSeenIds = [with(StringComparer.Ordinal)];

    internal LeaderboardService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<
        IReadOnlyList<ShortDramaLeaderboardCategory>
    > GetShortDramaLeaderboardCategoriesAsync(CancellationToken cancellationToken)
    {
        ShortDramaRankMeta meta = await EnsureShortDramaPlanAsync(cancellationToken)
            .ConfigureAwait(false);
        return meta.Categories;
    }

    internal async Task<ShortDramaLeaderboardPage> GetShortDramaLeaderboardAsync(
        string? categoryId,
        string? boardId,
        string? filterItemId,
        string? historyPeriodId,
        int offset,
        string? sessionId,
        IEnumerable<string>? seenIds,
        CancellationToken cancellationToken
    )
    {
        if (offset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "分页偏移量不能为负数。");
        }

        ShortDramaRankMeta meta = await EnsureShortDramaPlanAsync(cancellationToken)
            .ConfigureAwait(false);
        string cellId = !string.IsNullOrWhiteSpace(meta.CellId)
            ? meta.CellId
            : DefaultShortDramaRankCellId;
        (string selected, string sub, string boardTitle) = ResolveShortDramaBoard(
            meta,
            categoryId,
            boardId
        );

        string normalizedFilter = (filterItemId ?? string.Empty).Trim();
        string normalizedHistory = (historyPeriodId ?? string.Empty).Trim();
        List<KeyValuePair<string, string>> query =
        [
            new("cell_id", cellId),
            new("tab_type", "26"),
            new("selected_items", selected),
            new("sub_selected_items", sub),
            new("offset", offset.ToString(CultureInfo.InvariantCulture)),
            new("limit", "0"),
            new("client_req_type", "2"),
            new("client_template", "2"),
            new("unlimited_selector_change_type", offset > 0 ? "2" : "1"),
            new("user_is_login", UserIsLogin),
        ];

        if (normalizedFilter.Length > 0)
        {
            query.Add(new("panel_selected_items", normalizedFilter));
        }

        if (normalizedHistory.Length > 0)
        {
            query.Add(new("background_selected_items", normalizedHistory));
        }

        bool trackRecommendSession =
            selected == AllCategoryId
            && sub == DefaultRecommendBoardId
            && normalizedFilter.Length == 0
            && normalizedHistory.Length == 0;
        List<string> effectiveSeenIds = [];
        if (seenIds is not null)
        {
            effectiveSeenIds.AddRange(seenIds.Where(static id => !string.IsNullOrWhiteSpace(id)));
        }

        string? effectiveSessionId = sessionId;
        if (trackRecommendSession)
        {
            lock (_shortDramaSessionLock)
            {
                if (offset == 0)
                {
                    _lastRecommendSessionId = null;
                    _lastRecommendSeenIds.Clear();
                }
                else
                {
                    if (
                        string.IsNullOrWhiteSpace(effectiveSessionId)
                        && !string.IsNullOrWhiteSpace(_lastRecommendSessionId)
                    )
                    {
                        effectiveSessionId = _lastRecommendSessionId;
                    }

                    if (effectiveSeenIds.Count == 0 && _lastRecommendSeenIds.Count > 0)
                    {
                        effectiveSeenIds.AddRange(_lastRecommendSeenIds);
                    }
                }
            }
        }

        if (effectiveSeenIds.Count > 0)
        {
            query.Add(new("filter_ids", string.Join(",", effectiveSeenIds)));
        }

        if (!string.IsNullOrWhiteSpace(effectiveSessionId))
        {
            query.Add(new("session_id", effectiveSessionId.Trim()));
        }

        AppResponse<AppShortRankDataContainer> response = await _appTransport
            .GetAsync<AppShortRankDataContainer>(
                "/reading/bookapi/bookmall/cell/change/v:version/",
                query,
                cancellationToken
            )
            .ConfigureAwait(false);

        AppShortRankDataContainer data = response.Data ?? new();
        List<Drama> items = [];
        HashSet<string> localSeen = [with(StringComparer.Ordinal)];
        bool isReservationBoard = sub.EndsWith(ReservationBoardSuffix, StringComparison.Ordinal);
        bool isAiDramaBoard = selected is AiDramaCategoryId or MotionComicCategoryId;

        foreach (AppShortRankCellItemDto cell in data.CellView.CellData)
        {
            foreach (DramaDto video in cell.VideoData)
            {
                Drama drama = DramaMapper.FromDto(video, "短剧");
                if (string.IsNullOrWhiteSpace(drama.Id) || !localSeen.Add(drama.Id))
                {
                    continue;
                }

                bool forceUpcoming = isReservationBoard && drama.Status != ReleaseStatus.Upcoming;
                bool forceAi = isAiDramaBoard && !drama.IsAiGenerated;
                if (forceUpcoming || forceAi)
                {
                    drama = new Drama
                    {
                        Id = drama.Id,
                        Title = drama.Title,
                        Description = drama.Description,
                        CoverUrl = drama.CoverUrl,
                        Credits = drama.Credits,
                        Category = drama.Category,
                        Tags = drama.Tags,
                        Remark = drama.Remark,
                        Status = forceUpcoming ? ReleaseStatus.Upcoming : drama.Status,
                        EpisodeCount = drama.EpisodeCount,
                        OnlineDate = drama.OnlineDate,
                        CreatedAtUnixSeconds = drama.CreatedAtUnixSeconds,
                        Score = drama.Score,
                        Heat = drama.Heat,
                        PlayCount = drama.PlayCount,
                        LikeCount = drama.LikeCount,
                        FavoriteCount = drama.FavoriteCount,
                        IsAiGenerated = forceAi || drama.IsAiGenerated,
                        TrailerVideoIds = drama.TrailerVideoIds,
                    };
                }

                items.Add(drama);
            }
        }

        if (trackRecommendSession)
        {
            lock (_shortDramaSessionLock)
            {
                if (!string.IsNullOrWhiteSpace(data.SessionId))
                {
                    _lastRecommendSessionId = data.SessionId;
                }

                foreach (Drama item in items)
                {
                    _lastRecommendSeenIds.Add(item.Id);
                }
            }
        }

        return new ShortDramaLeaderboardPage
        {
            Items = items,
            BoardTitle = boardTitle,
            HasMore = data.HasMore && data.NextOffset > offset,
            NextOffset = data.NextOffset > offset ? data.NextOffset : offset + items.Count,
            SessionId = data.SessionId,
        };
    }

    private async Task<ShortDramaRankMeta> EnsureShortDramaPlanAsync(
        CancellationToken cancellationToken
    )
    {
        lock (_metaLock)
        {
            if (_shortDramaRankMeta is not null)
            {
                return _shortDramaRankMeta;
            }
        }

        AppResponse<IReadOnlyList<AppShortRankPlanCellDto>> response = await _appTransport
            .GetAsync<IReadOnlyList<AppShortRankPlanCellDto>>(
                "/reading/bookapi/plan/v:version/",
                [
                    new("scene", "10"),
                    new("from", "video_ranklist"),
                    new("selected_items", AllCategoryId),
                    new("sub_selected_items", DefaultRecommendBoardId),
                    new("limit", "0"),
                    new("offset", "0"),
                    new("user_is_login", UserIsLogin),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);

        AppShortRankPlanCellDto? planCell = response.Data?.FirstOrDefault();
        string cellId = !string.IsNullOrWhiteSpace(planCell?.EffectiveCellId)
            ? planCell!.EffectiveCellId
            : DefaultShortDramaRankCellId;
        List<ShortDramaLeaderboardCategory> categories = [];
        Dictionary<(string Selected, string Sub), string> titles = [];
        HashSet<string> seenCategories = [with(StringComparer.Ordinal)];

        foreach (AppShortRankSelectorItemDto top in planCell?.CellSelector?.OuterRow?.Items ?? [])
        {
            string topId = top.SelectorItemId.Trim();
            if (topId.Length == 0 || !seenCategories.Add(topId))
            {
                continue;
            }

            string topName = top.ShowName.Trim();
            List<ShortDramaLeaderboardBoard> boards = [];
            HashSet<string> seenBoards = [with(StringComparer.Ordinal)];

            foreach (AppShortRankSelectorItemDto sub in top.SubCellSelector?.OuterRow?.Items ?? [])
            {
                string subId = sub.SelectorItemId.Trim();
                if (subId.Length == 0 || !seenBoards.Add(subId))
                {
                    continue;
                }

                string subName = sub.ShowName.Trim();
                string title =
                    topId == AllCategoryId || topName.Length == 0
                        ? subName
                        : string.Concat(topName, subName);

                bool ignorePanelFilters = subId.EndsWith(
                    PrestigeBoardSuffix,
                    StringComparison.Ordinal
                );
                boards.Add(
                    new ShortDramaLeaderboardBoard
                    {
                        Id = subId,
                        Name = subName,
                        Description = sub.SubTitle.Trim(),
                        // 实测服务端会忽略臻果榜的 panel_selected_items 参数，置空避免误导调用方
                        Filters = ignorePanelFilters
                            ? []
                            : ParseShortDramaFilterGroups(
                                sub.PanelSelector,
                                "panel_selected_items"
                            ),
                        HistoryFilters = ParseShortDramaFilterGroups(
                            sub.BackgroundSelector,
                            "background_selected_items"
                        ),
                    }
                );
                titles[(topId, subId)] = title;
            }

            categories.Add(
                new ShortDramaLeaderboardCategory
                {
                    Id = topId,
                    Name = topName,
                    Boards = boards,
                }
            );
        }

        ShortDramaRankMeta meta = new(cellId, categories, titles);
        lock (_metaLock)
        {
            _shortDramaRankMeta = meta;
        }

        return meta;
    }

    private static IReadOnlyList<ShortDramaFilterGroup> ParseShortDramaFilterGroups(
        AppShortRankCellSelectorDto? selector,
        string key
    )
    {
        IReadOnlyList<AppShortRankSelectorRowDto>? rows = selector?.InnerRows;
        if (rows is not { Count: > 0 })
        {
            return [];
        }

        List<ShortDramaFilterGroup> groups = new(rows.Count);
        foreach (AppShortRankSelectorRowDto row in rows)
        {
            List<ShortDramaFilterItem> items = [];
            foreach (AppShortRankSelectorItemDto option in row.Items ?? [])
            {
                if (!string.IsNullOrWhiteSpace(option.ShowName))
                {
                    items.Add(
                        new ShortDramaFilterItem
                        {
                            Name = option.ShowName,
                            Value = option.SelectorItemId ?? string.Empty,
                        }
                    );
                }
            }

            if (items.Count > 0)
            {
                groups.Add(
                    new ShortDramaFilterGroup
                    {
                        Key = key,
                        Name = row.RowName,
                        Items = items,
                    }
                );
            }
        }

        return groups;
    }

    private static (string Selected, string Sub, string Title) ResolveShortDramaBoard(
        ShortDramaRankMeta meta,
        string? categoryId,
        string? boardId
    )
    {
        string selected = string.IsNullOrWhiteSpace(categoryId) ? AllCategoryId : categoryId.Trim();
        ShortDramaLeaderboardCategory? category = meta.Categories.FirstOrDefault(c =>
            string.Equals(c.Id, selected, StringComparison.Ordinal)
        );
        if (category is null)
        {
            throw new ArgumentException(
                $"不支持的短剧排行榜分类：{selected}。",
                nameof(categoryId)
            );
        }

        string sub = string.IsNullOrWhiteSpace(boardId)
            ? (category.Boards.Count > 0 ? category.Boards[0].Id : DefaultRecommendBoardId)
            : boardId.Trim();
        if (!meta.Titles.TryGetValue((selected, sub), out string? title))
        {
            throw new ArgumentException(
                $"短剧排行榜分类 {selected} 不支持榜单：{sub}。",
                nameof(boardId)
            );
        }

        return (selected, sub, title);
    }

    private sealed record ShortDramaRankMeta(
        string CellId,
        IReadOnlyList<ShortDramaLeaderboardCategory> Categories,
        Dictionary<(string Selected, string Sub), string> Titles
    );

    internal Task<IReadOnlyList<NovelLeaderboardCategory>> GetNovelLeaderboardCategoriesAsync(
        CancellationToken cancellationToken
    ) => GetBookLeaderboardCategoriesAsync(NovelRankConfig, cancellationToken);

    internal Task<NovelLeaderboardPage> GetNovelLeaderboardAsync(
        string? categoryId,
        string? boardId,
        AudienceChannel? audience,
        string? sessionId,
        CancellationToken cancellationToken
    ) =>
        GetBookLeaderboardAsync(
            NovelRankConfig,
            categoryId,
            boardId,
            audience,
            sessionId,
            cancellationToken
        );

    internal Task<IReadOnlyList<NovelLeaderboardCategory>> GetClassicLeaderboardCategoriesAsync(
        CancellationToken cancellationToken
    ) => GetBookLeaderboardCategoriesAsync(ClassicRankConfig, cancellationToken);

    internal Task<NovelLeaderboardPage> GetClassicLeaderboardAsync(
        string? categoryId,
        string? boardId,
        string? sessionId,
        CancellationToken cancellationToken
    ) =>
        GetBookLeaderboardAsync(
            ClassicRankConfig,
            categoryId,
            boardId,
            audience: null,
            sessionId,
            cancellationToken
        );

    internal Task<IReadOnlyList<NovelLeaderboardCategory>> GetKnowledgeLeaderboardCategoriesAsync(
        CancellationToken cancellationToken
    ) => GetBookLeaderboardCategoriesAsync(KnowledgeRankConfig, cancellationToken);

    internal Task<NovelLeaderboardPage> GetKnowledgeLeaderboardAsync(
        string? categoryId,
        string? boardId,
        string? sessionId,
        CancellationToken cancellationToken
    ) =>
        GetBookLeaderboardAsync(
            KnowledgeRankConfig,
            categoryId,
            boardId,
            audience: null,
            sessionId,
            cancellationToken
        );

    private async Task<IReadOnlyList<NovelLeaderboardCategory>> GetBookLeaderboardCategoriesAsync(
        BookRankConfig config,
        CancellationToken cancellationToken
    )
    {
        BookRankMeta meta = await EnsureBookRankMetaAsync(config, cancellationToken)
            .ConfigureAwait(false);
        return meta.Categories;
    }

    private async Task<NovelLeaderboardPage> GetBookLeaderboardAsync(
        BookRankConfig config,
        string? categoryId,
        string? boardId,
        AudienceChannel? audience,
        string? sessionId,
        CancellationToken cancellationToken
    )
    {
        string normalizedCategoryId = string.IsNullOrWhiteSpace(categoryId)
            ? "0"
            : categoryId.Trim();
        if (!ValueNormalizer.IsNumericId(normalizedCategoryId))
        {
            throw new ArgumentException("排行榜分类 ID 必须为非负纯数字。", nameof(categoryId));
        }

        bool isAll = normalizedCategoryId == "0";
        string normalizedBoardId = string.IsNullOrWhiteSpace(boardId)
            ? (isAll ? config.DefaultMainBoardId : config.DefaultSubBoardId)
            : boardId.Trim();
        if (!ValueNormalizer.IsNumericId(normalizedBoardId))
        {
            throw new ArgumentException("排行榜榜单 ID 必须为纯数字。", nameof(boardId));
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
                "排行榜男女切换仅支持 Male 或 Female（或传 null 使用默认）。",
                nameof(audience)
            );
        }

        BookRankMeta meta = await EnsureBookRankMetaAsync(config, cancellationToken)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(meta.CellId))
        {
            return new NovelLeaderboardPage();
        }

        // 经典榜等不分男女的渠道与抓包保持一致（gender_list_type=0）
        string genderListType =
            audience == AudienceChannel.Male ? "1"
            : audience == AudienceChannel.Female ? "0"
            : config.TabType == NovelTabType ? "1"
            : "0";
        bool isRefresh = !string.IsNullOrWhiteSpace(sessionId);

        List<KeyValuePair<string, string>> query =
        [
            new("cell_id", meta.CellId),
            new("tab_type", config.TabType.ToString(CultureInfo.InvariantCulture)),
            new("book_type", "0"),
            new("change_type", "1"),
            new("offset", "0"),
            new("limit", "12"),
            new("algo_type", normalizedBoardId),
            new("category_id", normalizedCategoryId),
            new("gender_list_type", genderListType),
            new("list_type", "daily"),
            new("client_req_type", isRefresh ? "2" : "1"),
            new("genre_type", config.GenreType.ToString(CultureInfo.InvariantCulture)),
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

    private async Task<BookRankMeta> EnsureBookRankMetaAsync(
        BookRankConfig config,
        CancellationToken cancellationToken
    )
    {
        lock (_metaLock)
        {
            if (_bookRankMeta.TryGetValue(config.TabType, out BookRankMeta? cached))
            {
                return cached;
            }
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                config.TabType,
                clientTemplate: "0",
                cancellationToken
            )
            .ConfigureAwait(false);
        AppBookmallCellDto? rankCell = tab?.CellData.FirstOrDefault(c =>
            c.ShowType == config.ShowType
        );
        if (rankCell is null)
        {
            return new BookRankMeta(string.Empty, []);
        }

        string cellId = ResolveCellId(rankCell);
        IReadOnlyList<NovelLeaderboardCategory> categories = ParseNovelRankCategories(rankCell);
        BookRankMeta meta = new(cellId, categories);
        if (cellId.Length > 0)
        {
            lock (_metaLock)
            {
                _bookRankMeta[config.TabType] = meta;
            }
        }

        return meta;
    }

    private sealed record BookRankConfig(
        int TabType,
        int ShowType,
        int GenreType,
        string DefaultMainBoardId,
        string DefaultSubBoardId
    );

    private sealed record BookRankMeta(
        string CellId,
        IReadOnlyList<NovelLeaderboardCategory> Categories
    );

    private static IReadOnlyList<NovelLeaderboardCategory> ParseNovelRankCategories(
        AppBookmallCellDto rankCell
    )
    {
        Dictionary<string, string> urlParams = ParseNestedUrlParameters(rankCell.CellUrl);
        IReadOnlyList<NovelLeaderboardBoard> mainBoards = ParseBoardPairs(
            urlParams,
            "main_algo_type",
            "main_algo_name"
        );
        IReadOnlyList<NovelLeaderboardBoard> subBoards = ParseBoardPairs(
            urlParams,
            "sub_algo_type",
            "sub_algo_name"
        );

        // 若 cell_url 未携带主榜列表，回退到结构化 rank_algo_list
        if (
            mainBoards.Count == 0
            && rankCell.RankWithCategoryData?.RankAlgoList is { Count: > 0 } algoList
        )
        {
            List<NovelLeaderboardBoard> fallbackBoards = new(algoList.Count);
            foreach (AppBookmallRankAlgoDto algo in algoList)
            {
                if (
                    !string.IsNullOrWhiteSpace(algo.RankAlgo)
                    && !string.IsNullOrWhiteSpace(algo.RankName)
                )
                {
                    fallbackBoards.Add(
                        new NovelLeaderboardBoard { Id = algo.RankAlgo, Name = algo.RankName }
                    );
                }
            }

            mainBoards = fallbackBoards;
        }

        List<NovelLeaderboardCategory> categories = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        if (rankCell.RankWithCategoryData?.CategoryList is { Count: > 0 } rawCategories)
        {
            foreach (AppBookmallRankCategoryDto cat in rawCategories)
            {
                if (
                    string.IsNullOrWhiteSpace(cat.CategoryId)
                    || string.IsNullOrWhiteSpace(cat.CategoryName)
                    || !seen.Add(cat.CategoryId)
                )
                {
                    continue;
                }

                categories.Add(
                    new NovelLeaderboardCategory
                    {
                        Id = cat.CategoryId,
                        Name = cat.CategoryName,
                        IconUrl = cat.PicUrl,
                        Boards = cat.CategoryId == "0" ? mainBoards : subBoards,
                    }
                );
            }

            return categories;
        }

        if (
            urlParams.TryGetValue("category_ids", out string? rawIds)
            && urlParams.TryGetValue("category_names", out string? rawNames)
        )
        {
            string[] ids = rawIds.Split(',');
            string[] names = rawNames.Split(',');
            int count = Math.Min(ids.Length, names.Length);
            for (int i = 0; i < count; i++)
            {
                string id = ids[i].Trim();
                string name = names[i].Trim();
                if (id.Length == 0 || name.Length == 0 || !seen.Add(id))
                {
                    continue;
                }

                categories.Add(
                    new NovelLeaderboardCategory
                    {
                        Id = id,
                        Name = name,
                        Boards = id == "0" ? mainBoards : subBoards,
                    }
                );
            }
        }

        return categories;
    }

    private static IReadOnlyList<NovelLeaderboardBoard> ParseBoardPairs(
        Dictionary<string, string> parameters,
        string idKey,
        string nameKey
    )
    {
        if (
            !parameters.TryGetValue(idKey, out string? rawIds)
            || !parameters.TryGetValue(nameKey, out string? rawNames)
            || string.IsNullOrWhiteSpace(rawIds)
            || string.IsNullOrWhiteSpace(rawNames)
        )
        {
            return [];
        }

        string[] ids = rawIds.Split(',');
        string[] names = rawNames.Split(',');
        int count = Math.Min(ids.Length, names.Length);
        List<NovelLeaderboardBoard> boards = new(count);
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        for (int i = 0; i < count; i++)
        {
            string id = ids[i].Trim();
            string name = names[i].Trim();
            if (id.Length > 0 && name.Length > 0 && seen.Add(id))
            {
                boards.Add(new NovelLeaderboardBoard { Id = id, Name = name });
            }
        }

        return boards;
    }

    private static Dictionary<string, string> ParseNestedUrlParameters(string cellUrl)
    {
        Dictionary<string, string> merged = new(StringComparer.Ordinal);
        string current = cellUrl;
        for (int depth = 0; depth < 3 && !string.IsNullOrWhiteSpace(current); depth++)
        {
            int queryIndex = current.IndexOf('?');
            if (queryIndex < 0 || queryIndex + 1 >= current.Length)
            {
                break;
            }

            string? next = null;
            ReadOnlySpan<char> query = current.AsSpan(queryIndex + 1);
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
                merged[key] = value;
                if (key == "surl" || (next is null && key == "url"))
                {
                    next = value;
                }
            }

            if (next is null)
            {
                break;
            }

            current = next;
        }

        return merged;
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
                ChapterCount = book.SerialCount,
                ActiveReaderCount = book.ReadCount,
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
                ChapterCount = book.SerialCount,
                ActiveReaderCount = book.ReadCount,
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
