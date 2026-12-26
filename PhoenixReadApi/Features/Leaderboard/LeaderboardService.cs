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
    private const int ComicTabType = 9;
    private const int ComicRankShowType = 319;
    private const string DefaultShortDramaRankCellId = "7470092475068071998";

    private readonly Lock _metaLock = new();
    private readonly Lock _shortDramaSessionLock = new();
    private string _novelRankCellId = string.Empty;
    private string _comicRankCellId = string.Empty;
    private string _comicRankPlanId = string.Empty;
    private string _shortDramaRankCellId = string.Empty;
    private Dictionary<
        (string Selected, string Sub),
        IReadOnlyList<ShortDramaFilterGroup>
    >? _shortDramaFilterMap;
    private string? _lastRecommendSessionId;
    private readonly HashSet<string> _lastRecommendSeenIds = [with(StringComparer.Ordinal)];

    internal LeaderboardService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<IReadOnlyList<ShortDramaFilterGroup>> GetShortDramaLeaderboardFiltersAsync(
        ShortDramaLeaderboardCategory category,
        ShortDramaLeaderboardType type,
        CancellationToken cancellationToken
    )
    {
        (string selected, string sub, _) = ResolveShortDramaBoard(category, type);
        // 实测服务端会忽略臻果榜的 panel_selected_items 参数，返回空列表避免误导调用方
        if (type == ShortDramaLeaderboardType.Prestige)
        {
            return [];
        }

        (_, Dictionary<(string Selected, string Sub), IReadOnlyList<ShortDramaFilterGroup>> map) =
            await EnsureShortDramaPlanAsync(cancellationToken).ConfigureAwait(false);
        return map.TryGetValue((selected, sub), out IReadOnlyList<ShortDramaFilterGroup>? groups)
            ? groups
            : [];
    }

    internal async Task<ShortDramaLeaderboardPage> GetShortDramaLeaderboardAsync(
        ShortDramaLeaderboardCategory category,
        ShortDramaLeaderboardType type,
        string? filterItemId,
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

        (string selected, string sub, string boardTitle) = ResolveShortDramaBoard(category, type);
        (string cellId, _) = await EnsureShortDramaPlanAsync(cancellationToken)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(cellId))
        {
            cellId = DefaultShortDramaRankCellId;
        }

        string normalizedFilter = (filterItemId ?? string.Empty).Trim();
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

        bool trackRecommendSession =
            category == ShortDramaLeaderboardCategory.All
            && type == ShortDramaLeaderboardType.Recommend
            && normalizedFilter.Length == 0;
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
        bool isReservationBoard = type == ShortDramaLeaderboardType.Reservation;
        bool isAiDramaBoard = category == ShortDramaLeaderboardCategory.AiDrama;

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

    private async Task<(
        string CellId,
        Dictionary<(string Selected, string Sub), IReadOnlyList<ShortDramaFilterGroup>> Filters
    )> EnsureShortDramaPlanAsync(CancellationToken cancellationToken)
    {
        lock (_metaLock)
        {
            if (_shortDramaFilterMap is not null)
            {
                return (_shortDramaRankCellId, _shortDramaFilterMap);
            }
        }

        AppResponse<IReadOnlyList<AppShortRankPlanCellDto>> response = await _appTransport
            .GetAsync<IReadOnlyList<AppShortRankPlanCellDto>>(
                "/reading/bookapi/plan/v:version/",
                [
                    new("scene", "10"),
                    new("from", "video_ranklist"),
                    new("selected_items", "all"),
                    new("sub_selected_items", "ranklist_hot_sc"),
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
        Dictionary<(string Selected, string Sub), IReadOnlyList<ShortDramaFilterGroup>> map = [];

        foreach (AppShortRankSelectorItemDto top in planCell?.CellSelector?.OuterRow?.Items ?? [])
        {
            if (string.IsNullOrWhiteSpace(top.SelectorItemId))
            {
                continue;
            }

            foreach (AppShortRankSelectorItemDto sub in top.SubCellSelector?.OuterRow?.Items ?? [])
            {
                if (string.IsNullOrWhiteSpace(sub.SelectorItemId))
                {
                    continue;
                }

                IReadOnlyList<AppShortRankSelectorRowDto>? rows = sub.PanelSelector?.InnerRows;
                if (rows is not { Count: > 0 })
                {
                    continue;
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
                                Key = "panel_selected_items",
                                Name = row.RowName,
                                Items = items,
                            }
                        );
                    }
                }

                if (groups.Count > 0)
                {
                    map[(top.SelectorItemId, sub.SelectorItemId)] = groups;
                }
            }
        }

        lock (_metaLock)
        {
            _shortDramaRankCellId = cellId;
            _shortDramaFilterMap = map;
        }

        return (cellId, map);
    }

    private static (string Selected, string Sub, string Title) ResolveShortDramaBoard(
        ShortDramaLeaderboardCategory category,
        ShortDramaLeaderboardType type
    )
    {
        if (!Enum.IsDefined(category))
        {
            throw new ArgumentOutOfRangeException(
                nameof(category),
                category,
                "不支持的短剧排行榜分类。"
            );
        }

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "不支持的短剧排行榜类型。");
        }

        (string selected, string sub, string title)? match = (category, type) switch
        {
            (ShortDramaLeaderboardCategory.All, ShortDramaLeaderboardType.Recommend) => (
                "all",
                "ranklist_hot_sc",
                "推荐榜"
            ),
            (ShortDramaLeaderboardCategory.All, ShortDramaLeaderboardType.HotPlay) => (
                "all",
                "ranklist_hot_play_sc",
                "热播榜"
            ),
            (ShortDramaLeaderboardCategory.All, ShortDramaLeaderboardType.Prestige) => (
                "all",
                "ranklist_prestige",
                "臻果榜"
            ),
            (ShortDramaLeaderboardCategory.All, ShortDramaLeaderboardType.Reservation) => (
                "all",
                "ranklist_subscribe",
                "预约榜"
            ),
            (ShortDramaLeaderboardCategory.All, ShortDramaLeaderboardType.NewRelease) => (
                "all",
                "ranklist_new_rank_sc",
                "新剧榜"
            ),
            (ShortDramaLeaderboardCategory.All, ShortDramaLeaderboardType.HotSearch) => (
                "all",
                "ranklist_hot_search_sc",
                "热搜榜"
            ),
            (ShortDramaLeaderboardCategory.All, ShortDramaLeaderboardType.ChaseUpdate) => (
                "all",
                "ranklist_chase_update",
                "追更榜"
            ),
            (ShortDramaLeaderboardCategory.All, ShortDramaLeaderboardType.MustWatch) => (
                "all",
                "ranklist_must_watch",
                "必看榜"
            ),
            (ShortDramaLeaderboardCategory.All, ShortDramaLeaderboardType.MostFavorited) => (
                "all",
                "ranklist_followed",
                "收藏榜"
            ),
            (ShortDramaLeaderboardCategory.SeriesAlbum, ShortDramaLeaderboardType.Recommend) => (
                "series_album",
                "series_album_hot_sc",
                "系列剧推荐榜"
            ),
            (ShortDramaLeaderboardCategory.SeriesAlbum, ShortDramaLeaderboardType.NewSeason) => (
                "series_album",
                "series_album_new_rank",
                "系列剧新季榜"
            ),
            (ShortDramaLeaderboardCategory.MotionComic, ShortDramaLeaderboardType.Recommend) => (
                "comic_series_rank",
                "comic_series_hot_rank",
                "漫剧推荐榜"
            ),
            (ShortDramaLeaderboardCategory.MotionComic, ShortDramaLeaderboardType.HotPlay) => (
                "comic_series_rank",
                "comic_series_hot_play",
                "漫剧热播榜"
            ),
            (ShortDramaLeaderboardCategory.MotionComic, ShortDramaLeaderboardType.Prestige) => (
                "comic_series_rank",
                "comic_series_prestige",
                "漫剧臻果榜"
            ),
            (ShortDramaLeaderboardCategory.MotionComic, ShortDramaLeaderboardType.NewRelease) => (
                "comic_series_rank",
                "comic_series_new_rank",
                "漫剧新剧榜"
            ),
            (ShortDramaLeaderboardCategory.MotionComic, ShortDramaLeaderboardType.Reservation) => (
                "comic_series_rank",
                "comic_series_subscribe",
                "漫剧预约榜"
            ),
            (ShortDramaLeaderboardCategory.MotionComic, ShortDramaLeaderboardType.HotSearch) => (
                "comic_series_rank",
                "comic_series_hot_search",
                "漫剧热搜榜"
            ),
            (ShortDramaLeaderboardCategory.LiveDrama, ShortDramaLeaderboardType.Recommend) => (
                "human",
                "human_hot_sc",
                "真人剧推荐榜"
            ),
            (ShortDramaLeaderboardCategory.LiveDrama, ShortDramaLeaderboardType.HotPlay) => (
                "human",
                "human_hot_play",
                "真人剧热播榜"
            ),
            (ShortDramaLeaderboardCategory.LiveDrama, ShortDramaLeaderboardType.Prestige) => (
                "human",
                "human_prestige",
                "真人剧臻果榜"
            ),
            (ShortDramaLeaderboardCategory.LiveDrama, ShortDramaLeaderboardType.NewRelease) => (
                "human",
                "human_new_rank",
                "真人剧新剧榜"
            ),
            (ShortDramaLeaderboardCategory.LiveDrama, ShortDramaLeaderboardType.Reservation) => (
                "human",
                "human_subscribe",
                "真人剧预约榜"
            ),
            (ShortDramaLeaderboardCategory.LiveDrama, ShortDramaLeaderboardType.HotSearch) => (
                "human",
                "human_hot_search",
                "真人剧热搜榜"
            ),
            (ShortDramaLeaderboardCategory.LiveDrama, ShortDramaLeaderboardType.MustWatch) => (
                "human",
                "human_must_watch",
                "真人剧必看榜"
            ),
            (ShortDramaLeaderboardCategory.LiveDrama, ShortDramaLeaderboardType.MostFavorited) => (
                "human",
                "human_followed",
                "真人剧收藏榜"
            ),
            (ShortDramaLeaderboardCategory.AiDrama, ShortDramaLeaderboardType.Recommend) => (
                "ai_playlet",
                "ai_playlet_hot_sc",
                "AI剧推荐榜"
            ),
            (ShortDramaLeaderboardCategory.AiDrama, ShortDramaLeaderboardType.HotPlay) => (
                "ai_playlet",
                "ai_playlet_hot_play",
                "AI剧热播榜"
            ),
            (ShortDramaLeaderboardCategory.AiDrama, ShortDramaLeaderboardType.Prestige) => (
                "ai_playlet",
                "ai_playlet_prestige",
                "AI剧臻果榜"
            ),
            (ShortDramaLeaderboardCategory.AiDrama, ShortDramaLeaderboardType.NewRelease) => (
                "ai_playlet",
                "ai_playlet_new_rank",
                "AI剧新剧榜"
            ),
            (ShortDramaLeaderboardCategory.AiDrama, ShortDramaLeaderboardType.Reservation) => (
                "ai_playlet",
                "ai_playlet_subscribe",
                "AI剧预约榜"
            ),
            (ShortDramaLeaderboardCategory.AiDrama, ShortDramaLeaderboardType.HotSearch) => (
                "ai_playlet",
                "ai_playlet_hot_search",
                "AI剧热搜榜"
            ),
            (ShortDramaLeaderboardCategory.AiDrama, ShortDramaLeaderboardType.MustWatch) => (
                "ai_playlet",
                "ai_playlet_must_watch",
                "AI剧必看榜"
            ),
            (ShortDramaLeaderboardCategory.AiDrama, ShortDramaLeaderboardType.MostFavorited) => (
                "ai_playlet",
                "ai_playlet_followed",
                "AI剧收藏榜"
            ),
            _ => null,
        };

        return match
            ?? throw new ArgumentException(
                $"短剧排行榜分类 {category} 不支持榜单类型 {type}。",
                nameof(type)
            );
    }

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
