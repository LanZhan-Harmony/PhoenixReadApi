namespace PhoenixReadApi.Sample;

internal static partial class SampleSteps
{
    public static async Task RunUserRelatedAsync(SampleContext context)
    {
        PhoenixReadApiClient client = context.Client;
        CancellationToken cancellationToken = context.CancellationToken;

        context.History = await TryAsync("GetDramaHistoryAsync", () =>
            client.GetDramaHistoryAsync(cancellationToken: cancellationToken)
        );
        PrintCount("  历史", context.History?.Items.Count);

        context.Favorites = await TryAsync("GetDramaFavoritesAsync", () =>
            client.GetDramaFavoritesAsync(cancellationToken)
        );
        PrintCount("  短剧收藏", context.Favorites?.Count);

        context.Likes = await TryAsync("GetLikesAsync", () =>
            client.GetLikesAsync(cancellationToken: cancellationToken)
        );
        PrintCount("  点赞条目", context.Likes?.Items.Count);

        ReservationPage? pendingReservations = await TryAsync("GetPendingReservationsAsync", () =>
            client.GetPendingReservationsAsync(cancellationToken: cancellationToken)
        );
        PrintCount("  未上线的预约", pendingReservations?.Items.Count);

        ReservationPage? availableReservations = await TryAsync(
            "GetAvailableReservationsAsync",
            () => client.GetAvailableReservationsAsync(cancellationToken: cancellationToken)
        );
        PrintCount("  已上线的预约", availableReservations?.Items.Count);

        ReservationPage? upcomingReservations = await TryAsync("GetUpcomingReservationsAsync", () =>
            client.GetUpcomingReservationsAsync(cancellationToken: cancellationToken)
        );
        PrintCount("  可预约新剧", upcomingReservations?.Items.Count);

        FollowUpdatePage? followUpdates = await TryAsync("GetFollowUpdatesAsync", () =>
            client.GetFollowUpdatesAsync(cursor: "", count: 5, cancellationToken: cancellationToken)
        );
        PrintCount("  追更短剧", followUpdates?.Items.Count);

        NoticePage? notices = await TryAsync("GetNoticesAsync", () =>
            client.GetNoticesAsync(cancellationToken: cancellationToken)
        );
        Console.WriteLine(
            $"  通知中心: {notices?.Items.Count ?? 0} 条，未读 {notices?.UnreadCount ?? 0} 条"
        );

        string sampleActorId = "3974078057440443"; // 黄彦恺
        UserProfile? actorProfile = await TryAsync("GetUserProfileAsync", () =>
            client.GetUserProfileAsync(sampleActorId, cancellationToken)
        );
        if (actorProfile is not null)
        {
            Console.WriteLine(
                $"  演职人员主页: {actorProfile.User.Name} ({string.Join(" | ", actorProfile.CreatorRoles)})"
            );
            Console.WriteLine(
                $"    红果号: {actorProfile.HongguoId}, 蓝V: {actorProfile.IsVerified}, 粉丝: {actorProfile.FollowerCount}, 获赞: {actorProfile.LikeCount}"
            );
            Console.WriteLine($"    首屏作品数: {actorProfile.Works.Count}");
        }
        UserWorkPage? reservationWorks = await TryWhenIdAsync(
            "GetUserWorksAsync(Reservation)",
            sampleActorId,
            id =>
                client.GetUserWorksAsync(
                    id,
                    new UserWorksQuery { SubTab = UserWorkSubTab.Reservation, Count = 10 },
                    cancellationToken
                )
        );
        PrintCount("  演员作品(预约)", reservationWorks?.Items.Count);
        if (reservationWorks?.Items is { Count: > 0 })
        {
            foreach (UserWork work in reservationWorks.Items)
            {
                if (work is Drama drama)
                {
                    Console.WriteLine(
                        $"    待播剧: 《{drama.Title}》上线={drama.OnlineDate} 状态={drama.Status} 预约人数={drama.FavoriteCount} 标签=[{string.Join(",", drama.Tags)}]"
                    );
                }
            }
        }

        UserWorkPage? reviewWorks = await TryWhenIdAsync(
            "GetUserWorksAsync(Review)",
            sampleActorId,
            id =>
                client.GetUserWorksAsync(
                    id,
                    new UserWorksQuery { SubTab = UserWorkSubTab.Review, Count = 10 },
                    cancellationToken
                )
        );
        PrintCount("  演员作品(剧评)", reviewWorks?.Items.Count);
        if (reviewWorks?.Items is { Count: > 0 })
        {
            foreach (UserWork work in reviewWorks.Items)
            {
                if (work is UserReview review)
                {
                    Console.WriteLine(
                        $"    剧评: 《{review.Drama.Title}》评分={review.Rating}分 ({review.RatingText}) 点赞={review.LikeCount}"
                    );
                }
            }
        }
    }
}
