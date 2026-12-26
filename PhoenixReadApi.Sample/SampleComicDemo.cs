namespace PhoenixReadApi.Sample;

internal static partial class SampleSteps
{
    private const string ComicSearchKeyword = "叛逆小厨娘";

    /// <summary>演示从搜索出发获取漫画详情、话次图片列表解密与 AES-256-GCM 图片下载解密。</summary>
    public static async Task RunComicDemoAsync(SampleContext context)
    {
        PhoenixReadApiClient client = context.Client;
        CancellationToken cancellationToken = context.CancellationToken;

        Console.WriteLine();
        Console.WriteLine("=== 漫画完整流程演示（搜索 → 详情 → 话次与图片解密） ===");

        SearchPage<BookSearchItem>? search = await TryAsync("SearchBooksAsync(Comic)", () =>
            client.SearchBooksAsync(
                ComicSearchKeyword,
                count: 20,
                cancellationToken: cancellationToken
            )
        );
        Comic? matched = search
            ?.Items.Select(static item => item.Value as Comic)
            .OfType<Comic>()
            .FirstOrDefault(c =>
                c.Title.Contains(ComicSearchKeyword, StringComparison.OrdinalIgnoreCase)
            )
            ?? search
                ?.Items.Select(static item => item.Value as Comic)
                .OfType<Comic>()
                .FirstOrDefault();

        if (matched is null)
        {
            Console.WriteLine($"  未搜索到关键词“{ComicSearchKeyword}”对应的漫画。");
            return;
        }

        Console.WriteLine($"  命中漫画：《{matched.Title}》（ID：{matched.Id}）");
        ComicDetails? comic = await TryAsync("GetComicDetailsAsync", () =>
            client.GetComicDetailsAsync(matched.Id, cancellationToken)
        );
        if (comic is null || comic.Chapters.Count == 0)
        {
            return;
        }

        Console.WriteLine(
            $"  《{comic.Comic.Title}》作者：{comic.Comic.Author.Name}，共 {comic.Chapters.Count} 话"
        );
        Console.WriteLine(
            $"  推荐漫画：{comic.RecommendedComics.Count} 本，同类小说：{comic.RelatedNovels.Count} 本"
        );

        IReadOnlyDictionary<string, string>? thumbs = await TryAsync(
            "GetComicChapterThumbnailsAsync",
            () => client.GetComicChapterThumbnailsAsync(comic.Chapters, cancellationToken)
        );
        if (thumbs is not null)
        {
            Console.WriteLine($"  获取到话次缩略图：{thumbs.Count}/{comic.Chapters.Count} 张");
        }

        ComicChapterContent? chapter = await TryAsync("GetComicChapterContentAsync", () =>
            client.GetComicChapterContentAsync(comic.Comic.Id, comic.Chapters[0], cancellationToken)
        );
        if (chapter is null)
        {
            return;
        }

        Console.WriteLine(
            $"  首话《{chapter.Title}》加密：{chapter.IsEncrypted}，原图：{chapter.Images.Count} 张，缩略图：{chapter.ThumbnailImages.Count} 张"
        );

        if (chapter.ThumbnailImages.Count > 0)
        {
            ComicImage thumb = chapter.ThumbnailImages[0];
            byte[]? bytes = await TryAsync("DownloadComicImageAsync(thumb)", () =>
                client.DownloadComicImageAsync(chapter, thumb, cancellationToken)
            );
            if (bytes is not null)
            {
                string magic = Convert.ToHexStringLower(bytes.AsSpan(0, Math.Min(4, bytes.Length)));
                Console.WriteLine(
                    $"  缩略图解密成功：{bytes.Length} 字节（{thumb.Width}x{thumb.Height}，头部魔数 {magic}）"
                );
            }
        }

        if (chapter.Images.Count > 0)
        {
            ComicImage full = chapter.Images[0];
            byte[]? bytes = await TryAsync("DownloadComicImageAsync(full)", () =>
                client.DownloadComicImageAsync(chapter, full, cancellationToken)
            );
            if (bytes is not null)
            {
                string magic = Convert.ToHexStringLower(bytes.AsSpan(0, Math.Min(4, bytes.Length)));
                Console.WriteLine(
                    $"  原图解密成功：{bytes.Length} 字节（{full.Width}x{full.Height}，头部魔数 {magic}）"
                );
            }
        }
    }
}
