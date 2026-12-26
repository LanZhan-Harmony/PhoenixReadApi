namespace PhoenixReadApi.Sample;

internal static partial class SampleSteps
{
    public static async Task RunBasicReadOnlyAsync(SampleContext context)
    {
        PhoenixReadApiClient client = context.Client;
        CancellationToken cancellationToken = context.CancellationToken;

        context.Catalog = await TryAsync("GetCatalogAsync", () =>
            client.GetCatalogAsync(CatalogCategory.All, cancellationToken)
        );
        PrintCount("  剧库", context.Catalog?.Count);

        NewDramaRecommendationPage? newDramas = await TryAsync(
            "GetNewDramaRecommendationsAsync",
            () =>
                client.GetNewDramaRecommendationsAsync(
                    AudienceChannel.All,
                    limit: 5,
                    cancellationToken: cancellationToken
                )
        );
        PrintCount("  新剧推荐(总榜)", newDramas?.Items.Count);

        ShortDramaLeaderboardPage? recommendRank = await TryAsync(
            "GetShortDramaLeaderboardAsync(Recommend)",
            () =>
                client.GetShortDramaLeaderboardAsync(
                    ShortDramaLeaderboardCategory.All,
                    ShortDramaLeaderboardType.Recommend,
                    offset: 0,
                    cancellationToken: cancellationToken
                )
        );
        PrintCount("  推荐榜首屏", recommendRank?.Items.Count);

        IReadOnlyList<LoginRegion> loginRegions = client.GetLoginRegions();
        Console.WriteLine(
            $"  登录支持区域: {loginRegions.Count} 个 (示例: {loginRegions[0].Name} +{loginRegions[0].Code})"
        );

        DislikePanel? dislikePanel = await TryAsync("GetDislikePanelAsync", () =>
            client.GetDislikePanelAsync(2, cancellationToken)
        );
        PrintCount("  负反馈面板分组", dislikePanel?.Groups.Count);

        EmoticonPage? emoticons = await TryAsync("GetEmoticonsAsync", () =>
            client.GetEmoticonsAsync(
                isFavorited: false,
                offset: 0,
                count: 5,
                cancellationToken: cancellationToken
            )
        );
        PrintCount("  热门表情包", emoticons?.Items.Count);

        IReadOnlyList<SearchSuggestion>? suggestions = await TryAsync("GetSuggestionsAsync", () =>
            client.GetSuggestionsAsync(context.Keyword, 5, cancellationToken)
        );
        PrintCount("  联想", suggestions?.Count);

        IReadOnlyList<string>? searchCues = await TryAsync("GetSearchCuesAsync", () =>
            client.GetSearchCuesAsync(cancellationToken)
        );
        PrintCount("  搜索轮播热词", searchCues?.Count);
        if (searchCues is { Count: > 0 })
        {
            Console.WriteLine($"    轮播热词预览: {string.Join(" / ", searchCues.Take(4))}");
        }

        HotSearch? hotSearch = await TryAsync("GetHotSearchAsync", () =>
            client.GetHotSearchAsync(cancellationToken)
        );
        if (hotSearch is not null)
        {
            Console.WriteLine(
                $"  热搜看板：猜你想搜 {hotSearch.Guesses.Count} 条，看板榜单 {hotSearch.Boards.Count} 个"
            );
            foreach (HotSearchBoard board in hotSearch.Boards.Take(2))
            {
                Console.WriteLine($"    ★ {board.Title}:");
                foreach (HotSearchItem item in board.Items.Take(3))
                {
                    Console.WriteLine($"       - {item.Title} [{item.CardTips}]");
                }
            }
        }

        context.Search = await TryAsync("SearchDramasAsync", () =>
            client.SearchDramasAsync(context.Keyword, cancellationToken: cancellationToken)
        );
        if (context.Search is not null)
        {
            Console.WriteLine(
                $"  搜索结果：{context.Search.Items.Count}/{context.Search.Total}, Warning='{context.Search.Warning}'"
            );
        }

        // 批量详情：从搜索/剧库结果取前三个剧集 ID
        string[] batchIds =
        [
            .. (context.Search?.Items ?? context.Catalog ?? [])
                .Select(static item => item.Id)
                .Where(static id => id.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .Take(3),
        ];
        if (batchIds.Length > 0)
        {
            IReadOnlyList<DramaDetails>? batchDramas = await TryAsync(
                "GetBatchDramaDetailsAsync",
                () => client.GetBatchDramaDetailsAsync(batchIds, cancellationToken)
            );
            PrintCount("  批量短剧详情", batchDramas?.Count);
            if (batchDramas is not null)
            {
                foreach (DramaDetails item in batchDramas)
                {
                    Console.WriteLine(
                        $"    [{item.Drama.Id}] 《{item.Drama.Title}》 - {item.Episodes.Count} 集"
                    );
                }
            }
        }

        RecommendationPage? shortDramaRecommendations = await TryAsync(
            "GetRecommendationsAsync",
            () =>
                client.GetRecommendationsAsync(
                    DramaType.LiveDrama,
                    cancellationToken: cancellationToken
                )
        );
        PrintCount("  真人短剧推荐", shortDramaRecommendations?.Items.Count);
        RecommendationPage? comicDramaRecommendations = await TryAsync(
            "GetRecommendationsAsync",
            () =>
                client.GetRecommendationsAsync(
                    DramaType.MotionComic,
                    cancellationToken: cancellationToken
                )
        );
        PrintCount("  漫剧推荐", comicDramaRecommendations?.Items.Count);
        RecommendationPage? aiDramaRecommendations = await TryAsync("GetRecommendationsAsync", () =>
            client.GetRecommendationsAsync(DramaType.AiDrama, cancellationToken: cancellationToken)
        );
        PrintCount("  AI短剧推荐", aiDramaRecommendations?.Items.Count);
    }
}
