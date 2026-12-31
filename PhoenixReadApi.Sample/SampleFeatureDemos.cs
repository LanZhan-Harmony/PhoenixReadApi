namespace PhoenixReadApi.Sample;

internal static partial class SampleSteps
{
    /// <summary>
    /// 场景功能演示（对应红果 App 各大特色页面与派生能力）：
    /// 1. 筛选找剧 (多维度题材、角色、状态筛选及排序)
    /// 2. 短剧多维动态筛选面板与条件矩阵 (ShortFilterPanel & ShortFilter)
    /// 3. 排行榜 (热播榜、好评榜、飙升榜、新剧榜等榜单及排名短剧)
    /// 4. 上新日历与待播预约 (按日期查看已上线及即将上线新剧、预约状态)
    /// 5. 按日期指定查询上新日历 (Daily NewReleases)
    /// 6. App 首页发现频道流式瀑布流 (DiscoverPage)
    /// 7. 多季合集与季数聚合 (Album & Seasons)
    /// 8. 单剧专属关联好剧推荐 (SeriesRecommend)
    /// 9. 跨模态搜索 (短剧、原著小说、明星演员)
    /// </summary>
    public static async Task RunFeatureDemosAsync(SampleContext context)
    {
        PhoenixReadApiClient client = context.Client;
        CancellationToken cancellationToken = context.CancellationToken;

        Console.WriteLine("\n==========================================");
        Console.WriteLine("场景功能演示（对应红果 App 各大核心特色页面）");
        Console.WriteLine("==========================================");

        // ==========================================
        // 功能展示 1: 筛选找剧 (标签分类大类与筛选列表)
        // ==========================================
        Console.WriteLine("\n--- [功能展示 1: 筛选找剧 (标签分类)] ---");
        IReadOnlyList<TagCategoryGroup>? tagGroups = await TryAsync("GetTagCategoriesAsync", () =>
            client.GetTagCategoriesAsync(cancellationToken)
        );
        PrintCount("  题材分类分组数", tagGroups?.Count);
        if (tagGroups is { Count: > 0 })
        {
            foreach (TagCategoryGroup group in tagGroups.Take(3))
            {
                string tagPreview = string.Join(", ", group.Items.Take(5).Select(i => i.Name));
                Console.WriteLine(
                    $"    [{group.Name}] 包含 {group.Items.Count} 个标签: {tagPreview}..."
                );
            }

            TagCategoryItem selectedTag = tagGroups[0].Items.FirstOrDefault()
                ?? new() { Id = "", Name = "" };
            Console.WriteLine(
                $"  -> 选择标签 [{selectedTag.Name}] (Id: {selectedTag.Id})，按最热排序查询短剧:"
            );
            TagDramaPage? tagPage = await TryAsync("GetTagDramaPageAsync", () =>
                client.GetTagDramaPageAsync(
                    selectedTag.Id,
                    sort: SortOrder.Hot,
                    offset: 0,
                    count: 5,
                    cancellationToken: cancellationToken
                )
            );
            PrintCount("  筛选结果数量", tagPage?.Items.Count);
            if (tagPage is not null)
            {
                foreach (Drama drama in tagPage.Items.Take(3))
                {
                    Console.WriteLine(
                        $"    - [{drama.Id}] {drama.Title} ({drama.EpisodeCount}集) - 评分: {drama.Score} 标签: {string.Join('/', drama.Tags)}"
                    );
                }
            }
        }

        // ==========================================
        // 功能展示 2: 短剧多维动态筛选面板与多维矩阵筛选
        // ==========================================
        Console.WriteLine("\n--- [功能展示 2: 短剧多维动态筛选面板 (ShortFilterPanel)] ---");
        IReadOnlyList<ShortDramaFilterGroup>? filterRows = await TryAsync(
            "GetShortDramaFilterPanelAsync",
            () => client.GetShortDramaFilterPanelAsync(DramaType.LiveDrama, cancellationToken)
        );
        PrintCount("  动态筛选维度行数", filterRows?.Count);
        if (filterRows is { Count: > 0 })
        {
            Dictionary<string, IReadOnlyList<string>> selections = [];
            foreach (ShortDramaFilterGroup row in filterRows.Take(3))
            {
                string optPreview = string.Join(", ", row.Items.Take(4).Select(o => o.Name));
                Console.WriteLine($"    [{row.Name} ({row.Key})]: {optPreview}...");
                if (row.Items.Count > 0 && selections.Count == 0)
                {
                    selections[row.Key] = [row.Items[0].Value];
                }
            }

            Console.WriteLine("  -> 组合筛选矩阵执行筛选查询:");
            ShortDramaFilterPage? filterPage = await TryAsync("FilterShortDramasAsync", () =>
                client.FilterShortDramasAsync(
                    new ShortDramaFilterQuery
                    {
                        Type = DramaType.LiveDrama,
                        Selections = selections,
                        Offset = 0,
                    },
                    cancellationToken
                )
            );
            PrintCount("  多维筛选结果数量", filterPage?.Items.Count);
        }

        // ==========================================
        // 功能展示 3: 短剧排行榜 (动态分类、筛选面板与历史期数)
        // ==========================================
        Console.WriteLine("\n--- [功能展示 3: 短剧排行榜 (动态分类 + 热播榜女频/男频)] ---");
        IReadOnlyList<ShortDramaLeaderboardCategory>? rankCategories = await TryAsync(
            "GetShortDramaLeaderboardCategoriesAsync",
            () => client.GetShortDramaLeaderboardCategoriesAsync(cancellationToken)
        );
        PrintCount("  短剧排行榜一级分类数", rankCategories?.Count);
        ShortDramaLeaderboardCategory? allRankCategory = rankCategories?.FirstOrDefault(static c =>
            c.Id == "all"
        );
        ShortDramaLeaderboardBoard? hotPlayBoard = allRankCategory?.Boards.FirstOrDefault(
            static b => b.Name.Contains("热播", StringComparison.Ordinal)
        );
        ShortDramaLeaderboardPage? leaderboard = await TryAsync(
            "GetShortDramaLeaderboardAsync(HotPlay, gender_female)",
            () =>
                client.GetShortDramaLeaderboardAsync(
                    categoryId: allRankCategory?.Id,
                    boardId: hotPlayBoard?.Id,
                    filterItemId: "gender_female",
                    offset: 0,
                    cancellationToken: cancellationToken
                )
        );
        ShortDramaLeaderboardPage? leaderboard2 = await TryAsync(
            "GetShortDramaLeaderboardAsync(HotPlay, gender_male)",
            () =>
                client.GetShortDramaLeaderboardAsync(
                    categoryId: allRankCategory?.Id,
                    boardId: hotPlayBoard?.Id,
                    filterItemId: "gender_male",
                    offset: 0,
                    cancellationToken: cancellationToken
                )
        );
        PrintCount("  女频热播榜剧集数量", leaderboard?.Items.Count);
        if (leaderboard is not null)
        {
            Console.WriteLine($"  ★ 榜单名称: {leaderboard.BoardTitle}");
            int rank = 1;
            foreach (Drama drama in leaderboard.Items.Take(5))
            {
                Console.WriteLine(
                    $"     TOP {rank++}: 《{drama.Title}》 - {drama.Remark} (评分: {drama.Score}, 热度: {drama.Heat})"
                );
            }
        }
        PrintCount("  男频热播榜剧集数量", leaderboard2?.Items.Count);
        if (leaderboard2 is not null)
        {
            Console.WriteLine($"  ★ 榜单名称: {leaderboard2.BoardTitle}");
            int rank = 1;
            foreach (Drama drama in leaderboard2.Items.Take(5))
            {
                Console.WriteLine(
                    $"     TOP {rank++}: 《{drama.Title}》 - {drama.Remark} (评分: {drama.Score}, 热度: {drama.Heat})"
                );
            }
        }

        // ==========================================
        // 功能展示 4: 上新日历 (指定日期查询)
        // ==========================================
        Console.WriteLine("\n--- [功能展示 4: 上新日历 (今日与指定日期上线作品)] ---");
        DailyReleasePage? dailyReleases = await TryAsync("GetDailyReleasesAsync", () =>
            client.GetDailyReleasesAsync(
                targetDate: null,
                offset: 0,
                cancellationToken: cancellationToken
            )
        );
        PrintCount("  今日上线与预告剧集数", dailyReleases?.Items.Count);
        if (dailyReleases is not null)
        {
            Console.WriteLine($"  📅 当前日历日期: {dailyReleases.Date}");
            foreach (DailyReleaseItem item in dailyReleases.Items.Take(3))
            {
                Console.WriteLine(
                    $"     - 《{item.Drama.Title}》 - {item.Note} (已上线: {item.IsOnline})"
                );
            }
        }

        // ==========================================
        // 功能展示 5: App 首页发现频道流式瀑布流 (DiscoverPage<T>)
        // ==========================================
        Console.WriteLine("\n--- [功能展示 5: 首页发现频道流式瀑布流 (DiscoverPage<T>)] ---");
        DiscoverPage<Drama>? discoverPage = await TryAsync("GetLiveDramaDiscoverPageAsync", () =>
            client.GetLiveDramaDiscoverPageAsync(cursor: null, cancellationToken: cancellationToken)
        );
        IReadOnlyList<Drama> discoverDramas = discoverPage?.Items ?? [];
        PrintCount("  真人剧发现频道数量", discoverDramas.Count);
        if (discoverDramas.Count > 0)
        {
            foreach (Drama drama in discoverDramas.Take(3))
            {
                Console.WriteLine(
                    $"     - 《{drama.Title}》 ({drama.EpisodeCount}集) - 标签: {string.Join('/', drama.Tags)}"
                );
            }
        }

        // ==========================================
        // 功能展示 6: 多季合集与单剧专属关联推荐 (以选中剧集为例)
        // ==========================================
        Drama? sampleDrama = context.Search?.Items.FirstOrDefault();
        if (sampleDrama is not null && !string.IsNullOrWhiteSpace(sampleDrama.Id))
        {
            Console.WriteLine(
                $"\n--- [功能展示 6: 《{sampleDrama.Title}》多季合集与关联好剧推荐] ---"
            );
            IReadOnlyList<DramaSeason>? seasons = await TryAsync("GetDramaSeasonsAsync", () =>
                client.GetDramaSeasonsAsync(sampleDrama.Id, cancellationToken)
            );
            if (seasons is not null)
            {
                Console.WriteLine($"  ★ 系列季数: {seasons.Count}");
                foreach (DramaSeason season in seasons)
                {
                    Console.WriteLine(
                        $"     - 第 {season.SeasonNumber} 季: 《{season.Title}》 (ID: {season.DramaId}, {season.EpisodeCount}集)"
                    );
                }
            }

            IReadOnlyList<RelatedWorkItem>? related = await TryAsync(
                "GetDramaRelatedWorksAsync",
                () => client.GetDramaRelatedWorksAsync(sampleDrama.Id, cancellationToken)
            );
            PrintCount("  相关作品数", related?.Count);
            if (related?.Count > 0)
            {
                foreach (RelatedWorkItem item in related.Take(3))
                {
                    if (item.Value is Drama drama)
                    {
                        Console.WriteLine(
                            $"     - 相关短剧: 《{drama.Title}》 ({drama.EpisodeCount}集) - 评分: {drama.Score}"
                        );
                    }
                    else if (item.Value is Novel novel)
                    {
                        Console.WriteLine(
                            $"     - 原著小说: 《{novel.Title}》 - 作者: {novel.Author}"
                        );
                    }
                }
            }

            RecommendationFeedPage? guessYouLike = await TryAsync("GetDramaGuessYouLikeAsync", () =>
                client.GetDramaGuessYouLikeAsync(
                    sampleDrama.Id,
                    cancellationToken: cancellationToken
                )
            );
            PrintCount("  猜你喜欢数", guessYouLike?.Items.Count);
        }

        // ==========================================
        // 功能展示 7: 跨模态搜索
        // ==========================================
        SearchPage<VideoSearchItem>? videoSearch = await TryAsync("SearchVideosAsync", () =>
            client.SearchVideosAsync(
                "娇女诡爱畸恋",
                count: 20,
                cancellationToken: cancellationToken
            )
        );

        SearchPage<User>? userSearch = await TryAsync("SearchUsersAsync", () =>
            client.SearchUsersAsync("请君入我怀", count: 20, cancellationToken: cancellationToken)
        );
        PrintCount("  搜索用户结果数", userSearch?.Items.Count);
        SearchPage<BookSearchItem>? bookSearch = await TryAsync("SearchBooksAsync", () =>
            client.SearchBooksAsync("请君入我怀", count: 20, cancellationToken: cancellationToken)
        );
        PrintCount("  搜索书籍结果数", bookSearch?.Items.Count);
    }
}
