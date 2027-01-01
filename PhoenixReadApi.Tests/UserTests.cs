using PhoenixReadApi.Tests.Common;

namespace PhoenixReadApi.Tests;

/// <summary>
/// 用户主页与用户内容列表相关测试。
/// </summary>
public sealed class UserTests
{
    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetUserProfileAsync_ByUserId()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        UserProfile profile = await SharedScenario.Client.GetUserProfileAsync(
            scenario.UserId,
            timeout.Token
        );

        await Assert.That(profile).IsNotNull();
        await Assert.That(profile.User.Id).IsEqualTo(scenario.UserId);
        await SharedScenario.AssertValidUser(profile.User);

        await Assert.That(profile.Favorites).IsNotNull();
        await SharedScenario.AssertValidUserPageInfo(profile.FavoritesPage);

        await Assert.That(profile.Likes).IsNotNull();
        await SharedScenario.AssertValidUserPageInfo(profile.LikesPage);

        await Assert.That(profile.CircleItems).IsNotNull();
        await Assert.That(profile.CirclePage).IsNotNull();

        await Assert.That(profile.Works).IsNotNull();
        await Assert.That(profile.WorksPage).IsNotNull();

        await Assert.That(profile.AvailableTabs).IsNotNull();
        foreach (UserProfileTab tab in profile.AvailableTabs)
        {
            await Assert.That(tab.Name).IsNotNull();
        }

        foreach (Drama drama in profile.Favorites)
        {
            await SharedScenario.AssertValidDrama(drama);
        }

        foreach (LikeItem item in profile.Likes)
        {
            if (item.Target.Value is Drama drama)
            {
                await SharedScenario.AssertValidDrama(drama);
            }
        }

        foreach (CircleItem item in profile.CircleItems)
        {
            await SharedScenario.AssertValidCircleItem(item);
        }

        foreach (UserWork work in profile.Works)
        {
            if (work is Drama drama)
            {
                await SharedScenario.AssertValidDrama(drama);
            }
            else if (work is UserReview review)
            {
                await Assert.That(review.Id).IsNotNull();
            }
        }
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetUserProfileAsync_ByCredit()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        UserProfile profile = await SharedScenario.Client.GetUserProfileAsync(
            scenario.Credit,
            timeout.Token
        );

        await Assert.That(profile).IsNotNull();
        await Assert.That(profile.User.Id).IsEqualTo(scenario.UserId);
        await SharedScenario.AssertValidUser(profile.User);
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetUserWorksAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        UserWorkPage worksPage = await SharedScenario.Client.GetUserWorksAsync(
            scenario.UserId,
            new UserWorksQuery { Count = 10 },
            timeout.Token
        );

        await Assert.That(worksPage).IsNotNull();
        await Assert.That(worksPage.Items).IsNotNull();
        await Assert.That(worksPage.Cursor).IsNotNull();
        await Assert.That(worksPage.Total >= 0).IsTrue();

        foreach (UserWork work in worksPage.Items)
        {
            if (work is Drama drama)
            {
                await SharedScenario.AssertValidDrama(drama);
            }
            else if (work is UserReview review)
            {
                await Assert.That(review.Id).IsNotNull();
            }
        }
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetUserCircleAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        // 使用具有红果圈的代表性演员 ID（如何聪睿 3798146916562768）
        const string actorUserId = "3798146916562768";

        CirclePage circlePage = await SharedScenario.Client.GetUserCircleAsync(
            actorUserId,
            count: 10,
            cancellationToken: timeout.Token
        );

        await Assert.That(circlePage).IsNotNull();
        await Assert.That(circlePage.Items).IsNotNull();
        await Assert.That(circlePage.Cursor).IsNotNull();

        foreach (CircleItem item in circlePage.Items)
        {
            await SharedScenario.AssertValidCircleItem(item);
        }

        Post? postItem = circlePage
            .Items.Select(static x => x.Value as Post)
            .FirstOrDefault(static x => x is not null);
        if (postItem is not null && postItem.Id.Length > 0)
        {
            Post post = await SharedScenario.Client.GetPostDetailsAsync(postItem.Id, timeout.Token);
            await SharedScenario.AssertValidCirclePost(post);

            CommentPage postComments = await SharedScenario.Client.GetCommentsAsync(
                CommentTarget.FromPost(postItem.Id),
                count: 5,
                cancellationToken: timeout.Token
            );
            await Assert.That(postComments).IsNotNull();
            await Assert.That(postComments.Items).IsNotNull();
            TestContext.Current?.OutputWriter.WriteLine(
                $"PostId={postItem.Id}, Comments={postComments.Items.Count}"
            );
            if (postComments.Items.Count > 0)
            {
                TestContext.Current?.OutputWriter.WriteLine(
                    $"First Comment: Id={postComments.Items[0].Id}, ReplyCount={postComments.Items[0].ReplyCount}, Text={postComments.Items[0].Text}"
                );
            }
        }

        ShortVideo? videoItem = circlePage
            .Items.Select(static x => x.Value as ShortVideo)
            .FirstOrDefault(static x => x is not null);
        if (videoItem is not null && videoItem.Id.Length > 0)
        {
            ShortVideo video = await SharedScenario.Client.GetShortVideoDetailsAsync(
                videoItem.Id,
                timeout.Token
            );
            await SharedScenario.AssertValidShortVideo(video);

            CommentPage videoComments = await SharedScenario.Client.GetCommentsAsync(
                CommentTarget.FromShortVideo(videoItem.Id),
                count: 5,
                cancellationToken: timeout.Token
            );
            await Assert.That(videoComments).IsNotNull();
            await Assert.That(videoComments.Items).IsNotNull();
        }
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetUserFavoritesAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        DramaPage favorites = await SharedScenario.Client.GetUserFavoritesAsync(
            scenario.UserId,
            count: 10,
            offset: 0,
            cancellationToken: timeout.Token
        );

        await Assert.That(favorites).IsNotNull();
        await Assert.That(favorites.Items).IsNotNull();
        await Assert.That(favorites.NextOffset >= 0).IsTrue();
        await Assert.That(favorites.Total >= 0).IsTrue();

        foreach (Drama drama in favorites.Items)
        {
            await SharedScenario.AssertValidDrama(drama);
        }

        if (favorites is { HasMore: true, NextOffset: > 0 })
        {
            DramaPage nextPage = await SharedScenario.Client.GetUserFavoritesAsync(
                scenario.UserId,
                count: 10,
                offset: favorites.NextOffset,
                cancellationToken: timeout.Token
            );

            await Assert.That(nextPage).IsNotNull();
            await Assert.That(nextPage.Items).IsNotNull();
        }
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetUserLikesAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        LikePage likes = await SharedScenario.Client.GetUserLikesAsync(
            scenario.UserId,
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
                await SharedScenario.AssertValidDrama(drama);
            }
        }

        if (likes is { HasMore: true, NextOffset: > 0 })
        {
            LikePage nextPage = await SharedScenario.Client.GetUserLikesAsync(
                scenario.UserId,
                count: 10,
                offset: likes.NextOffset,
                cancellationToken: timeout.Token
            );

            await Assert.That(nextPage).IsNotNull();
            await Assert.That(nextPage.Items).IsNotNull();
        }
    }

    [Test]
    public async Task TestUserProfileTabTypeEnumValues()
    {
        UserProfileTabType unknown = UserProfileTabType.Unknown;
        UserProfileTabType circle = UserProfileTabType.Circle;
        UserProfileTabType like = UserProfileTabType.Like;
        UserProfileTabType favorite = UserProfileTabType.Favorite;
        UserProfileTabType work = UserProfileTabType.Work;

        await Assert.That((int)unknown).IsEqualTo(0);
        await Assert.That((int)circle).IsEqualTo(7);
        await Assert.That((int)like).IsEqualTo(9);
        await Assert.That((int)favorite).IsEqualTo(10);
        await Assert.That((int)work).IsEqualTo(23);
    }

    [Test]
    public async Task TestGetUserProfileAsync_MapsLargeAvatarUrl()
    {
        const string smallAvatar =
            "https://p3-reading-sign.fqnovelpic.com/novel-pic/abc~tplv-s85hriknmn-jpeg-v1:144:0.heic";
        const string largeAvatar =
            "https://p3-reading-sign.fqnovelpic.com/novel-pic/abc~tplv-s85hriknmn-jpeg.jpeg";
        const string bgCover = "https://p3-reading-sign.fqnovelpic.com/tos-cn-i-1yzifmftcy/bg.heic";

        using StubHandler handler = new(req =>
        {
            string path = req.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path.StartsWith("/reading/user/profile/get/", StringComparison.Ordinal))
            {
                return JsonResponse(
                    $$$"""
                    {
                      "code": 0,
                      "data": {
                        "bg_cover": "{{{bgCover}}}",
                        "ugc_user": {
                          "base_info": {
                            "user_id": "4431495042959691",
                            "user_name": "测试演员",
                            "user_avatar": "{{{smallAvatar}}}",
                            "expand_user_avatar": "{{{largeAvatar}}}",
                            "description": "演员简介"
                          }
                        }
                      }
                    }
                    """
                );
            }

            if (path.StartsWith("/novel/commentapi/user/profile/", StringComparison.Ordinal))
            {
                return JsonResponse("""{"code":0,"data":{"tab_list":[],"data_list":[]}}""");
            }

            return JsonResponse("""{"code":0,"data":{}}""");
        });

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions { EnableNativeSignerFallback = false, RetryCount = 0 }
        );

        UserProfile profile = await client.GetUserProfileAsync("4431495042959691");
        await Assert.That(profile.User.AvatarUrl).IsEqualTo(smallAvatar);
        await Assert.That(profile.LargeAvatarUrl).IsEqualTo(largeAvatar);
        await Assert.That(profile.BackgroundCoverUrl).IsEqualTo(bgCover);
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(responder(request));
    }
}
