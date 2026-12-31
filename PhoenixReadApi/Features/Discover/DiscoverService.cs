using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PhoenixReadApi.Internal.Contracts.App.Catalog;
using PhoenixReadApi.Internal.Contracts.App.Discover;
using PhoenixReadApi.Internal.Contracts.App.Search;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Features.Search;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Discover;

using Audiobook = PhoenixReadApi.Audiobook;
using Drama = PhoenixReadApi.Drama;
using Post = PhoenixReadApi.Post;
using ShortVideo = PhoenixReadApi.ShortVideo;
using User = PhoenixReadApi.User;
using VideoAlbum = PhoenixReadApi.VideoAlbum;

/// <summary>负责 App 首页 11 个发现频道的瀑布流抓取、过滤与游标续传。</summary>
internal sealed partial class DiscoverService : PhoenixFeatureService
{
    private const int ComprehensiveTabType = 8;
    private const int LiveDramaTabType = 38;
    private const int MotionComicTabType = 32;
    private const int CommunityTabType = 21;
    private const int AudiobookTabType = 5;
    private const int NovelTabType = 2;
    private const int ComicTabType = 9;
    private const int MovieTabType = 14;
    private const int AudioVisualTabType = 19;
    private const int ClassicTabType = 11;
    private const int KnowledgeTabType = 12;

    private const int NovelGuessYouLikeShowType = 125;
    private const int ClassicGuessYouLikeShowType = 192;
    private const int ComicHotShowType = 188;
    private const int MovieRecommendShowType = 400;
    private const int AudioVisualSectionShowType = 401;
    private const int AudioVisualBannerShowType = 100;
    private const int AudioVisualTitleShowType = 510;
    private const int MaxCommunityFilterIds = 30;
    private const string ComicHotCellName = "热门推荐";

    private readonly Lock _comicMetaLock = new();
    private ComicHotMeta? _cachedComicMeta;
    private readonly Lock _dramaFilterMetaLock = new();
    private readonly Dictionary<int, DramaTabFilterMeta> _dramaTabFilterMeta = [];

    internal DiscoverService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<DiscoverPage<ComprehensiveDiscoverItem>> GetComprehensivePageAsync(
        DramaType? type,
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        if (type.HasValue && !Enum.IsDefined(type.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "不支持的短剧子筛选类型。");
        }

        if (!string.IsNullOrWhiteSpace(cursor))
        {
            return await FetchChangePageAsync<ComprehensiveDiscoverItem>(
                    cursor,
                    static (cellData, cellView, items, seen) =>
                        ExtractComprehensiveFromChange(cellData, cellView, items, seen),
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        string selectedItems = ResolveSelectedItems(type);
        AppBookmallTabItemDto? tab = await FetchTabAsync(
                ComprehensiveTabType,
                clientReqType: "4",
                clientTemplate: "12",
                selectedItems,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<ComprehensiveDiscoverItem> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        DiscoverCellChangeState? continuation = tab is null
            ? null
            : FindDefaultContinuation(tab, ComprehensiveTabType, selectedItems, limit: 20);

        if (tab is not null && !(type.HasValue && continuation is not null))
        {
            foreach (AppBookmallCellDto cell in tab.CellData ?? [])
            {
                ExtractComprehensiveCell(cell, items, seen);
            }
        }

        return await CompleteTabPageAsync(
                continuation,
                items,
                seen,
                defaultOffset: items.Count,
                static (cellData, cellView, list, s) =>
                    ExtractComprehensiveFromChange(cellData, cellView, list, s),
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    internal Task<IReadOnlyList<ShortDramaFilterGroup>> GetLiveDramaFiltersAsync(
        CancellationToken cancellationToken
    ) => GetDramaTabFiltersAsync(LiveDramaTabType, cancellationToken);

    internal Task<IReadOnlyList<ShortDramaFilterGroup>> GetMotionComicFiltersAsync(
        CancellationToken cancellationToken
    ) => GetDramaTabFiltersAsync(MotionComicTabType, cancellationToken);

    internal Task<DiscoverPage<Drama>> GetLiveDramaPageAsync(
        IEnumerable<string>? filterItemIds,
        string? cursor,
        CancellationToken cancellationToken
    ) => GetFilteredDramaTabPageAsync(LiveDramaTabType, filterItemIds, cursor, cancellationToken);

    internal Task<DiscoverPage<Drama>> GetMotionComicPageAsync(
        IEnumerable<string>? filterItemIds,
        string? cursor,
        CancellationToken cancellationToken
    ) => GetFilteredDramaTabPageAsync(MotionComicTabType, filterItemIds, cursor, cancellationToken);

    internal async Task<DiscoverPage<CommunityDiscoverItem>> GetCommunityPageAsync(
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            DiscoverCellChangeState state = DecodeCursor(cursor);
            AppBookmallCellChangeResponse response = await FetchCellChangeCoreAsync(
                    state,
                    cancellationToken
                )
                .ConfigureAwait(false);

            List<CommunityDiscoverItem> nextItems = [];
            HashSet<string> nextSeen = [with(StringComparer.Ordinal)];
            List<string> filterIds = SplitFilterIds(state.FilterIds);
            ExtractCommunityFromChange(
                response.Data.CellData,
                response.Data.CellView,
                nextItems,
                nextSeen,
                filterIds
            );

            return BuildNextPage(state, response.Data, nextItems, AppendFilterIds(filterIds));
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                CommunityTabType,
                clientReqType: "4",
                clientTemplate: "12",
                selectedItems: string.Empty,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<CommunityDiscoverItem> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        List<string> initialFilterIds = [];
        foreach (AppBookmallCellDto cell in tab?.CellData ?? [])
        {
            ExtractCommunityCell(cell, items, seen, initialFilterIds);
        }

        DiscoverCellChangeState? continuation = tab is null
            ? null
            : FindDefaultContinuation(
                tab,
                CommunityTabType,
                selectedItems: string.Empty,
                limit: 0,
                includeCategoryZero: true
            );

        if (continuation is not null)
        {
            continuation = continuation with
            {
                Offset = continuation.Offset > 0 ? continuation.Offset : items.Count,
                FilterIds = AppendFilterIds(initialFilterIds),
            };
        }

        return new DiscoverPage<CommunityDiscoverItem>
        {
            Items = items,
            Cursor = continuation is null ? string.Empty : EncodeCursor(continuation),
            HasMore = continuation is not null,
        };
    }

    internal async Task<DiscoverPage<Audiobook>> GetAudiobookPageAsync(
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            return await FetchChangePageAsync<Audiobook>(
                    cursor,
                    static (cellData, cellView, items, seen) =>
                        ExtractAudiobooksFromChange(cellData, cellView, items, seen),
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                AudiobookTabType,
                clientReqType: "4",
                clientTemplate: "12",
                selectedItems: string.Empty,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<Audiobook> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (AppBookmallCellDto cell in tab?.CellData ?? [])
        {
            ExtractAudiobooksFromCell(cell, items, seen);
        }

        DiscoverCellChangeState? continuation = tab is null
            ? null
            : FindDefaultContinuation(
                tab,
                AudiobookTabType,
                selectedItems: string.Empty,
                limit: 0,
                includeCategoryZero: true
            );

        return await CompleteTabPageAsync(
                continuation,
                items,
                seen,
                defaultOffset: items.Count,
                static (cellData, cellView, list, s) =>
                    ExtractAudiobooksFromChange(cellData, cellView, list, s),
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    internal Task<DiscoverPage<Novel>> GetNovelPageAsync(
        string? cursor,
        CancellationToken cancellationToken
    ) => GetNovelLikePageAsync(NovelTabType, NovelGuessYouLikeShowType, cursor, cancellationToken);

    internal Task<DiscoverPage<Novel>> GetClassicPageAsync(
        string? cursor,
        CancellationToken cancellationToken
    ) =>
        GetNovelLikePageAsync(
            ClassicTabType,
            ClassicGuessYouLikeShowType,
            cursor,
            cancellationToken
        );

    internal Task<DiscoverPage<Novel>> GetKnowledgePageAsync(
        string? cursor,
        CancellationToken cancellationToken
    ) =>
        GetNovelLikePageAsync(
            KnowledgeTabType,
            ClassicGuessYouLikeShowType,
            cursor,
            cancellationToken
        );

    internal async Task<IReadOnlyList<ComicHotCategory>> GetComicCategoriesAsync(
        CancellationToken cancellationToken
    )
    {
        ComicHotMeta meta = await EnsureComicHotMetaAsync(cancellationToken).ConfigureAwait(false);
        return meta.Categories;
    }

    internal async Task<DiscoverPage<Comic>> GetComicPageAsync(
        string? categoryId,
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            DiscoverCellChangeState state = DecodeCursor(cursor);
            return await FetchComicHotChangeAsync(state, cancellationToken).ConfigureAwait(false);
        }

        string normalizedCategoryId = string.IsNullOrWhiteSpace(categoryId)
            ? string.Empty
            : categoryId.Trim();
        if (normalizedCategoryId.Length > 0 && !ValueNormalizer.IsNumericId(normalizedCategoryId))
        {
            throw new ArgumentException("漫画分类 ID 必须为非负纯数字。", nameof(categoryId));
        }

        ComicHotMeta? cached;
        lock (_comicMetaLock)
        {
            cached = _cachedComicMeta;
        }

        // 首次调用直接拉取 tab/v，一次完成元数据缓存与默认分类首屏提取
        if (cached is null)
        {
            AppBookmallTabItemDto? tab = await FetchTabAsync(
                    ComicTabType,
                    clientReqType: "4",
                    clientTemplate: "4",
                    selectedItems: string.Empty,
                    cancellationToken
                )
                .ConfigureAwait(false);

            AppBookmallCellDto? hotCell = tab?.CellData.FirstOrDefault(static c =>
                c.ShowType == ComicHotShowType
            );
            if (hotCell is null)
            {
                return new DiscoverPage<Comic>();
            }

            cached = BuildAndCacheComicHotMeta(hotCell);
            string resolvedFirst = ResolveComicCategoryId(cached, normalizedCategoryId);
            int parsedFirst = int.Parse(
                resolvedFirst,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture
            );

            List<Comic> firstItems = [];
            HashSet<string> seen = [with(StringComparer.Ordinal)];
            ExtractComicsFromPictureData(
                hotCell.PictureData,
                parsedFirst,
                firstItems,
                seen,
                allowFallbackToOtherGroups: false
            );
            if (firstItems.Count > 0)
            {
                DiscoverCellChangeState nextState = new()
                {
                    CellId = cached.CellId,
                    PlanId = cached.PlanId,
                    CategoryId = resolvedFirst,
                    TabType = ComicTabType.ToString(CultureInfo.InvariantCulture),
                    ShowType = ComicHotShowType.ToString(CultureInfo.InvariantCulture),
                    Offset = firstItems.Count,
                    Limit = 24,
                    UseV1Endpoint = true,
                };
                return new DiscoverPage<Comic>
                {
                    Items = firstItems,
                    Cursor = string.IsNullOrWhiteSpace(cached.CellId)
                        ? string.Empty
                        : EncodeCursor(nextState),
                    HasMore = !string.IsNullOrWhiteSpace(cached.CellId),
                };
            }

            normalizedCategoryId = resolvedFirst;
        }

        if (string.IsNullOrWhiteSpace(cached.CellId))
        {
            return new DiscoverPage<Comic>();
        }

        string effectiveCategoryId = ResolveComicCategoryId(cached, normalizedCategoryId);
        DiscoverCellChangeState initialState = new()
        {
            CellId = cached.CellId,
            PlanId = cached.PlanId,
            CategoryId = effectiveCategoryId,
            TabType = ComicTabType.ToString(CultureInfo.InvariantCulture),
            ShowType = ComicHotShowType.ToString(CultureInfo.InvariantCulture),
            Offset = 0,
            Limit = 24,
            UseV1Endpoint = true,
        };
        return await FetchComicHotChangeAsync(initialState, cancellationToken)
            .ConfigureAwait(false);
    }

    internal async Task<DiscoverPage<Drama>> GetMoviePageAsync(
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            return await FetchChangePageAsync<Drama>(
                    cursor,
                    static (cellData, cellView, items, seen) =>
                        ExtractDramasFromChange(cellData, cellView, items, seen),
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                MovieTabType,
                clientReqType: "1",
                clientTemplate: null,
                selectedItems: string.Empty,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<Drama> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        AppBookmallCellDto? anchorCell = null;
        int anchorOffset = 0;

        foreach (AppBookmallCellDto cell in tab?.CellData ?? [])
        {
            int before = items.Count;
            ExtractDramasFromCell(cell, items, seen);
            if (cell.ShowType == MovieRecommendShowType)
            {
                anchorCell = cell;
                anchorOffset = items.Count - before;
            }
        }

        DiscoverCellChangeState? continuation =
            tab is not null && anchorCell is not null
                ? CreateCellState(
                    tab,
                    anchorCell,
                    MovieTabType,
                    selectedItems: string.Empty,
                    limit: 0,
                    includeCategoryZero: true,
                    offsetOverride: anchorCell.NextOffset > 0 ? anchorCell.NextOffset : anchorOffset
                )
                : null;

        return new DiscoverPage<Drama>
        {
            Items = items,
            Cursor = continuation is null ? string.Empty : EncodeCursor(continuation),
            HasMore = continuation is not null,
        };
    }

    internal async Task<DiscoverPage<Drama>> GetAudioVisualPageAsync(
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            return await FetchChangePageAsync<Drama>(
                    cursor,
                    static (cellData, cellView, items, seen) =>
                        ExtractDramasFromChange(cellData, cellView, items, seen),
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                AudioVisualTabType,
                clientReqType: "1",
                clientTemplate: null,
                selectedItems: string.Empty,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<Drama> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        AppBookmallCellDto? anchorCell = null;
        int anchorOffset = 0;

        foreach (AppBookmallCellDto cell in tab?.CellData ?? [])
        {
            if (cell.ShowType is AudioVisualBannerShowType or AudioVisualTitleShowType)
            {
                continue;
            }

            int before = items.Count;
            ExtractDramasFromCell(cell, items, seen);
            if (cell.ShowType == AudioVisualSectionShowType)
            {
                anchorCell = cell;
                anchorOffset = items.Count - before;
            }
        }

        DiscoverCellChangeState? continuation =
            tab is not null && anchorCell is not null
                ? CreateCellState(
                    tab,
                    anchorCell,
                    AudioVisualTabType,
                    selectedItems: string.Empty,
                    limit: 0,
                    includeCategoryZero: true,
                    offsetOverride: anchorCell.NextOffset > 0 ? anchorCell.NextOffset : anchorOffset
                )
                : null;

        return new DiscoverPage<Drama>
        {
            Items = items,
            Cursor = continuation is null ? string.Empty : EncodeCursor(continuation),
            HasMore = continuation is not null,
        };
    }

    private async Task<IReadOnlyList<ShortDramaFilterGroup>> GetDramaTabFiltersAsync(
        int tabType,
        CancellationToken cancellationToken
    )
    {
        DramaTabFilterMeta? meta = await EnsureDramaTabFilterMetaAsync(tabType, cancellationToken)
            .ConfigureAwait(false);
        return meta?.Filters ?? [];
    }

    private async Task<DiscoverPage<Drama>> GetFilteredDramaTabPageAsync(
        int tabType,
        IEnumerable<string>? filterItemIds,
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            return await FetchChangePageAsync<Drama>(
                    cursor,
                    static (cellData, cellView, items, seen) =>
                        ExtractDramasFromChange(cellData, cellView, items, seen),
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        List<string> normalizedIds = NormalizeFilterItemIds(filterItemIds);
        if (normalizedIds.Count == 0)
        {
            return await GetStandardDramaTabPageAsync(
                    tabType,
                    clientReqType: "4",
                    clientTemplate: "12",
                    cursor: null,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        DramaTabFilterMeta? meta = await EnsureDramaTabFilterMetaAsync(tabType, cancellationToken)
            .ConfigureAwait(false);
        if (meta is null || string.IsNullOrWhiteSpace(meta.CellId))
        {
            return new DiscoverPage<Drama>();
        }

        DiscoverCellChangeState initialState = new()
        {
            CellId = meta.CellId,
            PlanId = meta.PlanId,
            TabType = tabType.ToString(CultureInfo.InvariantCulture),
            ShowType = "506",
            ClientTemplate = "12",
            SelectedItems = string.Join(',', normalizedIds),
            Offset = 0,
            Limit = 0,
        };

        AppBookmallCellChangeResponse response = await FetchCellChangeCoreAsync(
                initialState,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<Drama> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        ExtractDramasFromChange(response.Data.CellData, response.Data.CellView, items, seen);
        return BuildNextPage(initialState, response.Data, items, filterIds: string.Empty);
    }

    private async Task<DramaTabFilterMeta?> EnsureDramaTabFilterMetaAsync(
        int tabType,
        CancellationToken cancellationToken
    )
    {
        lock (_dramaFilterMetaLock)
        {
            if (_dramaTabFilterMeta.TryGetValue(tabType, out DramaTabFilterMeta? cached))
            {
                return cached;
            }
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                tabType,
                clientReqType: "4",
                clientTemplate: "12",
                selectedItems: string.Empty,
                cancellationToken
            )
            .ConfigureAwait(false);
        return tab is null ? null : CacheDramaTabFilterMeta(tabType, tab);
    }

    private DramaTabFilterMeta? CacheDramaTabFilterMeta(int tabType, AppBookmallTabItemDto tab)
    {
        AppBookmallCellDto? selectorCell = tab.CellData.FirstOrDefault(static c =>
            c.CellSelector?.InnerRows is { Count: > 0 }
        );
        if (selectorCell is null)
        {
            return null;
        }

        string cellId = ResolveCellId(selectorCell);
        if (string.IsNullOrWhiteSpace(cellId))
        {
            return null;
        }

        List<ShortDramaFilterGroup> groups = [];
        foreach (AppShortRankSelectorRowDto row in selectorCell.CellSelector!.InnerRows!)
        {
            List<ShortDramaFilterItem> items = [];
            foreach (AppShortRankSelectorItemDto option in row.Items ?? [])
            {
                if (
                    !string.IsNullOrWhiteSpace(option.ShowName)
                    && !string.IsNullOrWhiteSpace(option.SelectorItemId)
                )
                {
                    items.Add(
                        new ShortDramaFilterItem
                        {
                            Name = option.ShowName,
                            Value = option.SelectorItemId,
                        }
                    );
                }
            }

            if (items.Count > 0)
            {
                groups.Add(
                    new ShortDramaFilterGroup
                    {
                        Key = row.Type,
                        Name = row.RowName,
                        Items = items,
                    }
                );
            }
        }

        DramaTabFilterMeta meta = new(cellId, tab.BookstoreId ?? string.Empty, groups);
        lock (_dramaFilterMetaLock)
        {
            _dramaTabFilterMeta[tabType] = meta;
        }

        return meta;
    }

    private static List<string> NormalizeFilterItemIds(IEnumerable<string>? filterItemIds)
    {
        if (filterItemIds is null)
        {
            return [];
        }

        List<string> result = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (string? raw in filterItemIds)
        {
            string trimmed = (raw ?? string.Empty).Trim();
            if (trimmed.Length > 0 && seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }

    private async Task<DiscoverPage<Drama>> GetStandardDramaTabPageAsync(
        int tabType,
        string clientReqType,
        string? clientTemplate,
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            return await FetchChangePageAsync<Drama>(
                    cursor,
                    static (cellData, cellView, items, seen) =>
                        ExtractDramasFromChange(cellData, cellView, items, seen),
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                tabType,
                clientReqType,
                clientTemplate,
                selectedItems: string.Empty,
                cancellationToken
            )
            .ConfigureAwait(false);

        if (tab is not null)
        {
            CacheDramaTabFilterMeta(tabType, tab);
        }

        List<Drama> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (AppBookmallCellDto cell in tab?.CellData ?? [])
        {
            ExtractDramasFromCell(cell, items, seen);
        }

        DiscoverCellChangeState? continuation = tab is null
            ? null
            : FindDefaultContinuation(tab, tabType, selectedItems: string.Empty, limit: 20);

        return await CompleteTabPageAsync(
                continuation,
                items,
                seen,
                defaultOffset: items.Count,
                static (cellData, cellView, list, s) =>
                    ExtractDramasFromChange(cellData, cellView, list, s),
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    private async Task<DiscoverPage<Novel>> GetNovelLikePageAsync(
        int tabType,
        int targetShowType,
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            return await FetchChangePageAsync<Novel>(
                    cursor,
                    static (cellData, cellView, items, seen) =>
                        ExtractNovelsFromChange(cellData, cellView, items, seen),
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                tabType,
                clientReqType: "4",
                clientTemplate: "0",
                selectedItems: string.Empty,
                cancellationToken
            )
            .ConfigureAwait(false);

        AppBookmallCellDto? targetCell = tab?.CellData.FirstOrDefault(c =>
            c.ShowType == targetShowType
        );
        List<Novel> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        if (targetCell is not null)
        {
            ExtractNovelsFromCell(targetCell, items, seen);
        }

        DiscoverCellChangeState? continuation =
            tab is not null && targetCell is not null
                ? CreateCellState(
                    tab,
                    targetCell,
                    tabType,
                    selectedItems: string.Empty,
                    limit: 10,
                    includeCategoryZero: true,
                    offsetOverride: targetCell.NextOffset > 0 ? targetCell.NextOffset : items.Count
                )
                : null;

        return await CompleteTabPageAsync(
                continuation,
                items,
                seen,
                defaultOffset: items.Count,
                static (cellData, cellView, list, s) =>
                    ExtractNovelsFromChange(cellData, cellView, list, s),
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    private async Task<DiscoverPage<Comic>> FetchComicHotChangeAsync(
        DiscoverCellChangeState state,
        CancellationToken cancellationToken
    )
    {
        List<KeyValuePair<string, string>> query =
        [
            new("cell_name", ComicHotCellName),
            new("book_type", "2"),
            new("filter_ids", string.Empty),
            new("offset", state.Offset.ToString(CultureInfo.InvariantCulture)),
            new("session_id", state.SessionId),
            new("change_type", "1"),
            new("show_comic_update_tag", "1"),
            new("category_id", state.CategoryId),
            new("tab_type", state.TabType),
            new(
                "limit",
                (state.Limit > 0 ? state.Limit : 24).ToString(CultureInfo.InvariantCulture)
            ),
            new("cell_id", state.CellId),
            new("enable_canvas", "1"),
            new("client_req_type", "0"),
            new("bookType", "2"),
        ];
        if (!string.IsNullOrWhiteSpace(state.PlanId))
        {
            query.Add(new("plan_id", state.PlanId));
        }

        AppBookmallCellChangeResponse response = await _appTransport
            .GetRootAsync<AppBookmallCellChangeResponse>(
                "/reading/bookapi/bookmall/cell/change/v1/",
                query,
                cancellationToken
            )
            .ConfigureAwait(false);

        int categoryId = int.TryParse(
            state.CategoryId,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out int parsed
        )
            ? parsed
            : 0;
        List<Comic> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        ExtractComicsFromPictureData(response.Data.CellView.PictureData, categoryId, items, seen);

        string nextCursor = string.Empty;
        if (response.Data.HasMore && response.Data.NextOffset > state.Offset)
        {
            DiscoverCellChangeState nextState = state with
            {
                Offset = response.Data.NextOffset,
                SessionId = !string.IsNullOrWhiteSpace(response.Data.SessionId)
                    ? response.Data.SessionId
                    : state.SessionId,
            };
            nextCursor = EncodeCursor(nextState);
        }

        return new DiscoverPage<Comic>
        {
            Items = items,
            Cursor = nextCursor,
            HasMore = response.Data.HasMore && nextCursor.Length > 0,
        };
    }

    private async Task<AppBookmallTabItemDto?> FetchTabAsync(
        int tabType,
        string clientReqType,
        string? clientTemplate,
        string selectedItems,
        CancellationToken cancellationToken
    )
    {
        string requestTab = tabType.ToString(CultureInfo.InvariantCulture);
        List<KeyValuePair<string, string>> query =
        [
            new("tab_type", requestTab),
            new("bottom_tab_type", "0"),
            new("bottom_tab_type_list", "7,0,1,5,2,4"),
            new("offset", "0"),
            new("client_req_type", clientReqType),
            new("user_is_login", UserIsLogin),
        ];

        if (!string.IsNullOrWhiteSpace(clientTemplate))
        {
            query.Add(new("client_template", clientTemplate));
        }

        if (!string.IsNullOrEmpty(selectedItems))
        {
            query.Add(new("selected_items", selectedItems));
        }

        AppBookmallTabResponse tabResponse = await _appTransport
            .GetRootAsync<AppBookmallTabResponse>(
                "/reading/bookapi/bookmall/tab/v",
                query,
                cancellationToken,
                skipDeviceAndSignature: true
            )
            .ConfigureAwait(false);

        IReadOnlyList<AppBookmallTabItemDto> tabItems = tabResponse.Data?.TabItems ?? [];
        return tabItems.FirstOrDefault(t => t.TabType == tabType && t.CellData is { Count: > 0 })
            ?? tabItems.FirstOrDefault(t => t.TabType == tabType)
            ?? tabItems.FirstOrDefault();
    }

    private async Task<DiscoverPage<T>> FetchChangePageAsync<T>(
        string cursor,
        Action<
            IReadOnlyList<AppBookmallCellDto>,
            AppBookmallCellViewDto,
            List<T>,
            HashSet<string>
        > extract,
        CancellationToken cancellationToken
    )
    {
        DiscoverCellChangeState state = DecodeCursor(cursor);
        AppBookmallCellChangeResponse response = await FetchCellChangeCoreAsync(
                state,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<T> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        extract(response.Data.CellData, response.Data.CellView, items, seen);

        return BuildNextPage(state, response.Data, items, filterIds: string.Empty);
    }

    private async Task<DiscoverPage<T>> CompleteTabPageAsync<T>(
        DiscoverCellChangeState? continuation,
        List<T> items,
        HashSet<string> seen,
        int defaultOffset,
        Action<
            IReadOnlyList<AppBookmallCellDto>,
            AppBookmallCellViewDto,
            List<T>,
            HashSet<string>
        > extract,
        CancellationToken cancellationToken
    )
    {
        if (continuation is null || string.IsNullOrWhiteSpace(continuation.CellId))
        {
            return new DiscoverPage<T> { Items = items };
        }

        if (items.Count == 0)
        {
            try
            {
                AppBookmallCellChangeResponse response = await FetchCellChangeCoreAsync(
                        continuation,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
                extract(response.Data.CellData, response.Data.CellView, items, seen);
                return BuildNextPage(continuation, response.Data, items, filterIds: string.Empty);
            }
            catch (PhoenixReadApiException)
            {
                return new DiscoverPage<T> { Items = items };
            }
        }

        DiscoverCellChangeState nextState =
            continuation.Offset > 0 ? continuation : continuation with { Offset = defaultOffset };
        return new DiscoverPage<T>
        {
            Items = items,
            Cursor = EncodeCursor(nextState),
            HasMore = true,
        };
    }

    private Task<AppBookmallCellChangeResponse> FetchCellChangeCoreAsync(
        DiscoverCellChangeState state,
        CancellationToken cancellationToken
    )
    {
        List<KeyValuePair<string, string>> query =
        [
            new("cell_id", state.CellId),
            new("offset", state.Offset.ToString(CultureInfo.InvariantCulture)),
            new("limit", state.Limit.ToString(CultureInfo.InvariantCulture)),
            new("change_type", "0"),
            new("tab_type", state.TabType),
            new("show_type", state.ShowType),
            new("client_req_type", "2"),
            new("session_id", state.SessionId),
            new("user_is_login", UserIsLogin),
        ];

        if (!string.IsNullOrWhiteSpace(state.ClientTemplate))
        {
            query.Add(new("client_template", state.ClientTemplate));
        }

        if (!string.IsNullOrWhiteSpace(state.SelectedItems))
        {
            query.Add(new("selected_items", state.SelectedItems));
            query.Add(new("unlimited_selector_change_type", "2"));
        }

        if (!string.IsNullOrWhiteSpace(state.CategoryId))
        {
            query.Add(new("category_id", state.CategoryId));
        }

        if (!string.IsNullOrWhiteSpace(state.PlanId))
        {
            query.Add(new("plan_id", state.PlanId));
        }

        if (!string.IsNullOrWhiteSpace(state.FilterIds))
        {
            query.Add(new("filter_ids", state.FilterIds));
        }

        return _appTransport.GetRootAsync<AppBookmallCellChangeResponse>(
            "/reading/bookapi/bookmall/cell/change/v",
            query,
            cancellationToken
        );
    }

    private async Task<ComicHotMeta> EnsureComicHotMetaAsync(CancellationToken cancellationToken)
    {
        lock (_comicMetaLock)
        {
            if (_cachedComicMeta is not null)
            {
                return _cachedComicMeta;
            }
        }

        AppBookmallTabItemDto? tab = await FetchTabAsync(
                ComicTabType,
                clientReqType: "4",
                clientTemplate: "4",
                selectedItems: string.Empty,
                cancellationToken
            )
            .ConfigureAwait(false);
        AppBookmallCellDto? hotCell = tab?.CellData.FirstOrDefault(static c =>
            c.ShowType == ComicHotShowType
        );
        if (hotCell is null)
        {
            return new ComicHotMeta(string.Empty, string.Empty, []);
        }

        return BuildAndCacheComicHotMeta(hotCell);
    }

    private ComicHotMeta BuildAndCacheComicHotMeta(AppBookmallCellDto hotCell)
    {
        string cellId = ResolveCellId(hotCell);
        string planId = ParsePlanIdFromUrl(hotCell.CellUrl);
        List<ComicHotCategory> categories = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (AppBookmallPictureData group in hotCell.PictureData ?? [])
        {
            if (group.CategoryId <= 0 || string.IsNullOrWhiteSpace(group.Title))
            {
                continue;
            }

            string id = group.CategoryId.ToString(CultureInfo.InvariantCulture);
            if (seen.Add(id))
            {
                categories.Add(new ComicHotCategory { Id = id, Name = group.Title.Trim() });
            }
        }

        ComicHotMeta meta = new(cellId, planId, categories);
        if (cellId.Length > 0)
        {
            lock (_comicMetaLock)
            {
                _cachedComicMeta = meta;
            }
        }

        return meta;
    }

    private static string ResolveComicCategoryId(ComicHotMeta meta, string normalizedCategoryId)
    {
        if (normalizedCategoryId.Length == 0)
        {
            return meta.Categories.Count > 0 ? meta.Categories[0].Id : "1";
        }

        if (
            meta.Categories.Count > 0
            && !meta.Categories.Any(c =>
                string.Equals(c.Id, normalizedCategoryId, StringComparison.Ordinal)
            )
        )
        {
            throw new ArgumentException(
                $"不支持的漫画热门推荐分类：{normalizedCategoryId}。",
                "categoryId"
            );
        }

        return normalizedCategoryId;
    }

    private sealed record ComicHotMeta(
        string CellId,
        string PlanId,
        IReadOnlyList<ComicHotCategory> Categories
    );

    private static DiscoverPage<T> BuildNextPage<T>(
        DiscoverCellChangeState state,
        AppBookmallCellChangeData data,
        List<T> items,
        string filterIds
    )
    {
        string nextCursor = string.Empty;
        if (data.HasMore && data.NextOffset > state.Offset)
        {
            DiscoverCellChangeState nextState = state with
            {
                Offset = data.NextOffset,
                SessionId = !string.IsNullOrWhiteSpace(data.SessionId)
                    ? data.SessionId
                    : state.SessionId,
                FilterIds = filterIds,
            };
            nextCursor = EncodeCursor(nextState);
        }

        return new DiscoverPage<T>
        {
            Items = items,
            Cursor = nextCursor,
            HasMore = data.HasMore && nextCursor.Length > 0,
        };
    }

    private static void ExtractComprehensiveFromChange(
        IReadOnlyList<AppBookmallCellDto> cellData,
        AppBookmallCellViewDto cellView,
        List<ComprehensiveDiscoverItem> items,
        HashSet<string> seen
    )
    {
        foreach (DramaDto dto in cellView.VideoData ?? [])
        {
            AddComprehensiveVideo(dto, items, seen);
        }

        foreach (AppBookmallCellDto cell in cellView.CellData ?? [])
        {
            ExtractComprehensiveCell(cell, items, seen);
        }

        foreach (AppBookmallCellDto cell in cellData ?? [])
        {
            ExtractComprehensiveCell(cell, items, seen);
        }
    }

    private static void ExtractComprehensiveCell(
        AppBookmallCellDto cell,
        List<ComprehensiveDiscoverItem> items,
        HashSet<string> seen
    )
    {
        foreach (DramaDto dto in cell.VideoData ?? [])
        {
            AddComprehensiveVideo(dto, items, seen);
        }

        if (cell.VideoDetail is { } directDetail)
        {
            if (directDetail.VideoList is { Count: > 0 } nestedVideos)
            {
                foreach (DramaDto item in nestedVideos)
                {
                    AddComprehensiveVideo(item, items, seen, directDetail.SeriesPlayCount);
                }
            }
            else if (directDetail.VideoDetailList is { Count: > 0 } nestedDetails)
            {
                foreach (DramaVideoDetailDto item in nestedDetails)
                {
                    Drama drama = DramaMapper.FromVideoDetail(item, "短剧");
                    if (drama.Id.Length > 0 && seen.Add("d:" + drama.Id))
                    {
                        items.Add(drama);
                    }
                }
            }
            else
            {
                Drama drama = DramaMapper.FromVideoDetail(directDetail, "短剧");
                if (drama.Id.Length > 0 && seen.Add("d:" + drama.Id))
                {
                    items.Add(drama);
                }
            }
        }

        foreach (AppBookmallCellDto nested in cell.CellData ?? [])
        {
            ExtractComprehensiveCell(nested, items, seen);
        }
    }

    private static void AddComprehensiveVideo(
        DramaDto dto,
        List<ComprehensiveDiscoverItem> items,
        HashSet<string> seen,
        string? playCountOverride = null
    )
    {
        if (dto.AlbumInfo is not null)
        {
            VideoAlbum? album = MapVideoAlbum(dto);
            if (album is not null && seen.Add("va:" + album.Id))
            {
                items.Add(album);
            }
            return;
        }

        if (dto.ContentType == 1001)
        {
            ShortVideo? video = MapShortVideo(dto, playCountOverride);
            if (video is not null && seen.Add("sv:" + video.Id))
            {
                items.Add(video);
            }
            return;
        }

        Drama drama = DramaMapper.FromDto(dto, "短剧");
        if (drama.Id.Length > 0 && seen.Add("d:" + drama.Id))
        {
            items.Add(drama);
        }
    }

    private static void ExtractDramasFromChange(
        IReadOnlyList<AppBookmallCellDto> cellData,
        AppBookmallCellViewDto cellView,
        List<Drama> items,
        HashSet<string> seen
    )
    {
        foreach (DramaDto dto in cellView.VideoData ?? [])
        {
            AddDrama(dto, items, seen);
        }

        foreach (AppBookmallCellDto cell in cellView.CellData ?? [])
        {
            ExtractDramasFromCell(cell, items, seen);
        }

        foreach (AppBookmallCellDto cell in cellData ?? [])
        {
            ExtractDramasFromCell(cell, items, seen);
        }
    }

    private static void ExtractDramasFromCell(
        AppBookmallCellDto cell,
        List<Drama> items,
        HashSet<string> seen
    )
    {
        if (cell.ShowType is AudioVisualBannerShowType or AudioVisualTitleShowType)
        {
            return;
        }

        foreach (DramaDto dto in cell.VideoData ?? [])
        {
            AddDrama(dto, items, seen);
        }

        if (cell.VideoDetail is { } directDetail)
        {
            if (directDetail.VideoList is { Count: > 0 } nestedVideos)
            {
                foreach (DramaDto item in nestedVideos)
                {
                    AddDrama(item, items, seen);
                }
            }
            else if (directDetail.VideoDetailList is { Count: > 0 } nestedDetails)
            {
                foreach (DramaVideoDetailDto item in nestedDetails)
                {
                    Drama drama = DramaMapper.FromVideoDetail(item, "短剧");
                    if (drama.Id.Length > 0 && seen.Add(drama.Id))
                    {
                        items.Add(drama);
                    }
                }
            }
            else
            {
                Drama drama = DramaMapper.FromVideoDetail(directDetail, "短剧");
                if (drama.Id.Length > 0 && seen.Add(drama.Id))
                {
                    items.Add(drama);
                }
            }
        }

        foreach (AppBookmallCellDto nested in cell.CellData ?? [])
        {
            ExtractDramasFromCell(nested, items, seen);
        }
    }

    private static void AddDrama(DramaDto dto, List<Drama> items, HashSet<string> seen)
    {
        Drama drama = DramaMapper.FromDto(dto, "短剧");
        if (drama.Id.Length > 0 && seen.Add(drama.Id))
        {
            items.Add(drama);
        }
    }

    private static void ExtractCommunityFromChange(
        IReadOnlyList<AppBookmallCellDto> cellData,
        AppBookmallCellViewDto cellView,
        List<CommunityDiscoverItem> items,
        HashSet<string> seen,
        List<string> filterIds
    )
    {
        foreach (AppSearchPostDto post in cellView.PostData ?? [])
        {
            AddCommunityPost(post, items, seen, filterIds);
        }

        foreach (DramaDto dto in cellView.VideoData ?? [])
        {
            AddCommunityShortVideo(dto, items, seen, filterIds);
        }

        foreach (AppBookmallCellDto cell in cellView.CellData ?? [])
        {
            ExtractCommunityCell(cell, items, seen, filterIds);
        }

        foreach (AppBookmallCellDto cell in cellData ?? [])
        {
            ExtractCommunityCell(cell, items, seen, filterIds);
        }
    }

    private static void ExtractCommunityCell(
        AppBookmallCellDto cell,
        List<CommunityDiscoverItem> items,
        HashSet<string> seen,
        List<string> filterIds
    )
    {
        foreach (AppSearchPostDto post in cell.PostData ?? [])
        {
            AddCommunityPost(post, items, seen, filterIds);
        }

        foreach (DramaDto dto in cell.VideoData ?? [])
        {
            AddCommunityShortVideo(dto, items, seen, filterIds);
        }

        if (cell.VideoDetail is { VideoList: { Count: > 0 } nestedVideos } directDetail)
        {
            foreach (DramaDto item in nestedVideos)
            {
                AddCommunityShortVideo(
                    item,
                    items,
                    seen,
                    filterIds,
                    directDetail.SeriesPlayCount,
                    directDetail
                );
            }
        }

        foreach (AppBookmallCellDto nested in cell.CellData ?? [])
        {
            ExtractCommunityCell(nested, items, seen, filterIds);
        }
    }

    private static void AddCommunityPost(
        AppSearchPostDto postDto,
        List<CommunityDiscoverItem> items,
        HashSet<string> seen,
        List<string> filterIds
    )
    {
        Post post = SearchService.MapSearchPost(postDto);
        if (post.Id.Length > 0 && seen.Add("p:" + post.Id))
        {
            items.Add(post);
            filterIds.Add(post.Id);
        }
    }

    private static void AddCommunityShortVideo(
        DramaDto dto,
        List<CommunityDiscoverItem> items,
        HashSet<string> seen,
        List<string> filterIds,
        string? playCountOverride = null,
        DramaVideoDetailDto? parentDetail = null
    )
    {
        if (dto.ContentType != 1001)
        {
            return;
        }

        ShortVideo? video = MapShortVideo(dto, playCountOverride, parentDetail);
        if (video is not null && seen.Add("sv:" + video.Id))
        {
            items.Add(video);
            filterIds.Add(video.Id);
        }
    }

    private static void ExtractAudiobooksFromChange(
        IReadOnlyList<AppBookmallCellDto> cellData,
        AppBookmallCellViewDto cellView,
        List<Audiobook> items,
        HashSet<string> seen
    )
    {
        foreach (AppSearchBookDto book in cellView.BookData ?? [])
        {
            AddAudiobook(book, items, seen);
        }

        foreach (AppBookmallCellDto cell in cellView.CellData ?? [])
        {
            ExtractAudiobooksFromCell(cell, items, seen);
        }

        foreach (AppBookmallCellDto cell in cellData ?? [])
        {
            ExtractAudiobooksFromCell(cell, items, seen);
        }
    }

    private static void ExtractAudiobooksFromCell(
        AppBookmallCellDto cell,
        List<Audiobook> items,
        HashSet<string> seen
    )
    {
        foreach (AppSearchBookDto book in cell.BookData ?? [])
        {
            AddAudiobook(book, items, seen);
        }

        foreach (AppBookmallCellDto nested in cell.CellData ?? [])
        {
            ExtractAudiobooksFromCell(nested, items, seen);
        }
    }

    private static void AddAudiobook(
        AppSearchBookDto book,
        List<Audiobook> items,
        HashSet<string> seen
    )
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
            new Audiobook
            {
                Id = book.BookId,
                Title = book.BookName,
                Author = new User { Name = book.Author },
                Description = book.Abstract,
                Category = book.Category,
                Status = status,
                StatusText = statusText,
                CoverUrl = ValueNormalizer.First(
                    book.AudioThumbUrlHd,
                    book.AudioThumbUri,
                    book.CoverUrl,
                    string.Empty
                ),
                ActiveListenerCount = book.ListenCount > 0 ? book.ListenCount : book.ReadCount,
                Score = ValueNormalizer.Score(book.Score),
                ChapterCount = book.SerialCount,
                Tags = CollectBookTags(book),
            }
        );
    }

    private static void ExtractNovelsFromChange(
        IReadOnlyList<AppBookmallCellDto> cellData,
        AppBookmallCellViewDto cellView,
        List<Novel> items,
        HashSet<string> seen
    )
    {
        foreach (AppSearchBookDto book in cellView.BookData ?? [])
        {
            AddNovel(book, items, seen);
        }

        foreach (AppBookmallCellDto cell in cellView.CellData ?? [])
        {
            ExtractNovelsFromCell(cell, items, seen);
        }

        foreach (AppBookmallCellDto cell in cellData ?? [])
        {
            ExtractNovelsFromCell(cell, items, seen);
        }
    }

    private static void ExtractNovelsFromCell(
        AppBookmallCellDto cell,
        List<Novel> items,
        HashSet<string> seen
    )
    {
        foreach (AppSearchBookDto book in cell.BookData ?? [])
        {
            AddNovel(book, items, seen);
        }

        foreach (AppBookmallCellDto nested in cell.CellData ?? [])
        {
            ExtractNovelsFromCell(nested, items, seen);
        }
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
                Tags = CollectBookTags(book),
            }
        );
    }

    private static void ExtractComicsFromPictureData(
        IReadOnlyList<AppBookmallPictureData> pictureData,
        int targetCategoryId,
        List<Comic> items,
        HashSet<string> seen,
        bool allowFallbackToOtherGroups = true
    )
    {
        IEnumerable<AppBookmallPictureData> matched = pictureData.Where(p =>
            targetCategoryId == 0 || p.CategoryId == targetCategoryId
        );
        foreach (AppBookmallPictureData group in matched)
        {
            foreach (AppSearchBookDto book in group.BookList)
            {
                AddComic(book, items, seen);
            }
        }

        if (allowFallbackToOtherGroups && items.Count == 0 && targetCategoryId != 0)
        {
            foreach (AppBookmallPictureData group in pictureData)
            {
                foreach (AppSearchBookDto book in group.BookList)
                {
                    AddComic(book, items, seen);
                }
            }
        }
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
                Tags = CollectBookTags(book),
            }
        );
    }

    private static VideoAlbum? MapVideoAlbum(DramaDto dto)
    {
        if (dto.AlbumInfo is null)
        {
            return null;
        }

        string albumId = dto.AlbumInfo.EffectiveAlbumId;
        if (albumId.Length == 0)
        {
            return null;
        }

        long playCount = Math.Max(ValueNormalizer.Heat(dto.PlayCount), dto.AlbumInfo.PlayCount);
        long heat = ValueNormalizer.Heat(
            ValueNormalizer.First(dto.AlbumInfo.HotScoreText, dto.RecText)
        );
        string remark = ValueNormalizer.First(
            dto.AlbumInfo.SubTitles.Count > 0 ? dto.AlbumInfo.SubTitles[0] : null,
            string.Empty
        );
        long createdAt = long.TryParse(
            dto.AlbumInfo.CreateTime,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out long parsedCreatedAt
        )
            ? parsedCreatedAt
            : 0;
        return new VideoAlbum
        {
            Id = albumId,
            Title = ValueNormalizer.First(dto.AlbumInfo.Title, dto.Title),
            Description = ValueNormalizer.First(dto.AlbumInfo.Intro, dto.Intro),
            CoverUrl = ValueNormalizer.First(dto.AlbumInfo.Cover, dto.SeriesCover),
            VideoCount = Math.Max(0, dto.AlbumInfo.EpisodeCount),
            PlayCount = Math.Max(0, playCount),
            Heat = Math.Max(0, heat),
            LikeCount = Math.Max(dto.DiggCount, dto.AlbumInfo.DiggCount),
            FavoriteCount = Math.Max(0, dto.AlbumInfo.FollowedCount),
            Status = DramaMapper.ReleaseStatusFromValue(dto.AlbumInfo.SeriesStatus, remark),
            Remark = remark,
            CreatedAtUnixSeconds = Math.Max(0, createdAt),
            IsAiGenerated =
                dto.AiUsageType > 0
                || !string.IsNullOrWhiteSpace(dto.AiLogoImageUrl)
                || dto.AlbumInfo.AiUsageType > 0
                || !string.IsNullOrWhiteSpace(dto.AlbumInfo.AiLogoImageUrl),
            Author = MapCreatorUser(dto.AlbumInfo.UgcUserInfo),
        };
    }

    private static ShortVideo? MapShortVideo(
        DramaDto dto,
        string? playCountOverride,
        DramaVideoDetailDto? parentDetail = null
    )
    {
        string vid = ValueNormalizer.First(dto.SeriesId, dto.SeriesIdNumber, dto.VideoId);
        if (!ValueNormalizer.IsNumericId(vid))
        {
            return null;
        }

        long playCount = ValueNormalizer.Heat(
            ValueNormalizer.First(dto.SeriesPlayCount, dto.PlayCount, playCountOverride)
        );
        long createdAt = long.TryParse(
            dto.CreateTime,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out long parsedCreatedAt
        )
            ? parsedCreatedAt
            : 0;
        User author = MapCreatorUser(dto.UgcUserInfo);
        if (author.Id.Length == 0 && author.Name.Length == 0)
        {
            author = MapCreatorUser(parentDetail?.UgcUserInfo);
        }

        long favoriteCount =
            dto.FollowedCount > 0 ? dto.FollowedCount : parentDetail?.FollowedCount ?? 0;
        return new ShortVideo
        {
            Id = vid,
            Title = ValueNormalizer.First(dto.SeriesTitle, dto.Title, dto.SeriesName),
            Description = ValueNormalizer.First(dto.SeriesIntro, dto.VideoDescription, dto.Intro),
            CoverUrl = DramaMapper.ResolveCover(dto),
            Duration = TimeSpan.FromSeconds(Math.Max(0, dto.DurationSeconds)),
            Author = author,
            CreatedAtUnixSeconds = Math.Max(0, createdAt),
            LikeCount = Math.Max(dto.DiggCount, dto.DiggedCount),
            FavoriteCount = Math.Max(0, favoriteCount),
            PlayCount = Math.Max(0, playCount),
            IsLiked = dto.HasDigg,
            IsFavorited = dto.Followed,
            IsAiGenerated =
                dto.AiUsageType > 0
                || !string.IsNullOrWhiteSpace(dto.AiLogoImageUrl)
                || (parentDetail?.AiUsageType ?? 0) > 0
                || !string.IsNullOrWhiteSpace(parentDetail?.AiLogoImageUrl),
        };
    }

    private static List<string> CollectBookTags(AppSearchBookDto book)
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

    private static User MapCreatorUser(DramaCreatorUserDto? ugcUser)
    {
        if (ugcUser is null)
        {
            return new User();
        }

        string userId = ValueNormalizer.First(ugcUser.UserId, ugcUser.BaseInfo?.UserId);
        if (!ValueNormalizer.IsNumericId(userId))
        {
            userId = string.Empty;
        }

        return new User
        {
            Id = userId,
            Name = ugcUser.BaseInfo?.Name ?? string.Empty,
            Description = ugcUser.BaseInfo?.Description ?? string.Empty,
            AvatarUrl = ugcUser.BaseInfo?.AvatarUrl ?? string.Empty,
        };
    }

    private static DiscoverCellChangeState? FindDefaultContinuation(
        AppBookmallTabItemDto tab,
        int expectedTabType,
        string selectedItems,
        int limit,
        bool includeCategoryZero = false
    )
    {
        if (string.IsNullOrWhiteSpace(tab.SessionId))
        {
            return null;
        }

        DiscoverCellChangeState? fallback = null;
        foreach (AppBookmallCellDto cell in tab.CellData ?? [])
        {
            DiscoverCellChangeState? state = CreateCellState(
                tab,
                cell,
                expectedTabType,
                selectedItems,
                limit,
                includeCategoryZero,
                offsetOverride: cell.NextOffset > 0 ? cell.NextOffset : 0
            );
            if (state is null)
            {
                continue;
            }

            if ((cell.CellData?.Count ?? 0) > 0)
            {
                return state;
            }

            fallback ??= state;
        }

        return fallback;
    }

    private static DiscoverCellChangeState? CreateCellState(
        AppBookmallTabItemDto tab,
        AppBookmallCellDto cell,
        int expectedTabType,
        string selectedItems,
        int limit,
        bool includeCategoryZero,
        int offsetOverride
    )
    {
        string id = ResolveCellId(cell);
        if (string.IsNullOrWhiteSpace(id) || cell.ShowType == 0)
        {
            return null;
        }

        string effectiveTabType =
            tab.TabType != 0
                ? tab.TabType.ToString(CultureInfo.InvariantCulture)
                : expectedTabType.ToString(CultureInfo.InvariantCulture);
        return new DiscoverCellChangeState
        {
            CellId = id,
            SessionId = tab.SessionId,
            ShowType = cell.ShowType.ToString(CultureInfo.InvariantCulture),
            TabType = effectiveTabType,
            ClientTemplate = tab.ClientTemplate,
            SelectedItems = selectedItems,
            Offset = Math.Max(0, offsetOverride),
            Limit = limit,
            CategoryId = includeCategoryZero ? "0" : string.Empty,
        };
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

    private static string ResolveSelectedItems(DramaType? subType) =>
        subType switch
        {
            null => "all",
            DramaType.LiveDrama => "playlet",
            DramaType.MotionComic => "motion_comic",
            DramaType.AiDrama => "ai_playlet",
            _ => "all",
        };

    private static List<string> SplitFilterIds(string raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? []
            :
            [
                .. raw.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                ),
            ];

    private static string AppendFilterIds(List<string> ids)
    {
        if (ids.Count == 0)
        {
            return string.Empty;
        }

        int skip = Math.Max(0, ids.Count - MaxCommunityFilterIds);
        return string.Join(',', ids.Skip(skip));
    }

    private static string EncodeCursor(DiscoverCellChangeState state)
    {
        string raw = string.Join(
            '|',
            state.CellId,
            state.Offset.ToString(CultureInfo.InvariantCulture),
            state.TabType,
            state.ShowType,
            state.ClientTemplate,
            state.SessionId,
            state.SelectedItems,
            state.Limit.ToString(CultureInfo.InvariantCulture),
            state.CategoryId,
            state.PlanId,
            state.UseV1Endpoint ? "1" : "0",
            state.FilterIds
        );
        return Convert
            .ToBase64String(Encoding.UTF8.GetBytes(raw))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static DiscoverCellChangeState DecodeCursor(string cursor)
    {
        try
        {
            string padded = cursor.Replace('-', '+').Replace('_', '/');
            padded = (padded.Length % 4) switch
            {
                2 => padded + "==",
                3 => padded + "=",
                _ => padded,
            };
            string raw = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
            string[] parts = raw.Split('|');
            return new DiscoverCellChangeState
            {
                CellId = parts[0],
                Offset = int.Parse(parts[1], CultureInfo.InvariantCulture),
                TabType = parts.Length > 2 ? parts[2] : string.Empty,
                ShowType = parts.Length > 3 ? parts[3] : string.Empty,
                ClientTemplate = parts.Length > 4 ? parts[4] : string.Empty,
                SessionId = parts.Length > 5 ? parts[5] : string.Empty,
                SelectedItems = parts.Length > 6 ? parts[6] : string.Empty,
                Limit =
                    parts.Length > 7
                    && int.TryParse(
                        parts[7],
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out int limit
                    )
                        ? limit
                        : 20,
                CategoryId = parts.Length > 8 ? parts[8] : string.Empty,
                PlanId = parts.Length > 9 ? parts[9] : string.Empty,
                UseV1Endpoint = parts.Length > 10 && parts[10] == "1",
                FilterIds = parts.Length > 11 ? parts[11] : string.Empty,
            };
        }
        catch (Exception exception)
        {
            throw new ArgumentException("分页游标无效。", nameof(cursor), exception);
        }
    }

    private sealed record DramaTabFilterMeta(
        string CellId,
        string PlanId,
        IReadOnlyList<ShortDramaFilterGroup> Filters
    );

    private sealed record DiscoverCellChangeState
    {
        public string CellId { get; init; } = string.Empty;
        public string SessionId { get; init; } = string.Empty;
        public string ClientTemplate { get; init; } = string.Empty;
        public string ShowType { get; init; } = string.Empty;
        public string TabType { get; init; } = string.Empty;
        public string SelectedItems { get; init; } = string.Empty;
        public int Offset { get; init; }
        public int Limit { get; init; } = 20;
        public string CategoryId { get; init; } = string.Empty;
        public string PlanId { get; init; } = string.Empty;
        public bool UseV1Endpoint { get; init; }
        public string FilterIds { get; init; } = string.Empty;
    }
}
