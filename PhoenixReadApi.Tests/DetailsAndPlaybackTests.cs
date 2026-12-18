using PhoenixReadApi.Tests.Common;

namespace PhoenixReadApi.Tests;

/// <summary>
/// 剧集详情、分集媒体播放解析与分享链接相关测试。
/// </summary>
public sealed class DetailsAndPlaybackTests
{
    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestCheckDrama7543()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        DramaDetails details = await SharedScenario.Client.GetDramaDetailsAsync(
            "7543196048185887806",
            timeout.Token
        );
        IReadOnlyList<PlaybackMedia> medias = await SharedScenario.Client.ResolveDramaMediaAsync(
            "7543196048185887806",
            details.Episodes[0].VideoId,
            timeout.Token
        );
        Console.WriteLine(
            $"[7543 MEDIA] count={medias.Count}, first: url={medias[0].Url}, height={medias[0].Height}, def={medias[0].Definition}"
        );
        await Assert.That(medias[0].Height).IsGreaterThanOrEqualTo(1080);
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetDramaDetailsAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        DramaDetails details = await SharedScenario.Client.GetDramaDetailsAsync(
            scenario.DramaId,
            timeout.Token
        );
        await Assert.That(details.Drama.Score > 0).IsTrue();

        await Assert.That(details).IsNotNull();
        await Assert.That(details.Drama.Id).IsEqualTo(scenario.DramaId);
        await SharedScenario.AssertValidDrama(details.Drama);

        await Assert.That(details.Episodes).IsNotNull();
        await Assert.That(details.Episodes.Count > 0).IsTrue();
        await Assert
            .That(
                details
                    .Episodes.Select(static episode => episode.Number)
                    .SequenceEqual(Enumerable.Range(1, details.Episodes.Count))
            )
            .IsTrue();

        foreach (Episode episode in details.Episodes)
        {
            await SharedScenario.AssertValidEpisode(episode);
        }
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestGetBatchDramaDetailsAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        // 1. 批量传入单剧集 ID，严格断言返回数量与 ID 对应
        IReadOnlyList<DramaDetails> dramas = await SharedScenario.Client.GetBatchDramaDetailsAsync(
            [scenario.DramaId],
            timeout.Token
        );
        await Assert.That(dramas).IsNotNull();
        await Assert.That(dramas.Count).IsEqualTo(1);
        await Assert.That(dramas[0].Drama.Id).IsEqualTo(scenario.DramaId);
        await SharedScenario.AssertValidDrama(dramas[0].Drama);

        // 2. 批量传入多个剧集 ID（2 部），严格断言返回数量严格等于 2 且对应
        SearchPage<Drama> search = await SharedScenario.Client.SearchDramasAsync(
            "战神",
            cancellationToken: timeout.Token
        );
        string[] multiIds = [.. search.Items.Select(d => d.Id).Where(id => id.Length > 0).Take(2)];
        if (multiIds.Length >= 2)
        {
            IReadOnlyList<DramaDetails> multiDramas =
                await SharedScenario.Client.GetBatchDramaDetailsAsync(multiIds, timeout.Token);
            await Assert.That(multiDramas).IsNotNull();
            await Assert.That(multiDramas.Count).IsEqualTo(multiIds.Length);
            for (int i = 0; i < multiIds.Length; i++)
            {
                await Assert.That(multiDramas[i].Drama.Id).IsEqualTo(multiIds[i]);
            }
        }

        // 3. 测试空集合输入
        IReadOnlyList<DramaDetails> emptyResult =
            await SharedScenario.Client.GetBatchDramaDetailsAsync([], timeout.Token);
        await Assert.That(emptyResult).IsNotNull();
        await Assert.That(emptyResult.Count).IsEqualTo(0);
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestResolveMediaAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        IReadOnlyList<PlaybackMedia> medias = await SharedScenario.Client.ResolveDramaMediaAsync(
            scenario.DramaId,
            scenario.Episode.VideoId,
            timeout.Token
        );

        await Assert.That(medias).IsNotNull();
        await Assert.That(medias.Count > 0).IsTrue();
        foreach (PlaybackMedia media in medias)
        {
            await SharedScenario.AssertValidPlaybackMedia(media);
        }
        await Assert.That(medias[0].Height).IsGreaterThanOrEqualTo(1080);
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestCreateShareLinkAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();
        TestDramaScenario scenario = await SharedScenario.GetScenarioAsync(timeout.Token);

        ShareLink link = await SharedScenario.Client.CreateShareLinkAsync(
            ShareTarget.FromDrama(scenario.DramaId, scenario.Episode.VideoId),
            timeout.Token
        );

        await Assert.That(link).IsNotNull();
        await Assert.That(link.Url).IsNotNull();
        await Assert.That(link.ShortUrl).IsNotNull();
        await Assert.That(link.Title).IsNotNull();
    }

    [Test]
    public async Task TestResolveShareLinkAsync()
    {
        const string sampleUrl =
            "https://example.com/share?series_id=74123456789&item_id=74987654321";
        ShareLinkTarget? resolved = await SharedScenario.Client.ResolveShareLinkAsync(sampleUrl);

        await Assert.That(resolved).IsNotNull();
        DramaShareTarget? drama = resolved!.Value.Value as DramaShareTarget;
        await Assert.That(drama).IsNotNull();
        await Assert.That(drama!.DramaId).IsEqualTo("74123456789");
        await Assert.That(drama.VideoId).IsEqualTo("74987654321");

        // 测试不包含参数的普通链接
        const string plainUrl = "https://example.com/drama";
        ShareLinkTarget? plainResolved = await SharedScenario.Client.ResolveShareLinkAsync(
            plainUrl
        );
        await Assert.That(plainResolved).IsNull();
    }
}
