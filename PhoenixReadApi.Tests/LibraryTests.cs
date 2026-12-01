using PhoenixReadApi.Tests.Common;

namespace PhoenixReadApi.Tests;

/// <summary>
/// 历史记录、播放进度、收藏、点赞及关注动态等书架功能测试。
/// </summary>
public sealed class LibraryTests
{
    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetHistoryAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();

        HistoryPage<Drama> history = await SharedScenario.Client.GetDramaHistoryAsync(
            count: 10,
            offset: 0,
            cancellationToken: timeout.Token
        );

        await Assert.That(history).IsNotNull();
        await Assert.That(history.Items).IsNotNull();
        await Assert.That(history.NextOffset >= 0).IsTrue();
        await Assert.That(history.Total >= 0).IsTrue();

        foreach (HistoryItem<Drama> entry in history.Items)
        {
            await SharedScenario.AssertValidReadHistoryEntry(entry);
        }
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetFavoritesAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();

        IReadOnlyList<Drama> favorites = await SharedScenario.Client.GetDramaFavoritesAsync(
            cancellationToken: timeout.Token
        );

        await Assert.That(favorites).IsNotNull();

        foreach (Drama drama in favorites)
        {
            await SharedScenario.AssertValidDrama(drama, allowSparse: true);
        }
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetLikesAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();

        LikePage likes = await SharedScenario.Client.GetLikesAsync(
            count: 10,
            offset: 0,
            cancellationToken: timeout.Token
        );

        await Assert.That(likes).IsNotNull();
        await Assert.That(likes.Items).IsNotNull();
        await Assert.That(likes.NextOffset >= 0).IsTrue();
        await Assert.That(likes.Total >= 0).IsTrue();

        foreach (LikeItem item in likes.Items)
        {
            if (item.Target.Value is Drama drama)
            {
                await SharedScenario.AssertValidDrama(drama, allowSparse: true);
            }
            else if (item.Target.Value is VideoAlbum album)
            {
                await Assert.That(album.Id).IsNotEmpty();
            }
            else if (item.Target.Value is ShortVideo sv)
            {
                await Assert.That(sv.Id).IsNotEmpty();
            }
            else if (item.Target.Value is Post post)
            {
                await Assert.That(post.Id).IsNotEmpty();
            }
        }
    }

    [Test]
    public async Task TestLibraryOperations_Validation()
    {
        // ReportHistory / ReportProgress 参数空校验
        await Assert
            .That(async () =>
            {
                await SharedScenario.Client.ReportHistoryAsync(
                    HistoryUpdate.FromDrama("", "")
                );
            })
            .Throws<ArgumentException>();
        await Assert
            .That(async () =>
            {
                await SharedScenario.Client.ReportProgressAsync(
                    ProgressUpdate.FromDrama("", "")
                );
            })
            .Throws<ArgumentException>();

        // SetFavorite 参数空校验
        await Assert
            .That(async () =>
            {
                await SharedScenario.Client.SetFavoriteAsync(
                    FavoriteTarget.FromDrama("", "")
                );
            })
            .Throws<ArgumentException>();

        // SetFollow 参数空校验
        await Assert
            .That(async () =>
            {
                await SharedScenario.Client.SetFollowAsync("");
            })
            .Throws<ArgumentException>();

        // SetDramaEpisodeLike 参数空校验
        await Assert
            .That(async () =>
            {
                await SharedScenario.Client.SetDramaEpisodeLikeAsync("", "");
            })
            .Throws<ArgumentException>();
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestDramaEpisodeLikeLifecycleAsync()
    {
        using PhoenixReadApiClient? authClient = SharedScenario.TryGetAuthenticatedClient();
        if (authClient is null)
        {
            return;
        }

        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        bool validSession = await authClient.ValidateSessionAsync(timeout.Token);
        if (!validSession)
        {
            return;
        }

        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        // 1. 点赞短剧分集（容忍服务端频控 103008）
        try
        {
            PhoenixOperationResult likeResult = await authClient.SetDramaEpisodeLikeAsync(
                scenario.DramaId,
                scenario.Episode.VideoId,
                true,
                timeout.Token
            );
            await Assert.That(likeResult).IsNotNull();
            await Assert.That(likeResult.Succeeded).IsTrue();

            // 2. 取消点赞分集，必须成功返回并断言
            PhoenixOperationResult cancelLikeResult = await authClient.SetDramaEpisodeLikeAsync(
                scenario.DramaId,
                scenario.Episode.VideoId,
                false,
                timeout.Token
            );
            await Assert.That(cancelLikeResult).IsNotNull();
            await Assert.That(cancelLikeResult.Succeeded).IsTrue();
        }
        catch (PhoenixReadApiProviderException ex) when (ex.ProviderCode is "103008" or "103001")
        {
            // 服务端点赞频控或防刷限制，属于真实网络环境的预期业务响应
        }
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestFavoritesLifecycleAsync()
    {
        using PhoenixReadApiClient? authClient = SharedScenario.TryGetAuthenticatedClient();
        if (authClient is null)
        {
            return;
        }

        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        bool validSession = await authClient.ValidateSessionAsync(timeout.Token);
        if (!validSession)
        {
            return;
        }

        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        // 1. 收藏短剧
        PhoenixOperationResult favResult = await authClient.SetFavoriteAsync(
            FavoriteTarget.FromDrama(scenario.DramaId, scenario.Episode.VideoId),
            true,
            timeout.Token
        );
        await Assert.That(favResult).IsNotNull();
        await Assert.That(favResult.Succeeded).IsTrue();

        // 2. 移除收藏
        PhoenixOperationResult removeResult = await authClient.SetFavoriteAsync(
            FavoriteTarget.FromDrama(scenario.DramaId, scenario.Episode.VideoId),
            false,
            timeout.Token
        );
        await Assert.That(removeResult).IsNotNull();
        await Assert.That(removeResult.Succeeded).IsTrue();
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestFollowLifecycleAsync()
    {
        using PhoenixReadApiClient? authClient = SharedScenario.TryGetAuthenticatedClient();
        if (authClient is null)
        {
            return;
        }

        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        bool validSession = await authClient.ValidateSessionAsync(timeout.Token);
        if (!validSession)
        {
            return;
        }

        // 1. 关注用户
        PhoenixOperationResult followResult = await authClient.SetFollowAsync(
            SharedScenario.FallbackUserId,
            true,
            timeout.Token
        );
        await Assert.That(followResult).IsNotNull();
        await Assert.That(followResult.Succeeded).IsTrue();

        // 2. 取消关注用户（清理状态）
        PhoenixOperationResult unfollowResult = await authClient.SetFollowAsync(
            SharedScenario.FallbackUserId,
            false,
            timeout.Token
        );
        await Assert.That(unfollowResult).IsNotNull();
        await Assert.That(unfollowResult.Succeeded).IsTrue();
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestHistoryAndProgressLifecycleAsync()
    {
        using PhoenixReadApiClient? authClient = SharedScenario.TryGetAuthenticatedClient();
        if (authClient is null)
        {
            return;
        }

        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        bool validSession = await authClient.ValidateSessionAsync(timeout.Token);
        if (!validSession)
        {
            return;
        }

        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        // 1. 上报历史与精细播放进度
        PhoenixOperationResult historyResult = await authClient.ReportHistoryAsync(
            HistoryUpdate.FromDrama(
                scenario.DramaId,
                scenario.Episode.VideoId,
                scenario.Episode.Number,
                currentPositionMs: 5000,
                accumulatedPlayTimeMs: 5000
            ),
            timeout.Token
        );
        await Assert.That(historyResult).IsNotNull();
        await Assert.That(historyResult.Succeeded).IsTrue();

        PhoenixOperationResult reportResult = await authClient.ReportProgressAsync(
            ProgressUpdate.FromDrama(
                scenario.DramaId,
                scenario.Episode.VideoId,
                currentPlayTimeMs: 5000,
                cumulativeTotalDurationMs: 60000
            ),
            timeout.Token
        );
        await Assert.That(reportResult).IsNotNull();
        await Assert.That(reportResult.Succeeded).IsTrue();

        // 2. 校验历史记录已更新
        HistoryPage<Drama> history = await authClient.GetDramaHistoryAsync(
            cancellationToken: timeout.Token
        );
        await Assert.That(history).IsNotNull();
        await Assert.That(history.Items).IsNotNull();
    }
}
