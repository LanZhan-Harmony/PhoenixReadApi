using PhoenixReadApi.Internal.Contracts.App.Library;
using PhoenixReadApi.Internal.Features.Library;
using PhoenixReadApi.Internal.Features.Search;
using PhoenixReadApi.Internal.Infrastructure.Crypto;
using PhoenixReadApi.Internal.Infrastructure.Http;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Tests;

public sealed class AllocationRegressionTests
{
    [Test]
    public async Task SearchKeepsTiesAndOrdersOnlyMatchingSeasons()
    {
        List<Drama> dramas =
        [
            new() { Id = "a", Title = "春天第三季" },
            new() { Id = "b", Title = "春天特别篇" },
            new() { Id = "c", Title = "春天第２季" },
            new() { Id = "d", Title = "春天第一部" },
            new() { Id = "e", Title = "春天 第二季" },
            new() { Id = "f", Title = "春 天！" },
            new() { Id = "g", Title = "期待春天" },
        ];
        SearchService.SortSearchDramas(dramas, "春天");
        await Assert.That(string.Concat(dramas.Select(d => d.Id))).IsEqualTo("fcbedag");

        List<Drama> ties = Enumerable
            .Range(0, 48)
            .Select(i => new Drama { Id = i.ToString(), Title = $"剧集 {i}" })
            .ToList();
        Drama[] original = [.. ties];
        SearchService.SortSearchDramas(ties, "无匹配");
        await Assert.That(ties.SequenceEqual(original)).IsTrue();
    }

    [Test]
    public async Task SearchNormalizesUnicodeAndMatchesAllWords()
    {
        List<Drama> dramas =
        [
            new() { Id = "a", Title = "其他" },
            new() { Id = "b", Title = "山与海𐐨" },
            new() { Id = "c", Title = "𐐀，山" },
            new() { Id = "d", Title = "前传𐐨山" },
            new() { Id = "e", Title = "𐐨 山 之后" },
        ];
        SearchService.SortSearchDramas(dramas, "𐐀 山");
        await Assert.That(string.Concat(dramas.Select(d => d.Id))).IsEqualTo("cedba");
    }

    [Test]
    public async Task ChapterPreservesEntitiesAndMixedLineBreaks()
    {
        const string html =
            "<head>hidden</head><p>  春 &amp; 夏&nbsp;</p>\r\n\r"
            + "<script>hidden</script> 秋&#13;&#10; 冬 \r末尾<br/>   ";
        await Assert
            .That(BookContentCipher.ExtractPlainText(html))
            .IsEqualTo("春 & 夏\n秋\n冬\n末尾");
        await Assert.That(BookContentCipher.ExtractPlainText(" \r&nbsp;<br/> ")).IsEqualTo("");
    }

    [Test]
    public async Task TextNormalizationPreservesCleanInstancesAndSeparators()
    {
        string clean = new('文', 40);
        await Assert.That(ReferenceEquals(clean, ValueNormalizer.SanitizeText(clean))).IsTrue();
        await Assert
            .That(ValueNormalizer.SanitizeText("\0 \t甲\n乙\u2028丙\u2029丁\r\0"))
            .IsEqualTo("甲 乙 丙 丁");
        await Assert.That(ValueNormalizer.SanitizeText("\0\t\u2029")).IsEqualTo("");
        await Assert
            .That(ValueNormalizer.NovelStatus("  完结\t").Status)
            .IsEqualTo(ReleaseStatus.Completed);
        await Assert.That(ValueNormalizer.Score(" 8.7 ")).IsEqualTo(8.7);
        await Assert.That(ValueNormalizer.Heat("\t热度 1.2万 ")).IsEqualTo(12_000L);
    }

    [Test]
    public async Task ReservationsKeepTagAndTrailerOrder()
    {
        ReservationPage page = ReservationService.MapReservations(
            new AppReservationData
            {
                SubscribeItems =
                [
                    new()
                    {
                        Categories = [" 爱情 ", "爱情", "", "剧情"],
                        Schema = "app://play?x&BOOK_ID=12%2C%2034%2C12%2Cbad%2C,56&book_id=9",
                    },
                ],
            }
        );
        await Assert.That(string.Join(',', page.Items.Single().Tags)).IsEqualTo("爱情,剧情");
        await Assert
            .That(string.Join(',', page.Items.Single().TrailerVideoIds))
            .IsEqualTo("12,34,56");
    }

    [Test]
    public async Task UriPreservesDuplicateParametersAndLiteralAsterisk()
    {
        Uri uri = HttpUriHelper.CreateRawUri(
            new Uri("https://example.invalid/"),
            "/api",
            [new("q", "a+b *"), new("q", "&"), new("x", "")]
        );
        await Assert
            .That(uri.AbsoluteUri)
            .IsEqualTo("https://example.invalid/api?q=a%2Bb%20*&q=%26&x=");
    }

    [Test]
    public async Task WebCookieCacheReflectsUpdatesRemovalAndLogout()
    {
        PhoenixReadSessionStore store = new(new PhoenixReadApiOptions());
        SetTheme("light");
        string? first = ReadTheme();
        SetTheme("light");
        await Assert.That(first is not null && ReferenceEquals(first, ReadTheme())).IsTrue();
        SetTheme("dark");
        await Assert.That(ReadTheme() == "theme=dark").IsTrue();
        SetTheme("");
        await Assert.That(ReadTheme() is null).IsTrue();
        SetTheme("light");
        store.ClearSession();
        await Assert.That(ReadTheme() is null).IsTrue();

        void SetTheme(string theme)
        {
            using HttpResponseMessage response = new();
            response.Headers.TryAddWithoutValidation("Set-Cookie", "theme=" + theme + "; Path=/");
            store.CaptureWebSession(response);
        }

        string? ReadTheme()
        {
            using HttpRequestMessage request = new();
            store.ApplyWebSession(request);
            return request.Headers.TryGetValues("Cookie", out var values) ? values.Single() : null;
        }
    }

    [Test]
    public async Task ResponseHandlesShortReadsIncorrectLengthsAndExactLimit()
    {
        byte[] payload = new byte[70_000];
        new Random(123).NextBytes(payload);
        foreach (long? declared in new long?[] { null, 0, 15, 70_000, 70_100, long.MaxValue })
        {
            using HttpResponseMessage response = Response(payload, declared);
            int limit = declared == 70_100 ? 70_100 : payload.Length;
            byte[] result = await ResponseReader.ReadBytesAsync(response, limit, default);
            await Assert.That(result.SequenceEqual(payload)).IsTrue();
        }

        using HttpResponseMessage empty = Response([], null);
        await Assert
            .That((await ResponseReader.ReadBytesAsync(empty, 0, default)).Length)
            .IsEqualTo(0);
    }

    [Test]
    public async Task ResponseEnforcesLimitAndPropagatesFailureAndCancellation()
    {
        using HttpResponseMessage oversized = Response(new byte[40_001], 16);
        await Assert.ThrowsAsync<PhoenixReadApiResponseException>(() =>
            ResponseReader.ReadBytesAsync(oversized, 40_000, default)
        );
        using HttpResponseMessage failed = Response(new byte[55_000], null, failAfter: 38_000);
        await Assert.ThrowsAsync<IOException>(() =>
            ResponseReader.ReadBytesAsync(failed, 55_000, default)
        );
        using CancellationTokenSource source = new();
        using HttpResponseMessage canceled = Response(new byte[55_000], null, cancel: source);
        try
        {
            await ResponseReader.ReadBytesAsync(canceled, 55_000, source.Token);
            throw new InvalidOperationException("预期读取被取消。");
        }
        catch (OperationCanceledException exception)
        {
            await Assert.That(exception.CancellationToken == source.Token).IsTrue();
        }
    }

    private static HttpResponseMessage Response(
        byte[] data,
        long? declared,
        int failAfter = int.MaxValue,
        CancellationTokenSource? cancel = null
    )
    {
        StreamContent content = new(new ShortReadStream(data, failAfter, cancel));
        content.Headers.ContentLength = declared;
        return new HttpResponseMessage { Content = content };
    }

    private sealed class ShortReadStream(
        byte[] data,
        int failAfter,
        CancellationTokenSource? cancel
    ) : MemoryStream(data)
    {
        public override bool CanSeek => false;

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            if (Position >= failAfter)
            {
                throw new IOException("模拟读取中断。");
            }
            if (Position >= 35_000)
            {
                cancel?.Cancel();
            }
            cancellationToken.ThrowIfCancellationRequested();
            return base.ReadAsync(buffer[..Math.Min(713, buffer.Length)], cancellationToken);
        }
    }
}
