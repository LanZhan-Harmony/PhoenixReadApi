namespace PhoenixReadApi.Sample;

internal static partial class SampleSteps
{
    private const string NovelSearchKeyword = "关于南朝贵公子是我冒充的这回事";

    /// <summary>演示从搜索出发获取小说详情、单章正文解密与批量正文解密。</summary>
    public static async Task RunNovelDemoAsync(SampleContext context)
    {
        PhoenixReadApiClient client = context.Client;
        CancellationToken cancellationToken = context.CancellationToken;

        Console.WriteLine();
        Console.WriteLine("=== 小说完整流程演示（搜索 → 详情 → 正文解密） ===");

        SearchPage<BookSearchItem>? search = await TryAsync("SearchBooksAsync(Novel)", () =>
            client.SearchBooksAsync(
                NovelSearchKeyword,
                count: 20,
                cancellationToken: cancellationToken
            )
        );
        Novel? matched = search
            ?.Items.Select(static item => item.Value as Novel)
            .OfType<Novel>()
            .FirstOrDefault(n =>
                n.Title.Contains(NovelSearchKeyword, StringComparison.OrdinalIgnoreCase)
            )
            ?? search
                ?.Items.Select(static item => item.Value as Novel)
                .OfType<Novel>()
                .FirstOrDefault();

        if (matched is null)
        {
            Console.WriteLine($"  未搜索到关键词“{NovelSearchKeyword}”对应的小说。");
            return;
        }

        Console.WriteLine($"  命中小说：《{matched.Title}》（ID：{matched.Id}）");
        NovelDetails? novel = await TryAsync("GetNovelDetailsAsync", () =>
            client.GetNovelDetailsAsync(matched.Id, cancellationToken)
        );
        if (novel is null || novel.Chapters.Count == 0)
        {
            return;
        }

        Console.WriteLine(
            $"  《{novel.Novel.Title}》作者：{novel.Novel.Author.Name}，共 {novel.Chapters.Count} 章"
        );

        NovelPage? sameAuthor = await TryAsync("GetNovelSameAuthorNovelsAsync", () =>
            client.GetNovelSameAuthorNovelsAsync(
                novel.Novel.Id,
                cancellationToken: cancellationToken
            )
        );
        NovelPage? sameCopyrightOwner = await TryAsync(
            "GetNovelSameCopyrightOwnerNovelsAsync",
            () =>
                client.GetNovelSameCopyrightOwnerNovelsAsync(
                    novel.Novel.Id,
                    cancellationToken: cancellationToken
                )
        );
        IReadOnlyList<Novel>? related = await TryAsync("GetNovelRelatedNovelsAsync", () =>
            client.GetNovelRelatedNovelsAsync(novel.Novel.Id, cancellationToken)
        );
        IReadOnlyList<NovelAdaptationItem>? adaptations = await TryAsync(
            "GetNovelAdaptationsAsync",
            () => client.GetNovelAdaptationsAsync(novel.Novel.Id, cancellationToken)
        );
        Console.WriteLine(
            $"  同作者：{sameAuthor?.Items.Count ?? 0} 本（HasMore={sameAuthor?.HasMore ?? false}），同版权方：{sameCopyrightOwner?.Items.Count ?? 0} 本（{sameCopyrightOwner?.Name}），还在读：{related?.Count ?? 0} 本，改编作品：{adaptations?.Count ?? 0} 部"
        );

        NovelChapter firstChapter = novel.Chapters[0];
        NovelChapterContent? firstContent = await TryAsync("GetNovelChapterContentAsync", () =>
            client.GetNovelChapterContentAsync(novel.Novel.Id, firstChapter, cancellationToken)
        );
        if (firstContent is not null)
        {
            string preview =
                firstContent.Content.Length > 100
                    ? firstContent.Content[..100]
                    : firstContent.Content;
            Console.WriteLine(
                $"  首章《{firstContent.Title}》段落：{firstContent.ParagraphCount}，正文长度：{firstContent.Content.Length}"
            );
            Console.WriteLine($"  预览：{preview.Replace("\n", " / ")}");
        }

        // 适当间隔，避免紧贴连发触发 batch_full/v 服务端短窗口频控。
        NovelChapter[] nextChapters = [.. novel.Chapters.Skip(1).Take(3)];
        if (nextChapters.Length > 0)
        {
            await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
            IReadOnlyList<NovelChapterContent>? batch = await TryAsync(
                "GetBatchNovelChapterContentsAsync",
                () =>
                    client.GetBatchNovelChapterContentsAsync(
                        novel.Novel.Id,
                        nextChapters,
                        cancellationToken
                    )
            );
            Console.WriteLine($"  批量获取：{batch?.Count ?? 0}/{nextChapters.Length} 章");
            foreach (NovelChapterContent item in batch ?? [])
            {
                Console.WriteLine($"    - 《{item.Title}》（{item.Content.Length} 字）");
            }
        }
    }
}
