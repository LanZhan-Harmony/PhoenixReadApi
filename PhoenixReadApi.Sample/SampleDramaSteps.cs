namespace PhoenixReadApi.Sample;

internal static partial class SampleSteps
{
    public static async Task RunDramaDerivedAsync(SampleContext context)
    {
        PhoenixReadApiClient client = context.Client;
        CancellationToken cancellationToken = context.CancellationToken;

        Drama? selectedDrama = context.FindDrama();
        if (selectedDrama is null || selectedDrama.Id.Length == 0)
        {
            Console.WriteLine("未找到可继续测试详情、播放和评论接口的剧集。");
        }

        context.Details = selectedDrama is null
            ? null
            : await TryAsync("GetDramaDetailsAsync", () =>
                client.GetDramaDetailsAsync(selectedDrama.Id, cancellationToken)
            );

        context.DramaId = context.Details?.Drama.Id ?? selectedDrama?.Id ?? string.Empty;
        context.FirstEpisode = context.Details?.Episodes.FirstOrDefault(episode =>
            episode.VideoId.Length > 0
        );
        context.VideoId = context.FirstEpisode?.VideoId ?? string.Empty;
        Console.WriteLine(
            $"剧集：{context.DramaId}，分集：{context.Details?.Episodes.Count ?? 0}，首集：{context.VideoId}，评分：{context.Details?.Drama.Score}"
        );

        context.Medias = await TryWhenIdsAsync(
            "ResolveDramaMediaAsync(ids)",
            context.DramaId,
            context.VideoId,
            (drama, video) => client.ResolveDramaMediaAsync(drama, video, cancellationToken)
        );
        PrintMedia(context.Medias);

        long durationMs =
            context.Media?.Duration > TimeSpan.Zero
                ? (long)Math.Ceiling(context.Media.Duration.TotalMilliseconds)
                : 600_000L;
        context.Danmaku = await TryWhenIdsAsync(
            "GetDanmakuAsync",
            context.DramaId,
            context.VideoId,
            (drama, video) =>
                client.GetDramaEpisodeDanmakuAsync(drama, video, 0, durationMs, cancellationToken)
        );
        if (context.Danmaku is not null)
        {
            Console.WriteLine(
                $"  弹幕：{context.Danmaku.Items.Count}/{context.Danmaku.Total}，NextOffsetMs={context.Danmaku.NextOffsetMs}"
            );
        }

        context.Reviews = await TryWhenIdAsync("GetDramaReviewsAsync", context.DramaId, id =>
            client.GetDramaReviewsAsync(id, count: 10, cancellationToken: cancellationToken)
        );
        PrintReviews("  剧评", context.Reviews);

        context.EpisodeComments = await TryWhenIdsAsync(
            "GetCommentsAsync(Episode)",
            context.DramaId,
            context.VideoId,
            (drama, video) =>
                client.GetCommentsAsync(
                    CommentTarget.FromEpisode(drama, video),
                    count: 10,
                    cancellationToken: cancellationToken
                )
        );
        PrintComments("  分集评论", context.EpisodeComments);

        context.SampleComment = context.EpisodeComments?.Items.FirstOrDefault(c => c.ReplyCount > 0)
            ?? context.EpisodeComments?.Items.FirstOrDefault();

        bool isEpisodeComment =
            context.SampleComment is not null
            && context.EpisodeComments?.Items.Contains(context.SampleComment) == true;

        context.Replies = context.SampleComment is null
            ? null
            : await TryAsync("GetCommentRepliesAsync", () =>
                client.GetCommentRepliesAsync(
                    isEpisodeComment
                        ? CommentTarget.FromEpisode(context.DramaId, context.VideoId)
                        : CommentTarget.FromDramaReview(context.DramaId),
                    context.SampleComment.Id,
                    cancellationToken: cancellationToken
                )
            );
        PrintCount("  评论回复", context.Replies?.Items.Count);

        context.CreditUserId = context.Details?.Drama.Credits.FirstOrDefault()?.User.Id
            ?? string.Empty;
        UserProfile? creditProfile = await TryWhenIdAsync(
            "GetUserProfileAsync(userId)",
            context.CreditUserId,
            id => client.GetUserProfileAsync(id, cancellationToken)
        );
        PrintProfile(creditProfile);

        if (context.Details?.Drama.Credits.FirstOrDefault() is { } credit)
        {
            UserProfile? creditProfileByCredit = await TryAsync("GetUserProfileAsync(credit)", () =>
                client.GetUserProfileAsync(credit, cancellationToken)
            );
            PrintProfile(creditProfileByCredit);
        }

        context.ProfileUserId = context.CreditUserId;
        CirclePage? circle = await TryWhenIdAsync("GetUserCircleAsync", context.ProfileUserId, id =>
            client.GetUserCircleAsync(id, cancellationToken: cancellationToken)
        );
        PrintCount("  用户红果圈", circle?.Items.Count);

        if (circle is { HasMore: true, Cursor.Length: > 0 })
        {
            CirclePage? nextCircle = await TryAsync("GetUserCircleAsync(next)", () =>
                client.GetUserCircleAsync(
                    context.ProfileUserId,
                    cursor: circle.Cursor,
                    cancellationToken: cancellationToken
                )
            );
            PrintCount("  用户红果圈下一页", nextCircle?.Items.Count);
        }

        UserWorkPage? userWorks = await TryWhenIdAsync(
            "GetUserWorksAsync",
            context.ProfileUserId,
            id =>
                client.GetUserWorksAsync(
                    id,
                    new UserWorksQuery { SubTab = UserWorkSubTab.Reservation, Count = 10 },
                    cancellationToken
                )
        );
        PrintCount("  用户作品", userWorks?.Items.Count);

        DramaPage? userFavorites = await TryWhenIdAsync(
            "GetUserFavoritesAsync",
            context.ProfileUserId,
            id => client.GetUserFavoritesAsync(id, cancellationToken: cancellationToken)
        );
        PrintCount("  用户收藏", userFavorites?.Items.Count);

        LikePage? userLikes = await TryWhenIdAsync("GetUserLikesAsync", context.ProfileUserId, id =>
            client.GetUserLikesAsync(id, cancellationToken: cancellationToken)
        );
        PrintCount("  用户点赞", userLikes?.Items.Count);

        UserRelationPage? followers = await TryWhenIdAsync(
            "GetUserFollowersAsync",
            context.ProfileUserId,
            id => client.GetUserFollowersAsync(id, count: 10, cancellationToken: cancellationToken)
        );
        PrintCount("  用户粉丝", followers?.Items.Count);

        UserRelationPage? followings = await TryWhenIdAsync(
            "GetUserFollowingsAsync",
            context.ProfileUserId,
            id => client.GetUserFollowingsAsync(id, count: 10, cancellationToken: cancellationToken)
        );
        PrintCount("  用户关注", followings?.Items.Count);
    }
}
