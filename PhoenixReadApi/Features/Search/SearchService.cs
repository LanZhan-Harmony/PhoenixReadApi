using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Circle;
using PhoenixReadApi.Internal.Contracts.App.Search;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Contracts.Web.Search;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Search;

using Audiobook = PhoenixReadApi.Audiobook;
using Drama = PhoenixReadApi.Drama;
using Post = PhoenixReadApi.Post;
using ShortVideo = PhoenixReadApi.ShortVideo;
using User = PhoenixReadApi.User;
using VideoAlbum = PhoenixReadApi.VideoAlbum;

/// <summary>负责搜索、联想、季数补齐和推荐分页。</summary>
internal sealed partial class SearchService : PhoenixFeatureService
{
    // SearchAsync only needs a small name lookup to supplement the web result.

    private const int SearchNameLookupCount = 50;

    private const int MaxSuggestionLimit = 20;

    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan SuggestionCacheLifetime = TimeSpan.FromMinutes(2);

    private readonly Lock _stateLock = new();

    private readonly Dictionary<string, CachedValue<SearchPage<Drama>>> _searchCache =
    [
        with(StringComparer.Ordinal),
    ];

    private readonly Dictionary<string, CachedValue<List<SearchSuggestion>>> _suggestionCache =
    [
        with(StringComparer.Ordinal),
    ];

    private readonly ConcurrentDictionary<string, Lazy<Task<SearchPage<Drama>>>> _searchPending =
        new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<
        string,
        Lazy<Task<IReadOnlyList<SearchSuggestion>>>
    > _suggestionPending = new(StringComparer.Ordinal);

    internal SearchService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<SearchPage<ComprehensiveSearchItem>> SearchComprehensiveAsync(
        string keyword,
        int offset,
        int count,
        ComprehensiveSearchFilter filter,
        string? searchId,
        string? passback,
        CancellationToken cancellationToken
    )
    {
        string? selectedItems = FormatSelectedItems(filter);
        ParsedSearchTabData parsed = await FetchSearchTabCoreAsync(
                keyword,
                offset,
                count,
                "11",
                searchId,
                passback,
                cancellationToken,
                selectedItems
            )
            .ConfigureAwait(false);
        return BuildSearchPage(parsed.Comprehensive, parsed);
    }

    internal async Task<SearchPage<Drama>> SearchDramasAsync(
        string keyword,
        int offset,
        int count,
        DramaSearchFilter filter,
        string? searchId,
        string? passback,
        CancellationToken cancellationToken
    )
    {
        string? selectedItems = FormatSelectedItems(filter);
        string query = NormalizeKeyword(keyword);
        int normalizedOffset = Math.Max(0, offset);
        int normalizedCount = Math.Clamp(count, 1, 50);

        if (
            filter == DramaSearchFilter.All
            && normalizedOffset == 0
            && normalizedCount == 20
            && string.IsNullOrWhiteSpace(searchId)
            && string.IsNullOrWhiteSpace(passback)
        )
        {
            if (
                TryGetCache(_searchCache, query, out SearchPage<Drama>? cached)
                && cached is not null
            )
            {
                return cached;
            }

            Task<SearchPage<Drama>> shared = GetOrStartSharedTask(
                _searchPending,
                query,
                () => SearchDramasCoreAsync(query),
                cancellationToken
            );

            return await AwaitSearchAsync(query, shared, cancellationToken).ConfigureAwait(false);
        }

        ParsedSearchTabData? parsed = null;
        Exception? appError = null;
        try
        {
            parsed = await FetchSearchTabCoreAsync(
                    query,
                    normalizedOffset,
                    normalizedCount,
                    "29",
                    searchId,
                    passback,
                    cancellationToken,
                    selectedItems
                )
                .ConfigureAwait(false);
        }
        catch (Exception exception)
            when (_options.EnableWebFallback
                && filter == DramaSearchFilter.All
                && IsRecoverable(exception)
            )
        {
            appError = exception;
        }

        if (
            _options.EnableWebFallback
            && filter == DramaSearchFilter.All
            && (parsed is null || parsed.Dramas.Count == 0)
        )
        {
            try
            {
                int pageNumber = normalizedOffset / Math.Max(1, normalizedCount) + 1;
                SearchPage<Drama> webResult = await FetchWebSearchPagedAsync(
                        query,
                        pageNumber,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
                if (webResult.Items.Count > 0 || appError is not null)
                {
                    return webResult;
                }
            }
            catch (Exception webException) when (IsRecoverable(webException))
            {
                if (appError is not null)
                {
                    throw new PhoenixReadApiFallbackException(
                        $"App 搜索失败：{PublicError(appError)}；网页搜索失败：{PublicError(webException)}",
                        "search",
                        webException
                    );
                }
            }
        }

        return BuildSearchPage(parsed!.Dramas, parsed);
    }

    internal async Task<SearchPage<VideoSearchItem>> SearchVideosAsync(
        string keyword,
        int offset,
        int count,
        string? searchId,
        string? passback,
        CancellationToken cancellationToken
    )
    {
        ParsedSearchTabData parsed = await FetchSearchTabCoreAsync(
                keyword,
                offset,
                count,
                "30",
                searchId,
                passback,
                cancellationToken
            )
            .ConfigureAwait(false);
        return BuildSearchPage(parsed.Videos, parsed);
    }

    internal async Task<SearchPage<Post>> SearchPostsAsync(
        string keyword,
        int offset,
        int count,
        string? searchId,
        string? passback,
        CancellationToken cancellationToken
    )
    {
        ParsedSearchTabData parsed = await FetchSearchTabCoreAsync(
                keyword,
                offset,
                count,
                "31",
                searchId,
                passback,
                cancellationToken
            )
            .ConfigureAwait(false);
        return BuildSearchPage(parsed.Discussions, parsed);
    }

    internal async Task<SearchPage<BookSearchItem>> SearchBooksAsync(
        string keyword,
        int offset,
        int count,
        string? searchId,
        string? passback,
        CancellationToken cancellationToken
    )
    {
        ParsedSearchTabData parsed = await FetchSearchTabCoreAsync(
                keyword,
                offset,
                count,
                "1",
                searchId,
                passback,
                cancellationToken
            )
            .ConfigureAwait(false);
        return BuildSearchPage(parsed.Books, parsed);
    }

    internal async Task<SearchPage<User>> SearchUsersAsync(
        string keyword,
        int offset,
        int count,
        string? searchId,
        string? passback,
        CancellationToken cancellationToken
    )
    {
        ParsedSearchTabData parsed = await FetchSearchTabCoreAsync(
                keyword,
                offset,
                count,
                "27",
                searchId,
                passback,
                cancellationToken
            )
            .ConfigureAwait(false);
        return BuildSearchPage(parsed.Users, parsed);
    }

    internal async Task<SearchPage<Audiobook>> SearchAudiobooksAsync(
        string keyword,
        int offset,
        int count,
        string? searchId,
        string? passback,
        CancellationToken cancellationToken
    )
    {
        ParsedSearchTabData parsed = await FetchSearchTabCoreAsync(
                keyword,
                offset,
                count,
                "2",
                searchId,
                passback,
                cancellationToken
            )
            .ConfigureAwait(false);
        return BuildSearchPage(parsed.Audiobooks, parsed);
    }

    private async Task<SearchPage<Drama>> AwaitSearchAsync(
        string query,
        Task<SearchPage<Drama>> sharedTask,
        CancellationToken cancellationToken
    )
    {
        SearchPage<Drama> result = await sharedTask
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        if (result.Warning.Length == 0)
        {
            lock (_stateLock)
            {
                _searchCache[query] = new CachedValue<SearchPage<Drama>>(
                    result,
                    DateTimeOffset.UtcNow.Add(CacheLifetime)
                );
            }
        }

        return result;
    }

    internal Task<IReadOnlyList<SearchSuggestion>> GetSuggestionsAsync(
        string keyword,
        int maxResults,
        CancellationToken cancellationToken
    )
    {
        string query = NormalizeKeyword(keyword);

        if (maxResults <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxResults), "搜索建议数量必须大于 0。");
        }

        int limit = Math.Min(maxResults, MaxSuggestionLimit);
        string cacheKey = SuggestionCacheKey(query, limit);

        if (
            TryGetCache(_suggestionCache, cacheKey, out List<SearchSuggestion>? cached)
            && cached is not null
        )
        {
            return Task.FromResult<IReadOnlyList<SearchSuggestion>>(cached);
        }

        Task<IReadOnlyList<SearchSuggestion>> shared = GetOrStartSharedTask(
            _suggestionPending,
            cacheKey,
            () => LoadSuggestionsAsync(query, limit),
            cancellationToken
        );

        return AwaitSuggestionsAsync(cacheKey, shared, cancellationToken);
    }

    private async Task<IReadOnlyList<SearchSuggestion>> AwaitSuggestionsAsync(
        string query,
        Task<IReadOnlyList<SearchSuggestion>> sharedTask,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<SearchSuggestion> result = await sharedTask
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        lock (_stateLock)
        {
            _suggestionCache[query] = new CachedValue<List<SearchSuggestion>>(
                [.. result],
                DateTimeOffset.UtcNow.Add(SuggestionCacheLifetime)
            );
        }

        return result;
    }

    internal async Task<IReadOnlyList<string>> GetSearchCuesAsync(
        CancellationToken cancellationToken
    )
    {
        KeyValuePair<string, string>[] query =
        [
            new("cue_type", "1"),
            new("limit", "20"),
            new("search_source", "1"),
            new("tab_name", "feed"),
            new("user_is_login", UserIsLogin),
        ];

        AppSearchCueResponse response = await _appTransport
            .GetRootAsync<AppSearchCueResponse>(
                "/reading/bookapi/search/cue/v1/",
                query,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<string> result = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];

        foreach (AppSearchCueItemDto item in response.DataV1)
        {
            string text = item.Text.Trim();

            if (text.Length > 0 && seen.Add(text))
            {
                result.Add(text);
            }
        }

        if (result.Count == 0 && !string.IsNullOrWhiteSpace(response.Data.Text))
        {
            result.Add(response.Data.Text.Trim());
        }

        return result;
    }

    internal async Task<HotSearch> GetHotSearchAsync(CancellationToken cancellationToken)
    {
        KeyValuePair<string, string>[] query =
        [
            new("user_is_login", UserIsLogin),
            new("bookstore_tab", "16"),
            new("bookstore_tab_type", "16"),
            new("scene", "10"),
            new("limit", "0"),
            new("tab_name", "feed"),
            new("from", "search_input_page"),
            new("query_history_removed", "false"),
            new("offset", "0"),
            new("search_middle_page_version", "4"),
            new("search_source", "1"),
            new("new_search_middle_page", "true"),
            new("hot_word_exchange", "false"),
        ];

        AppResponse<IReadOnlyList<AppHotSearchPlanCellDto>> response = await _appTransport
            .GetAsync<IReadOnlyList<AppHotSearchPlanCellDto>>(
                "/reading/bookapi/plan/v1/",
                query,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<HotSearchItem> guesses = [];
        List<HotSearchBoard> boards = [];
        IReadOnlyList<AppHotSearchPlanCellDto> cells = response.Data ?? [];

        foreach (AppHotSearchPlanCellDto planCell in cells)
        {
            if (string.IsNullOrWhiteSpace(planCell.LynxData))
            {
                continue;
            }

            List<AppHotSearchLynxCellDto>? lynxCells = null;

            try
            {
                lynxCells = JsonAotSerializer.Deserialize<List<AppHotSearchLynxCellDto>>(
                    planCell.LynxData
                );
            }
            catch (JsonException)
            {
                continue;
            }

            if (lynxCells is null)
            {
                continue;
            }

            foreach (AppHotSearchLynxCellDto cell in lynxCells)
            {
                if (cell.CellName == "猜你想搜" || cell.ShowType == 483)
                {
                    foreach (AppHotSearchVideoDto video in cell.VideoData ?? [])
                    {
                        guesses.Add(
                            new HotSearchItem
                            {
                                Id = video.SeriesId ?? string.Empty,
                                Title = video.Title ?? string.Empty,
                                CoverUrl = video.Cover ?? string.Empty,
                                EpisodeCount = video.EpisodeCount,
                                CardTips = video.CardTips ?? string.Empty,
                                Heat = video.RecText ?? string.Empty,
                                Tag = video.TagInfo?.Text ?? string.Empty,
                            }
                        );
                    }
                }
                else if (cell.CellData.Count > 0)
                {
                    foreach (AppHotSearchLynxCellDto boardCell in cell.CellData)
                    {
                        string boardTitle = !string.IsNullOrWhiteSpace(boardCell.CellName)
                            ? boardCell.CellName
                            : boardCell.ShowType switch
                            {
                                388 => "短剧热搜榜",
                                591 => "漫剧热搜榜",
                                619 => "热点话题榜",
                                _ => "热搜榜",
                            };

                        List<HotSearchItem> boardItems = [];

                        foreach (AppHotSearchVideoDto video in boardCell.VideoData ?? [])
                        {
                            boardItems.Add(
                                new HotSearchItem
                                {
                                    Id = video.SeriesId ?? string.Empty,
                                    Title = video.Title ?? string.Empty,
                                    CoverUrl = video.Cover ?? string.Empty,
                                    EpisodeCount = video.EpisodeCount,
                                    CardTips = video.CardTips ?? string.Empty,
                                    Heat = video.RecText ?? string.Empty,
                                    Tag = video.TagInfo?.Text ?? string.Empty,
                                }
                            );
                        }

                        foreach (AppHotSearchTopicDto topic in boardCell.VideoTopics ?? [])
                        {
                            string heatInfo =
                                topic.SecondaryInfoList is { Count: > 0 } sec && sec[0] is not null
                                    ? sec[0].Content ?? string.Empty
                                    : string.Empty;

                            boardItems.Add(
                                new HotSearchItem
                                {
                                    Id = topic.TopicId ?? string.Empty,
                                    Title = topic.Title ?? string.Empty,
                                    Url = topic.Url ?? string.Empty,
                                    Heat = heatInfo,
                                }
                            );
                        }

                        if (boardItems.Count > 0)
                        {
                            boards.Add(
                                new HotSearchBoard { Title = boardTitle, Items = boardItems }
                            );
                        }
                    }
                }
            }
        }

        return new HotSearch { Guesses = guesses, Boards = boards };
    }

    private async Task<SearchPage<Drama>> SearchDramasCoreAsync(string keyword)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(40));

        CancellationToken cancellationToken = timeout.Token;

        using CancellationTokenSource pageTimeout = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken
        );
        pageTimeout.CancelAfter(TimeSpan.FromSeconds(12));

        Task<List<Drama>> namesTask = FetchSearchNamesAsync(keyword, cancellationToken);
        Task<SearchPage<Drama>> pageTask = FetchSearchDramaPageAsync(keyword, pageTimeout.Token);

        List<Drama> names = [];
        Exception? namesError = null;
        try
        {
            names = await namesTask.ConfigureAwait(false);
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            namesError = exception;
        }

        SearchPage<Drama> page = new();
        Exception? pageError = null;
        try
        {
            page = await pageTask.ConfigureAwait(false);
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            pageError = exception;
        }

        if (cancellationToken.IsCancellationRequested && names.Count == 0 && page.Items.Count == 0)
        {
            throw new TimeoutException("搜索已到时限。");
        }

        if (pageError is not null && namesError is not null)
        {
            throw new PhoenixReadApiFallbackException(
                $"App 搜索失败：{PublicError(pageError)}；搜索建议失败：{PublicError(namesError)}",
                "search",
                pageError
            );
        }

        if (pageError is not null && names.Count == 0)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pageError).Throw();
        }

        List<Drama> merged = MergeDramas([.. page.Items], names);
        bool limited = page.IsLimited || pageError is not null || namesError is not null;
        string warning = string.Empty;

        if (pageError is not null)
        {
            warning = "红果综合搜索暂不可用，已保留名称匹配结果，可重试";
        }
        else if (namesError is not null)
        {
            warning = "红果名称检索暂不可用，结果可能缺少部分剧集，可重试";
        }

        if (
            _options.CompleteSearchSeasons
            && merged.Count > 0
            && !cancellationToken.IsCancellationRequested
        )
        {
            bool seasonLimited = await CompleteSearchSeasonsAsync(
                    keyword,
                    merged,
                    cancellationToken
                )
                .ConfigureAwait(false);

            if (seasonLimited)
            {
                warning =
                    warning.Length == 0
                        ? "部分季数暂未补齐，已保留当前结果，可重试"
                        : warning + "；部分季数暂未补齐，已保留当前结果，可重试";

                limited = true;
            }
        }

        SortSearchDramas(merged, keyword);

        return new SearchPage<Drama>
        {
            Items = merged,
            Total = Math.Max(page.Total, merged.Count),
            NextOffset =
                page.NextOffset > 0 ? page.NextOffset
                : page.HasMore ? 20
                : 0,
            HasMore = page.HasMore,
            SearchId = page.SearchId,
            Passback = page.Passback,
            IsLimited = limited,
            Warning = warning,
        };
    }

    private async Task<List<Drama>> FetchSearchNamesAsync(
        string keyword,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<WebSuggestionDto> records = await FetchSuggestionRecordsAsync(
                keyword,
                SearchNameLookupCount,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<Drama> output = [];

        foreach (WebSuggestionDto record in records)
        {
            if (!string.Equals(record.WordType, "short_play_name", StringComparison.Ordinal))
            {
                continue;
            }

            DramaDto data = record.VideoData;

            if (
                data is null
                || !ValueNormalizer.IsNumericId(
                    ValueNormalizer.First(data.SeriesId, data.SeriesIdNumber)
                )
            )
            {
                continue;
            }

            Drama drama = DramaMapper.FromDto(data, "短剧");

            if (drama.Title == drama.Id && !string.IsNullOrWhiteSpace(record.Name))
            {
                string title = record.Name.Trim();

                drama = new Drama
                {
                    Id = drama.Id,
                    Title = title,
                    Description = drama.Description,
                    CoverUrl = drama.CoverUrl,
                    Category = drama.Category,
                    Remark = drama.Remark,
                    Score = drama.Score,
                    Heat = drama.Heat,
                    OnlineDate = drama.OnlineDate,
                    CreatedAtUnixSeconds = drama.CreatedAtUnixSeconds,
                    EpisodeCount = drama.EpisodeCount,
                    Status = drama.Status,
                    Tags = drama.Tags,
                    IsAiGenerated = drama.IsAiGenerated,
                };
            }

            if (drama.Id.Length > 0 && drama.Title != drama.Id)
            {
                output.Add(drama);
            }
        }

        return MergeDramas([], output);
    }

    private async Task<SearchPage<Drama>> FetchSearchDramaPageAsync(
        string keyword,
        CancellationToken cancellationToken
    )
    {
        Exception? appError = null;
        try
        {
            ParsedSearchTabData parsed = await FetchSearchTabCoreAsync(
                    keyword,
                    offset: 0,
                    count: 20,
                    tabType: "29",
                    searchId: null,
                    passback: null,
                    cancellationToken
                )
                .ConfigureAwait(false);

            if (parsed.Dramas.Count > 0 || !_options.EnableWebFallback)
            {
                return BuildSearchPage(parsed.Dramas, parsed);
            }
        }
        catch (Exception exception) when (_options.EnableWebFallback && IsRecoverable(exception))
        {
            appError = exception;
        }

        if (!_options.EnableWebFallback)
        {
            return new SearchPage<Drama>();
        }

        try
        {
            return await FetchWebSearchPagedAsync(keyword, 1, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception webException) when (appError is not null && IsRecoverable(webException))
        {
            throw new PhoenixReadApiFallbackException(
                $"App 搜索失败：{PublicError(appError)}；网页搜索失败：{PublicError(webException)}",
                "search",
                webException
            );
        }
    }

    private async Task<SearchPage<Drama>> FetchWebSearchPagedAsync(
        string keyword,
        int pageNumber,
        CancellationToken cancellationToken
    )
    {
        Uri uri = new(
            _options.WebBaseUri,
            $"api/search/result?aid=8662&query={Uri.EscapeDataString(keyword)}&page={pageNumber}"
        );

        string body = await GetTextAsync(uri, _options.WebBaseUri, "search", cancellationToken)
            .ConfigureAwait(false);

        WebSearchPageDto? page;

        try
        {
            page = JsonAotSerializer.Deserialize<WebSearchPageDto>(body);
        }
        catch (JsonException exception)
        {
            throw new PhoenixReadApiResponseException(
                "红果搜索未返回有效结果。",
                "search",
                exception
            );
        }

        if (page is null || page.Items.Count == 0)
        {
            throw new PhoenixReadApiResponseException("红果搜索未返回有效结果。", "search");
        }

        List<Drama> output = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];

        foreach (WebSearchRecordDto row in page.Items)
        {
            if (row.VideoData is not null)
            {
                Drama drama = DramaMapper.FromDto(row.VideoData, "短剧");

                if (drama.Id.Length > 0 && seen.Add(drama.Id))
                {
                    output.Add(drama);
                }
            }
        }

        if (page.Items.Count > 0 && output.Count == 0)
        {
            throw new PhoenixReadApiResponseException("搜索结果中没有可识别的剧集。", "search");
        }

        return new SearchPage<Drama>
        {
            Items = output,
            Total = Math.Max(page.TotalCount, output.Count),
            NextOffset = page.HasMore ? pageNumber * 20 : 0,
            HasMore = page.HasMore,
            IsLimited = page.HasMore,
        };
    }

    private async Task<ParsedSearchTabData> FetchSearchTabCoreAsync(
        string keyword,
        int offset,
        int count,
        string tabType,
        string? searchId,
        string? passback,
        CancellationToken cancellationToken,
        string? selectedItems = null
    )
    {
        keyword = NormalizeKeyword(keyword);
        offset = Math.Max(0, offset);
        count = Math.Clamp(count, 1, 50);

        List<KeyValuePair<string, string>> query =
        [
            new("query", keyword),
            new("offset", offset.ToString(CultureInfo.InvariantCulture)),
            new("count", count.ToString(CultureInfo.InvariantCulture)),
            new("tab_type", tabType),
            new("use_correct", "true"),
            new("bookshelf_search_plan", "4"),
            new("search_source", "1"),
            new("tab_name", "feed"),
            new("bookstore_tab", "16"),
            new("user_is_login", UserIsLogin),
        ];

        if (!string.IsNullOrWhiteSpace(selectedItems))
        {
            query.Add(new("selected_items", selectedItems));
        }

        if (!string.IsNullOrWhiteSpace(searchId))
        {
            query.Add(new("search_id", searchId));
        }

        if (!string.IsNullOrWhiteSpace(passback))
        {
            query.Add(new("passback", passback));
        }
        else if (offset > 0)
        {
            query.Add(new("passback", offset.ToString(CultureInfo.InvariantCulture)));
        }

        AppSearchTabResponse? tabResponse = await _appTransport
            .GetSearchTabAsync("/reading/bookapi/search/tab/v/", query, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<AppSearchTabItem> allTabs = (
            (tabResponse?.SearchTabs?.Count ?? 0) > 0
                ? tabResponse!.SearchTabs
                : tabResponse?.Data?.SearchTabs
        ) ?? [];

        AppSearchTabItem? tab = allTabs.FirstOrDefault(t => t.TabType == tabType)
            ?? allTabs.FirstOrDefault(static t =>
                string.IsNullOrEmpty(t.TabType) && t.Data is { Count: > 0 }
            );

        ParsedSearchTabData parsed = ParseSearchTabCells(tab?.Data ?? [], tabType);
        parsed.Offset = offset;
        parsed.NextOffset = tab?.NextOffset ?? 0;
        parsed.HasMore = tab?.HasMore ?? false;
        parsed.SearchId = tab?.SearchId ?? string.Empty;
        parsed.Passback = tab?.Passback ?? string.Empty;
        return parsed;
    }

    private static SearchPage<T> BuildSearchPage<T>(List<T> items, ParsedSearchTabData parsed)
    {
        int nextOffset =
            parsed.NextOffset > 0
                ? parsed.NextOffset
                : (items.Count > 0 ? parsed.Offset + items.Count : 0);

        return new SearchPage<T>
        {
            Items = items,
            Total = items.Count,
            NextOffset = nextOffset,
            HasMore = parsed.HasMore,
            SearchId = parsed.SearchId,
            Passback = parsed.Passback,
            IsLimited = false,
            Warning = string.Empty,
        };
    }

    private async Task<IReadOnlyList<SearchSuggestion>> LoadSuggestionsAsync(
        string query,
        int maxResults
    )
    {
        IReadOnlyList<WebSuggestionDto> records = await FetchSuggestionRecordsAsync(
                query,
                maxResults,
                CancellationToken.None
            )
            .ConfigureAwait(false);

        List<SearchSuggestion> output = [with(maxResults)];
        HashSet<string> seen = [with(StringComparer.OrdinalIgnoreCase)];

        foreach (WebSuggestionDto record in records)
        {
            string name = record.Name.Trim();

            if (name.Length is 0 or > 80 || name.Any(char.IsControl) || !seen.Add(name))
            {
                continue;
            }

            SearchSuggestionType type = record.WordType switch
            {
                "short_play_name" => SearchSuggestionType.DramaTitle,
                "short_play_category" => SearchSuggestionType.DramaCategory,
                "common_query" => SearchSuggestionType.CommonQuery,
                "actor_name" => SearchSuggestionType.ActorName,
                "short_play_actor" => SearchSuggestionType.DramaActor,
                _ => SearchSuggestionType.Unknown,
            };

            output.Add(new SearchSuggestion { Name = name, Type = type });

            if (output.Count == maxResults)
            {
                break;
            }
        }

        return output;
    }

    private static string SuggestionCacheKey(string query, int maxResults)
    {
        return query + "\0" + maxResults.ToString(CultureInfo.InvariantCulture);
    }

    private async Task<IReadOnlyList<WebSuggestionDto>> FetchSuggestionRecordsAsync(
        string query,
        int count,
        CancellationToken cancellationToken
    )
    {
        Uri uri = new(
            _options.WebBaseUri,
            $"incent_resource/suggestion?app_id=8662&query={Uri.EscapeDataString(query)}&count={count.ToString(CultureInfo.InvariantCulture)}"
        );

        string body = await GetTextAsync(
                uri,
                _options.WebBaseUri,
                "suggestions",
                cancellationToken,
                256 * 1024
            )
            .ConfigureAwait(false);

        try
        {
            WebSuggestionResponseDto? data =
                JsonAotSerializer.Deserialize<WebSuggestionResponseDto>(body);

            IReadOnlyList<WebSuggestionDto>? items = data?.SuggestList;

            return items
                ?? throw new PhoenixReadApiResponseException(
                    "红果搜索联想未返回有效数据。",
                    "suggestions"
                );
        }
        catch (JsonException exception)
        {
            throw new PhoenixReadApiResponseException(
                "红果搜索联想未返回有效数据。",
                "suggestions",
                exception
            );
        }
    }

    private async Task<bool> CompleteSearchSeasonsAsync(
        string keyword,
        List<Drama> dramas,
        CancellationToken cancellationToken
    )
    {
        Dictionary<string, SeasonGroup> groups = [with(StringComparer.Ordinal)];

        foreach (Drama drama in dramas)
        {
            if (!TryParseSeason(drama.Title, out string baseTitle, out int season, out string unit))
            {
                continue;
            }

            string normalizedBase = SearchText(baseTitle);
            string key = normalizedBase + ":" + unit;

            if (!groups.TryGetValue(key, out SeasonGroup? group))
            {
                group = new SeasonGroup(baseTitle, normalizedBase, unit);
                groups.Add(key, group);
            }

            group.Known.Add(season);
            group.Maximum = Math.Max(group.Maximum, season);
        }

        SeasonGroup[] incomplete =
        [
            .. groups
                .Values.Where(static group =>
                    group.Known.Count >= 2 && group.Known.Count < group.Maximum
                )
                .OrderBy(static group => group.Title, StringComparer.Ordinal),
        ];

        if (incomplete.Length == 0)
        {
            return false;
        }

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken
        );

        timeout.CancelAfter(TimeSpan.FromSeconds(25));

        HashSet<string> attempted = [with(StringComparer.OrdinalIgnoreCase), keyword];

        int requestCount = 0;

        foreach (SeasonGroup group in incomplete)
        {
            while (requestCount < 32 && !timeout.IsCancellationRequested)
            {
                int missing = 0;
                for (int number = 1; number <= group.Maximum; number++)
                {
                    if (!group.Known.Contains(number))
                    {
                        missing = number;
                        break;
                    }
                }

                if (missing == 0)
                {
                    break;
                }

                string[] labels =
                [
                    ChineseSeason(missing),
                    missing.ToString(CultureInfo.InvariantCulture),
                ];

                string[] queries =
                    missing == 1
                        ?
                        [
                            group.Title,
                            group.Title + "第" + labels[0] + group.Unit,
                            group.Title + "第1" + group.Unit,
                        ]
                        :
                        [
                            group.Title + "第" + labels[0] + group.Unit,
                            group.Title + "第" + labels[1] + group.Unit,
                        ];

                string? query = queries.FirstOrDefault(attempted.Add);

                if (query is null)
                {
                    break;
                }

                requestCount++;

                List<Drama> matches;

                try
                {
                    matches = await FetchSearchNamesAsync(query, timeout.Token)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return true;
                }
                catch (PhoenixReadApiException)
                {
                    return true;
                }

                foreach (Drama match in matches)
                {
                    if (
                        !TryParseSeason(
                            match.Title,
                            out string baseTitle,
                            out int season,
                            out string unit
                        )
                        || unit != group.Unit
                        || SearchText(baseTitle) != group.Key
                    )
                    {
                        continue;
                    }

                    group.Known.Add(season);
                }

                List<Drama> merged = MergeDramas(dramas, matches);

                dramas.Clear();

                dramas.AddRange(merged);
            }
        }

        return incomplete.Any(group => group.Known.Count < group.Maximum);
    }

    private readonly record struct SearchRankContext(
        string NormalizedQuery,
        string[] Words,
        string NormalizedQueryBase
    );

    internal static void SortSearchDramas(List<Drama> dramas, string query)
    {
        if (dramas.Count < 2)
        {
            return;
        }

        SearchRankContext context = CreateSearchRankContext(query);
        (Drama Drama, int Rank)[] items = new (Drama, int)[dramas.Count];
        Span<int> offsets = stackalloc int[6];
        offsets.Clear();
        Dictionary<(int Rank, string Title, string Unit), List<(int Season, int Index)>> groups =
        [];

        for (int i = 0; i < dramas.Count; i++)
        {
            Drama drama = dramas[i];
            string title = drama.Title.Normalize(NormalizationForm.FormKC);
            int rank = TitleRank(NormalizeSearchText(title, drama.Title), context);
            items[i] = (drama, rank);
            offsets[rank]++;
            if (
                TryParseNormalizedSeason(
                    title,
                    out string baseTitle,
                    out int season,
                    out string unit
                )
            )
            {
                var key = (rank, SearchText(baseTitle), unit);
                if (!groups.TryGetValue(key, out var group))
                {
                    groups[key] = group = [];
                }
                group.Add((season, i));
            }
        }

        // 只交换同排名、同剧名、同单位的位置，其他结果保留服务端顺序。
        foreach (var group in groups.Values)
        {
            if (group.Count < 2)
            {
                continue;
            }

            var sorted = group.ToArray();
            Array.Sort(sorted);
            for (int i = 0; i < sorted.Length; i++)
            {
                items[group[i].Index].Drama = dramas[sorted[i].Index];
            }
        }

        // 将六档计数转换为起始下标，按输入顺序稳定写回。
        int next = 0;
        for (int rank = 0; rank < offsets.Length; rank++)
        {
            int count = offsets[rank];
            offsets[rank] = next;
            next += count;
        }
        foreach ((Drama drama, int rank) in items)
        {
            dramas[offsets[rank]++] = drama;
        }
    }

    private static SearchRankContext CreateSearchRankContext(string query)
    {
        string normalizedQuery = SearchText(query);
        string normalizedBase = TryParseSeason(query, out string queryBase, out _, out _)
            ? SearchText(queryBase)
            : string.Empty;
        string[] words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < words.Length; i++)
        {
            words[i] = words[i] == query ? normalizedQuery : SearchText(words[i]);
        }
        return new SearchRankContext(normalizedQuery, words, normalizedBase);
    }

    private static bool TryParseSeason(
        string title,
        out string baseTitle,
        out int season,
        out string unit
    )
    {
        return TryParseNormalizedSeason(
            title.Normalize(NormalizationForm.FormKC),
            out baseTitle,
            out season,
            out unit
        );
    }

    private static bool TryParseNormalizedSeason(
        string title,
        out string baseTitle,
        out int season,
        out string unit
    )
    {
        baseTitle = string.Empty;
        season = 0;
        unit = string.Empty;
        if (title.AsSpan().IndexOfAny('季', '部') < 0)
        {
            return false;
        }

        Match match = SeasonRegex().Match(title.Trim());
        if (!match.Success)
        {
            return false;
        }

        ReadOnlySpan<char> label = match.Groups[2].ValueSpan;
        if (!int.TryParse(label, NumberStyles.Integer, CultureInfo.InvariantCulture, out season))
        {
            season = ParseChineseSeason(label);
        }

        if (season is < 1 or > 200)
        {
            return false;
        }

        baseTitle = match.Groups[1].ValueSpan.TrimEnd().TrimEnd("，。！？:：、·-— ").ToString();

        unit = match.Groups[3].Value;

        return baseTitle.Length > 0;
    }

    private static int ParseChineseSeason(ReadOnlySpan<char> value)
    {
        int result = 0;
        int current = 0;
        int previousUnit = 1000;

        foreach (char c in value)
        {
            int digit = c switch
            {
                '〇' => 0,
                '两' or '兩' => 2,
                _ => "零一二三四五六七八九".IndexOf(c),
            };
            if (digit >= 0)
            {
                current = current * 10 + digit;
                continue;
            }

            if (c is not ('十' or '百'))
            {
                return 0;
            }
            int unit = c == '百' ? 100 : 10;

            if (unit >= previousUnit || current > 9)
            {
                return 0;
            }

            result += Math.Max(current, 1) * unit;
            current = 0;
            previousUnit = unit;
        }

        return result + current;
    }

    private static string ChineseSeason(int number)
    {
        const string digits = "零一二三四五六七八九";

        if (number < 10)
        {
            return digits[number].ToString();
        }

        if (number < 100)
        {
            string prefix = number >= 20 ? digits[number / 10].ToString() : string.Empty;

            return prefix
                + "十"
                + (number % 10 == 0 ? string.Empty : digits[number % 10].ToString());
        }

        string hundreds = digits[number / 100] + "百";

        int rest = number % 100;

        if (rest == 0)
        {
            return hundreds;
        }

        return hundreds
            + (
                rest < 10 ? "零"
                : rest < 20 ? "一"
                : string.Empty
            )
            + ChineseSeason(rest);
    }

    private static string SearchText(string value) =>
        NormalizeSearchText(value.Normalize(NormalizationForm.FormKC), value);

    private static string NormalizeSearchText(string normalized, string original)
    {
        Span<char> buffer =
            normalized.Length <= 256
                ? stackalloc char[normalized.Length]
                : new char[normalized.Length];
        int length = 0;
        foreach (Rune rune in normalized.EnumerateRunes())
        {
            if (
                Rune.GetUnicodeCategory(rune)
                is UnicodeCategory.SpaceSeparator
                    or UnicodeCategory.ConnectorPunctuation
                    or UnicodeCategory.DashPunctuation
                    or UnicodeCategory.OpenPunctuation
                    or UnicodeCategory.ClosePunctuation
                    or UnicodeCategory.InitialQuotePunctuation
                    or UnicodeCategory.FinalQuotePunctuation
                    or UnicodeCategory.OtherPunctuation
            )
            {
                continue;
            }

            length += Rune.ToLowerInvariant(rune).EncodeToUtf16(buffer[length..]);
        }

        if (length == 0)
        {
            return original.Trim().ToLowerInvariant();
        }
        return buffer[..length].SequenceEqual(normalized)
            ? normalized
            : new string(buffer[..length]);
    }

    private static int TitleRank(string normalizedTitle, SearchRankContext context)
    {
        if (normalizedTitle == context.NormalizedQuery)
        {
            return 0;
        }

        if (normalizedTitle.StartsWith(context.NormalizedQuery, StringComparison.Ordinal))
        {
            return 1;
        }

        if (normalizedTitle.Contains(context.NormalizedQuery, StringComparison.Ordinal))
        {
            return 2;
        }

        bool allWords = context.Words.Length > 0;
        foreach (string word in context.Words)
        {
            if (!normalizedTitle.Contains(word, StringComparison.Ordinal))
            {
                allWords = false;
                break;
            }
        }
        if (allWords)
        {
            return 3;
        }

        if (
            context.NormalizedQueryBase.Length > 0
            && normalizedTitle.Contains(context.NormalizedQueryBase, StringComparison.Ordinal)
        )
        {
            return 4;
        }

        return 5;
    }

    private bool TryGetCache<T>(Dictionary<string, CachedValue<T>> cache, string key, out T? value)
    {
        lock (_stateLock)
        {
            if (
                cache.TryGetValue(key, out CachedValue<T>? cached)
                && cached.ExpiresAt > DateTimeOffset.UtcNow
            )
            {
                value = cached.Value;

                return true;
            }

            cache.Remove(key);
        }

        value = default;

        return false;
    }

    private static ParsedSearchTabData ParseSearchTabCells(
        IReadOnlyList<AppSearchTabCell> cells,
        string tabType
    )
    {
        ParsedSearchTabData result = new();
        HashSet<string>? seenDramas = null;
        HashSet<string>? seenAlbums = null;
        HashSet<string>? seenShortVideos = null;
        HashSet<string>? seenDiscussions = null;
        HashSet<string>? seenNovels = null;
        HashSet<string>? seenAudiobooks = null;
        HashSet<string>? seenUsers = null;

        switch (tabType)
        {
            case "29":
                seenDramas = new(StringComparer.Ordinal);
                break;
            case "30":
                seenAlbums = new(StringComparer.Ordinal);
                seenShortVideos = new(StringComparer.Ordinal);
                break;
            case "31":
                seenDiscussions = new(StringComparer.Ordinal);
                break;
            case "1":
                seenNovels = new(StringComparer.Ordinal);
                break;
            case "2":
                seenAudiobooks = new(StringComparer.Ordinal);
                break;
            case "27":
                seenUsers = new(StringComparer.Ordinal);
                break;
            default:
                seenDramas = new(StringComparer.Ordinal);
                seenAlbums = new(StringComparer.Ordinal);
                seenShortVideos = new(StringComparer.Ordinal);
                seenDiscussions = new(StringComparer.Ordinal);
                seenNovels = new(StringComparer.Ordinal);
                seenAudiobooks = new(StringComparer.Ordinal);
                seenUsers = new(StringComparer.Ordinal);
                break;
        }

        foreach (AppSearchTabCell cell in cells)
        {
            if (cell is null)
            {
                continue;
            }

            if (seenDramas is not null && cell.SubscribeItems is { Count: > 0 })
            {
                foreach (AppSearchSubscribeItemDto sub in cell.SubscribeItems)
                {
                    if (sub is null)
                    {
                        continue;
                    }

                    Drama? upcomingDrama = MapSubscribeDrama(sub);
                    if (upcomingDrama is not null && seenDramas.Add(upcomingDrama.Id))
                    {
                        result.Dramas.Add(upcomingDrama);
                        result.Comprehensive.Add(upcomingDrama);
                    }
                }
            }

            if (
                (seenDramas is not null || seenAlbums is not null || seenShortVideos is not null)
                && cell.VideoData is { Count: > 0 }
            )
            {
                foreach (DramaDto video in cell.VideoData)
                {
                    if (video is null)
                    {
                        continue;
                    }

                    if (video.AlbumInfo is not null)
                    {
                        if (seenAlbums is null)
                        {
                            continue;
                        }

                        string albumId = video.AlbumInfo.EffectiveAlbumId;
                        if (albumId.Length > 0 && seenAlbums.Add(albumId))
                        {
                            long albumPlayCount = Math.Max(
                                Math.Max(
                                    ValueNormalizer.Heat(video.PlayCount),
                                    video.AlbumInfo.PlayCount
                                ),
                                video.AlbumInfo.VideoDetailList.FirstOrDefault() is { } firstDetail
                                    ? ValueNormalizer.Heat(firstDetail.SeriesPlayCount)
                                    : 0
                            );
                            long albumHeat = ValueNormalizer.Heat(
                                ValueNormalizer.First(video.AlbumInfo.HotScoreText, video.RecText)
                            );
                            long albumLikeCount = Math.Max(
                                video.DiggCount,
                                Math.Max(
                                    video.AlbumInfo.DiggCount,
                                    video.AlbumInfo.VideoDetailList.FirstOrDefault()?.DiggCount ?? 0
                                )
                            );
                            string albumRemark = ValueNormalizer.First(
                                video.AlbumInfo.SubTitles.FirstOrDefault(),
                                string.Empty
                            );
                            long albumCreatedAt = long.TryParse(
                                video.AlbumInfo.CreateTime,
                                NumberStyles.Integer,
                                CultureInfo.InvariantCulture,
                                out long parsedAlbumCreatedAt
                            )
                                ? parsedAlbumCreatedAt
                                : 0;
                            VideoAlbum album = new()
                            {
                                Id = albumId,
                                Title = ValueNormalizer.First(
                                    video.AlbumInfo.Title,
                                    video.Title,
                                    string.Empty
                                ),
                                Description = ValueNormalizer.First(
                                    video.AlbumInfo.Intro,
                                    video.Intro,
                                    string.Empty
                                ),
                                CoverUrl = ValueNormalizer.First(
                                    video.AlbumInfo.Cover,
                                    video.SeriesCover,
                                    string.Empty
                                ),
                                VideoCount = Math.Max(0, video.AlbumInfo.EpisodeCount),
                                PlayCount = Math.Max(0, albumPlayCount),
                                Heat = Math.Max(0, albumHeat),
                                LikeCount = Math.Max(0, albumLikeCount),
                                FavoriteCount = Math.Max(0, video.AlbumInfo.FollowedCount),
                                Status = DramaMapper.ReleaseStatusFromValue(
                                    video.AlbumInfo.SeriesStatus,
                                    albumRemark
                                ),
                                Remark = albumRemark,
                                CreatedAtUnixSeconds = Math.Max(0, albumCreatedAt),
                                IsAiGenerated =
                                    video.AiUsageType > 0
                                    || !string.IsNullOrWhiteSpace(video.AiLogoImageUrl)
                                    || video.AlbumInfo.AiUsageType > 0
                                    || !string.IsNullOrWhiteSpace(video.AlbumInfo.AiLogoImageUrl)
                                    || video.AlbumInfo.VideoDetailList.Any(static d =>
                                        d.AiUsageType > 0
                                        || !string.IsNullOrWhiteSpace(d.AiLogoImageUrl)
                                    ),
                                Author = MapAlbumAuthor(video.AlbumInfo.UgcUserInfo),
                            };
                            result.Albums.Add(album);
                            result.Videos.Add(album);
                            result.Comprehensive.Add(album);
                        }
                        continue;
                    }

                    if (video.ContentType == 1001)
                    {
                        if (seenShortVideos is null)
                        {
                            continue;
                        }

                        string vid = ValueNormalizer.First(
                            video.SeriesId,
                            video.SeriesIdNumber,
                            string.Empty
                        );
                        if (vid.Length > 0 && seenShortVideos.Add(vid))
                        {
                            DramaVideoDetailDto? detail = video.VideoDetail;
                            DramaCreatorUserDto? ugcUser = video.UgcUserInfo ?? detail?.UgcUserInfo;
                            User author = ugcUser is not null
                                ? new User
                                {
                                    Id = ValueNormalizer.First(
                                        ugcUser.UserId,
                                        ugcUser.BaseInfo?.UserId
                                    ),
                                    Name = ugcUser.BaseInfo?.Name ?? string.Empty,
                                    Description = ugcUser.BaseInfo?.Description ?? string.Empty,
                                    AvatarUrl = ugcUser.BaseInfo?.AvatarUrl ?? string.Empty,
                                }
                                : new User();
                            long createdAt = long.TryParse(
                                video.CreateTime,
                                NumberStyles.Integer,
                                CultureInfo.InvariantCulture,
                                out long parsedCreatedAt
                            )
                                ? parsedCreatedAt
                                : 0;
                            long likeCount = Math.Max(
                                Math.Max(video.DiggCount, video.DiggedCount),
                                Math.Max(detail?.DiggCount ?? 0, detail?.DiggedCount ?? 0)
                            );
                            long favoriteCount = Math.Max(
                                video.FollowedCount,
                                detail?.FollowedCount ?? 0
                            );
                            long playCount = Math.Max(
                                ValueNormalizer.Heat(
                                    ValueNormalizer.First(video.SeriesPlayCount, video.PlayCount)
                                ),
                                ValueNormalizer.Heat(
                                    ValueNormalizer.First(
                                        detail?.SeriesPlayCount,
                                        detail?.PlayCount
                                    )
                                )
                            );
                            List<Drama> relatedDramas = [];
                            foreach (DramaVideoDetailDto rel in detail?.VideoDetailList ?? [])
                            {
                                string relId = ValueNormalizer.First(rel.SeriesId, rel.SeriesIdStr);
                                if (!ValueNormalizer.IsNumericId(relId))
                                {
                                    continue;
                                }
                                int relEpisodeCount = Math.Max(0, rel.EpisodeCount);
                                ReleaseStatus relStatus =
                                    relEpisodeCount == 0
                                    && (rel.OnlineTime > 0 || rel.OnlineSubscribed.HasValue)
                                        ? ReleaseStatus.Upcoming
                                        : DramaMapper.ReleaseStatusFromValue(
                                            ValueNormalizer.First(rel.SeriesStatus, rel.Status)
                                        );
                                relatedDramas.Add(
                                    new Drama
                                    {
                                        Id = relId,
                                        Title = ValueNormalizer.First(
                                            rel.SeriesTitle,
                                            rel.Title,
                                            rel.SeriesName,
                                            rel.Name
                                        ),
                                        Description = ValueNormalizer.First(
                                            rel.SeriesIntro,
                                            rel.VideoDescription,
                                            rel.Abstract
                                        ),
                                        CoverUrl = ValueNormalizer.First(
                                            rel.SeriesCover,
                                            rel.Cover,
                                            rel.CoverUrl,
                                            rel.ThumbUrl
                                        ),
                                        EpisodeCount = relEpisodeCount,
                                        Status = relStatus,
                                        IsAiGenerated =
                                            rel.AiUsageType > 0
                                            || !string.IsNullOrWhiteSpace(rel.AiLogoImageUrl),
                                    }
                                );
                            }

                            ShortVideo shortVideo = new()
                            {
                                Id = vid,
                                Title = ValueNormalizer.First(
                                    video.SeriesTitle,
                                    video.Title,
                                    video.SeriesName,
                                    detail?.SeriesTitle,
                                    detail?.Title,
                                    string.Empty
                                ),
                                Description = ValueNormalizer.First(
                                    video.SeriesIntro,
                                    video.VideoDescription,
                                    video.Intro,
                                    detail?.SeriesIntro,
                                    detail?.VideoDescription,
                                    string.Empty
                                ),
                                CoverUrl = DramaMapper.ResolveCover(video),
                                Duration = TimeSpan.FromSeconds(Math.Max(0, video.DurationSeconds)),
                                Author = author,
                                Credits = DramaMapper.MapCredits(
                                    video.Celebrities.Count > 0
                                        ? video.Celebrities
                                        : detail?.Celebrities ?? []
                                ),
                                CreatedAtUnixSeconds = Math.Max(0, createdAt),
                                LikeCount = Math.Max(0, likeCount),
                                FavoriteCount = Math.Max(0, favoriteCount),
                                PlayCount = Math.Max(0, playCount),
                                RelatedDramas = relatedDramas,
                                IsAiGenerated =
                                    video.AiUsageType > 0
                                    || !string.IsNullOrWhiteSpace(video.AiLogoImageUrl)
                                    || (detail?.AiUsageType ?? 0) > 0
                                    || !string.IsNullOrWhiteSpace(detail?.AiLogoImageUrl),
                            };
                            result.ShortVideos.Add(shortVideo);
                            result.Videos.Add(shortVideo);
                            result.Comprehensive.Add(shortVideo);
                        }
                        continue;
                    }

                    if (seenDramas is not null)
                    {
                        Drama drama = DramaMapper.FromDto(video, "短剧");
                        if (drama.Id.Length > 0 && seenDramas.Add(drama.Id))
                        {
                            result.Dramas.Add(drama);
                            result.Comprehensive.Add(drama);
                        }
                    }
                }
            }

            if (seenDiscussions is not null && cell.PostData is { Count: > 0 })
            {
                foreach (AppSearchPostDto post in cell.PostData)
                {
                    if (post is null || string.IsNullOrWhiteSpace(post.PostId))
                    {
                        continue;
                    }

                    if (seenDiscussions.Add(post.PostId))
                    {
                        Post mapped = MapSearchPost(post);
                        result.Discussions.Add(mapped);
                        result.Comprehensive.Add(mapped);
                    }
                }
            }

            if (
                (seenAudiobooks is not null || seenNovels is not null)
                && cell.BookData is { Count: > 0 }
            )
            {
                foreach (AppSearchBookDto book in cell.BookData)
                {
                    if (
                        book is null
                        || string.IsNullOrWhiteSpace(book.BookId)
                        || string.IsNullOrWhiteSpace(book.BookName)
                    )
                    {
                        continue;
                    }

                    bool isAudio =
                        tabType == "2"
                        || book.BookType == "1"
                        || book.Genre == "4"
                        || book.GenreType == 1;

                    if (isAudio && (seenAudiobooks is not null || seenNovels is not null))
                    {
                        bool addedAudio =
                            seenAudiobooks is not null && seenAudiobooks.Add(book.BookId);
                        bool addedBook = seenNovels is not null && seenNovels.Add(book.BookId);
                        if (addedAudio || addedBook)
                        {
                            (ReleaseStatus status, string statusText) = ValueNormalizer.NovelStatus(
                                book.CreationStatus
                            );
                            Audiobook audiobook = new()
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
                                ActiveListenerCount =
                                    book.ListenCount > 0 ? book.ListenCount : book.ReadCount,
                                Score = ValueNormalizer.Score(book.Score),
                                ChapterCount = book.SerialCount,
                                Tags =
                                [
                                    .. book
                                        .Tags.Select(static t => t.Name)
                                        .Where(static s => !string.IsNullOrWhiteSpace(s)),
                                ],
                            };
                            if (addedAudio)
                            {
                                result.Audiobooks.Add(audiobook);
                                result.Comprehensive.Add(audiobook);
                            }

                            if (addedBook)
                            {
                                result.Books.Add(audiobook);
                            }
                        }

                        continue;
                    }

                    bool isComic = book.GenreType == 110 || book.Genre == "1";
                    if (seenNovels is not null && seenNovels.Add(book.BookId))
                    {
                        IReadOnlyList<string> tags =
                        [
                            .. book
                                .Tags.Select(static t => t.Name)
                                .Where(static s => !string.IsNullOrWhiteSpace(s)),
                        ];

                        (ReleaseStatus status, string statusText) = ValueNormalizer.NovelStatus(
                            book.CreationStatus
                        );
                        if (isComic)
                        {
                            Comic comic = new()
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
                                Tags = tags,
                            };
                            result.Books.Add(comic);
                            result.Comprehensive.Add(comic);
                        }
                        else
                        {
                            Novel novel = new()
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
                                Tags = tags,
                            };
                            result.Books.Add(novel);
                            result.Comprehensive.Add(novel);
                        }
                    }
                }
            }

            if (seenUsers is not null && cell.CelebrityUserList is { Count: > 0 })
            {
                foreach (AppSearchUserDto userDto in cell.CelebrityUserList)
                {
                    if (userDto is null || string.IsNullOrWhiteSpace(userDto.UserId))
                    {
                        continue;
                    }

                    string userName = userDto.BaseInfo?.UserName ?? string.Empty;

                    if (string.IsNullOrWhiteSpace(userName))
                    {
                        continue;
                    }

                    if (seenUsers.Add(userDto.UserId))
                    {
                        User user = new()
                        {
                            Id = userDto.UserId,
                            Name = userName,
                            Description = userDto.BaseInfo?.Description ?? string.Empty,
                            AvatarUrl = userDto.BaseInfo?.EffectiveAvatarUrl ?? string.Empty,
                        };
                        result.Users.Add(user);
                        result.Comprehensive.Add(user);
                    }
                }
            }
        }

        return result;
    }

    internal static Post MapSearchPost(AppSearchPostDto post)
    {
        List<PostImage> images = [];
        List<string> topics =
        [
            .. post
                .Tags.Select(static t => t.Name)
                .Where(static s => !string.IsNullOrWhiteSpace(s)),
        ];

        if (!string.IsNullOrWhiteSpace(post.Content))
        {
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(post.Content);
                AppCirclePostMaterialContainer? container =
                    JsonAotSerializer.Deserialize<AppCirclePostMaterialContainer>(bytes);
                if (container?.Materials is not null)
                {
                    foreach (AppCirclePostMaterial material in container.Materials)
                    {
                        if (
                            string.Equals(
                                material.Type,
                                "img-list",
                                StringComparison.OrdinalIgnoreCase
                            ) && material.Data?.Images is not null
                        )
                        {
                            foreach (AppCirclePostImageItem img in material.Data.Images)
                            {
                                if (!string.IsNullOrWhiteSpace(img.WebUrl))
                                {
                                    images.Add(
                                        new PostImage
                                        {
                                            Url = img.WebUrl,
                                            Width = img.Width,
                                            Height = img.Height,
                                        }
                                    );
                                }
                            }
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // 忽略非标准富文本格式
            }
        }

        if (images.Count == 0 && !string.IsNullOrWhiteSpace(post.CoverUrl))
        {
            images.Add(new PostImage { Url = post.CoverUrl });
        }

        List<Drama> relatedDramas = [];
        foreach (DramaDto card in post.BookCards)
        {
            Drama related = DramaMapper.FromDto(card, "短剧");
            if (related.Id.Length > 0)
            {
                relatedDramas.Add(related);
            }
        }

        string pureText = ValueNormalizer.First(post.PureContent, post.Title, string.Empty);
        return new Post
        {
            Id = post.PostId,
            Title = ValueNormalizer.First(post.Title, pureText),
            Text = pureText,
            Images = images,
            Topics = topics,
            Author = new User
            {
                Id = post.UserInfo.UserId,
                Name = post.UserInfo.UserName,
                AvatarUrl = post.UserInfo.UserAvatar,
            },
            CreatedAtUnixSeconds = Math.Max(0, post.CreateTime),
            LikeCount = Math.Max(0, post.DiggCount),
            CommentCount = Math.Max(0, post.ReplyCount),
            FavoriteCount = Math.Max(0, post.FavoriteCount),
            IsLiked = post.HasDigg,
            IsFavorited = post.HasFavorite,
            RelatedDramas = relatedDramas,
        };
    }

    private static User MapAlbumAuthor(DramaCreatorUserDto? ugcUser)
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

    private static Drama? MapSubscribeDrama(AppSearchSubscribeItemDto item)
    {
        string id = ValueNormalizer.First(item.ItemIdStr, item.ItemId);
        if (!ValueNormalizer.IsNumericId(id))
        {
            return null;
        }

        string onlineDate =
            item.SchedulePublishTime > 0
                ? DateTimeOffset
                    .FromUnixTimeSeconds(item.SchedulePublishTime)
                    .ToLocalTime()
                    .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : string.Empty;

        return new Drama
        {
            Id = id,
            Title = item.Name,
            Description = item.ItemDesc,
            CoverUrl = item.Cover,
            Category = item.CategorySchema.FirstOrDefault() ?? "短剧",
            Remark = ValueNormalizer.First(item.SubInfo, item.TagInfo?.Text),
            Tags = item.CategorySchema,
            Status = ReleaseStatus.Upcoming,
            OnlineDate = onlineDate,
            CreatedAtUnixSeconds = Math.Max(0, item.SchedulePublishTime),
            TrailerVideoIds = ValueNormalizer.ExtractTrailerVideoIds(item.Schema),
        };
    }

    private sealed class ParsedSearchTabData
    {
        public List<ComprehensiveSearchItem> Comprehensive { get; } = [];
        public List<Drama> Dramas { get; } = [];
        public List<VideoAlbum> Albums { get; } = [];
        public List<ShortVideo> ShortVideos { get; } = [];
        public List<VideoSearchItem> Videos { get; } = [];
        public List<Post> Discussions { get; } = [];
        public List<BookSearchItem> Books { get; } = [];
        public List<User> Users { get; } = [];
        public List<Audiobook> Audiobooks { get; } = [];
        public int Offset { get; set; }
        public int NextOffset { get; set; }
        public bool HasMore { get; set; }
        public string SearchId { get; set; } = string.Empty;
        public string Passback { get; set; } = string.Empty;
    }

    private static string? FormatSelectedItems(DramaSearchFilter filter)
    {
        const DramaSearchFilter valid =
            DramaSearchFilter.LiveDrama
            | DramaSearchFilter.MotionComic
            | DramaSearchFilter.AiDrama
            | DramaSearchFilter.FilmAndTv;
        if ((filter & ~valid) != 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(filter),
                filter,
                "不支持的剧集搜索筛选条件。"
            );
        }

        return BuildSelectedItems(
            filter.HasFlag(DramaSearchFilter.LiveDrama),
            filter.HasFlag(DramaSearchFilter.MotionComic),
            filter.HasFlag(DramaSearchFilter.AiDrama),
            filter.HasFlag(DramaSearchFilter.FilmAndTv)
        );
    }

    private static string? FormatSelectedItems(ComprehensiveSearchFilter filter)
    {
        const ComprehensiveSearchFilter valid =
            ComprehensiveSearchFilter.LiveDrama
            | ComprehensiveSearchFilter.MotionComic
            | ComprehensiveSearchFilter.AiDrama
            | ComprehensiveSearchFilter.FilmAndTv
            | ComprehensiveSearchFilter.ShortVideo
            | ComprehensiveSearchFilter.Post;
        if ((filter & ~valid) != 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(filter),
                filter,
                "不支持的综合搜索筛选条件。"
            );
        }

        return BuildSelectedItems(
            filter.HasFlag(ComprehensiveSearchFilter.LiveDrama),
            filter.HasFlag(ComprehensiveSearchFilter.MotionComic),
            filter.HasFlag(ComprehensiveSearchFilter.AiDrama),
            filter.HasFlag(ComprehensiveSearchFilter.FilmAndTv),
            filter.HasFlag(ComprehensiveSearchFilter.ShortVideo),
            filter.HasFlag(ComprehensiveSearchFilter.Post)
        );
    }

    private static string? BuildSelectedItems(
        bool liveDrama,
        bool motionComic,
        bool aiDrama,
        bool filmAndTv,
        bool shortVideo = false,
        bool post = false
    )
    {
        List<string> items = [];
        if (liveDrama)
        {
            items.Add("content_type_short_play");
        }
        if (motionComic)
        {
            items.Add("content_type_dynamic_comic");
        }
        if (aiDrama)
        {
            items.Add("content_type_ai_dynamic_comic");
        }
        if (filmAndTv)
        {
            items.Add("content_type_long_video");
        }
        if (shortVideo)
        {
            items.Add("content_type_pugc_video");
        }
        if (post)
        {
            items.Add("content_type_picture_post");
        }

        return items.Count > 0 ? string.Join(",", items) : null;
    }

    [GeneratedRegex(@"^(.*?)[第\s]*([0-9零〇一二两兩三四五六七八九十百]+)\s*([季部])[\p{P}\s]*$")]
    private static partial Regex SeasonRegex();

    private sealed record CachedValue<T>(T Value, DateTimeOffset ExpiresAt);

    private sealed class SeasonGroup(string title, string key, string unit)
    {
        public string Title { get; } = title;
        public string Key { get; } = key;
        public string Unit { get; } = unit;
        public HashSet<int> Known { get; } = [];
        public int Maximum { get; set; }
    }
}
