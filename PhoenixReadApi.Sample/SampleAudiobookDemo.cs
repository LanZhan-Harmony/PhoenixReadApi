namespace PhoenixReadApi.Sample;

internal static partial class SampleSteps
{
    private const string AiAudiobookSearchKeyword = "请君入我怀";
    private const string HumanAudiobookSearchKeyword = "逢灯纪";

    /// <summary>演示从搜索出发分别体验 AI 智能朗读与真人讲书（含音色列表、时间轴与相关推荐）。</summary>
    public static async Task RunAudiobookDemoAsync(SampleContext context)
    {
        Console.WriteLine();
        Console.WriteLine("=== 听书完整流程演示（搜索 → 音色列表 → 播放解析 → 时间轴 → 推荐） ===");

        await RunAiAudiobookFlowAsync(context);
        await RunHumanAudiobookFlowAsync(context);
    }

    private static async Task RunAiAudiobookFlowAsync(SampleContext context)
    {
        PhoenixReadApiClient client = context.Client;
        CancellationToken cancellationToken = context.CancellationToken;

        Console.WriteLine("--- [AI 智能朗读] ---");
        AudiobookDetails? aiBook = await FindAudiobookDetailsAsync(
            client,
            AiAudiobookSearchKeyword,
            wantHumanNarrated: false,
            cancellationToken
        );
        if (aiBook is null || aiBook.Chapters.Count == 0)
        {
            Console.WriteLine($"  未搜索到关键词“{AiAudiobookSearchKeyword}”对应的 AI 听书。");
            return;
        }

        AudiobookRecommendations? aiRecommendations = await TryAsync(
            "GetAudiobookRecommendationsAsync(AI)",
            () => client.GetAudiobookRecommendationsAsync(aiBook.Audiobook.Id, cancellationToken)
        );
        Console.WriteLine(
            $"  《{aiBook.Audiobook.Title}》支持TTS：{aiBook.Audiobook.SupportsTextToSpeech}，可用音色数：{aiBook.Audiobook.ToneIds.Count}，大家在听：{aiRecommendations?.RecommendedAudiobooks.Count ?? 0}"
        );

        AudiobookChapter targetChapter = aiBook.Chapters.FirstOrDefault(static c =>
            c.Title.Contains("第8章", StringComparison.Ordinal)
        ) ?? aiBook.Chapters[0];

        // 先获取章节级音色字典，让用户直观了解有哪些 toneId 可选
        IReadOnlyList<AudiobookChapterTones>? chapterTones = await TryAsync(
            "GetBatchAudiobookTonesAsync(AI)",
            () => client.GetBatchAudiobookTonesAsync([targetChapter.Id], cancellationToken)
        );
        AudiobookChapterTones? firstTones = chapterTones?.FirstOrDefault();
        if (firstTones is { Tones.Count: > 0 })
        {
            Console.WriteLine(
                $"  可用音色：在线 {firstTones.Tones.Count} 个，离线 {firstTones.OfflineTones.Count} 个"
            );
            foreach (AudiobookTone tone in firstTones.Tones.Take(5))
            {
                Console.WriteLine(
                    $"    - toneId={tone.Id}：{tone.Name} ({tone.Gender}, {tone.Duration.TotalMilliseconds:F0} ms)"
                );
            }
        }

        int toneId = firstTones?.Tones.FirstOrDefault()?.Id
            ?? aiBook.Audiobook.ToneIds.FirstOrDefault();
        Console.WriteLine($"  选用 toneId={toneId} 解析音频与时间轴");

        AudiobookMedia? aiMedia = await TryAsync("ResolveAudiobookMediaAsync(AI)", () =>
            client.ResolveAudiobookMediaAsync(
                aiBook.Audiobook.Id,
                targetChapter,
                toneId,
                cancellationToken
            )
        );
        if (aiMedia is not null)
        {
            Console.WriteLine(
                $"  音频：{aiMedia.Container}/{aiMedia.Codec} {aiMedia.SampleRate}Hz 档位={aiMedia.Quality} 时长={aiMedia.Duration.TotalSeconds:F1}s 加密={aiMedia.IsEncrypted}"
            );
        }

        IReadOnlyList<AudiobookTimepoint>? timepoints = await TryAsync(
            "GetAudiobookTimepointsAsync(AI)",
            () =>
                client.GetAudiobookTimepointsAsync(
                    aiBook.Audiobook.Id,
                    targetChapter,
                    toneId,
                    cancellationToken
                )
        );
        if (timepoints is { Count: > 0 })
        {
            AudiobookTimepoint firstPoint = timepoints[0];
            Console.WriteLine(
                $"  时间轴：{timepoints.Count} 条，首条 IsTitle={firstPoint.IsTitle} ({firstPoint.StartOffsetMs}~{firstPoint.EndOffsetMs} ms)"
            );
            if (aiMedia is not null && !string.IsNullOrEmpty(aiMedia.AudioResourceId))
            {
                Console.WriteLine(
                    $"  音频资源 AudioResourceId：{aiMedia.AudioResourceId}（可用于校验时间轴一致性）"
                );
            }
        }
    }

    private static async Task RunHumanAudiobookFlowAsync(SampleContext context)
    {
        PhoenixReadApiClient client = context.Client;
        CancellationToken cancellationToken = context.CancellationToken;

        Console.WriteLine("--- [真人讲书 + 主播其他书籍 + 关联原著音色字典] ---");
        AudiobookDetails? humanBook = await FindAudiobookDetailsAsync(
            client,
            HumanAudiobookSearchKeyword,
            wantHumanNarrated: true,
            cancellationToken
        );
        if (humanBook is null || humanBook.Chapters.Count == 0)
        {
            Console.WriteLine($"  未搜索到关键词“{HumanAudiobookSearchKeyword}”对应的真人讲书。");
            return;
        }

        AudiobookRecommendations? humanRecommendations = await TryAsync(
            "GetAudiobookRecommendationsAsync(Human)",
            () => client.GetAudiobookRecommendationsAsync(humanBook.Audiobook.Id, cancellationToken)
        );
        Console.WriteLine(
            $"  《{humanBook.Audiobook.Title}》ID={humanBook.Audiobook.Id}，支持TTS：{humanBook.Audiobook.SupportsTextToSpeech}，原著 ID：{humanBook.Audiobook.SourceNovelId}"
        );
        Console.WriteLine(
            $"  主播其他书籍：{humanRecommendations?.NarratorOtherAudiobooks.Count ?? 0} 本，大家在听：{humanRecommendations?.RecommendedAudiobooks.Count ?? 0} 本"
        );

        AudiobookMedia? humanMedia = await TryAsync("ResolveAudiobookMediaAsync(Human)", () =>
            client.ResolveAudiobookMediaAsync(
                humanBook.Audiobook.Id,
                humanBook.Chapters[0],
                toneId: 0,
                cancellationToken
            )
        );
        if (humanMedia is not null)
        {
            Console.WriteLine(
                $"  音频：{humanMedia.Container}/{humanMedia.Codec} {humanMedia.SampleRate}Hz 档位={humanMedia.Quality} 时长={humanMedia.Duration.TotalSeconds:F1}s 加密={humanMedia.IsEncrypted}"
            );
        }

        IReadOnlyList<AudiobookTimepoint>? humanPoints = await TryAsync(
            "GetAudiobookTimepointsAsync(Human)",
            () =>
                client.GetAudiobookTimepointsAsync(
                    humanBook.Audiobook.Id,
                    humanBook.Chapters[0],
                    toneId: 0,
                    cancellationToken
                )
        );
        Console.WriteLine($"  时间轴条数：{humanPoints?.Count ?? 0}（真人讲书预期为 0）");

        if (!string.IsNullOrWhiteSpace(humanBook.Audiobook.SourceNovelId))
        {
            NovelDetails? relatedNovel = await TryAsync("GetNovelDetailsAsync(Related)", () =>
                client.GetNovelDetailsAsync(humanBook.Audiobook.SourceNovelId, cancellationToken)
            );
            if (relatedNovel is { Chapters.Count: > 0 })
            {
                IReadOnlyList<AudiobookChapterTones>? chapterTones = await TryAsync(
                    "GetBatchAudiobookTonesAsync(RelatedNovel)",
                    () =>
                        client.GetBatchAudiobookTonesAsync(
                            relatedNovel.Chapters.Take(2).Select(static c => c.Id),
                            cancellationToken
                        )
                );
                AudiobookChapterTones? first = chapterTones?.FirstOrDefault();
                if (first is not null)
                {
                    Console.WriteLine(
                        $"  原著章节可用 AI 音色：在线 {first.Tones.Count} 个，离线 {first.OfflineTones.Count} 个"
                    );
                    foreach (AudiobookTone tone in first.Tones.Take(5))
                    {
                        Console.WriteLine(
                            $"    - toneId={tone.Id}：{tone.Name} ({tone.Gender}, {tone.Duration.TotalMilliseconds:F0} ms)"
                        );
                    }
                }
            }
        }
    }

    private static async Task<AudiobookDetails?> FindAudiobookDetailsAsync(
        PhoenixReadApiClient client,
        string keyword,
        bool wantHumanNarrated,
        CancellationToken cancellationToken
    )
    {
        SearchPage<Audiobook>? search = await TryAsync($"SearchAudiobooksAsync({keyword})", () =>
            client.SearchAudiobooksAsync(keyword, count: 20, cancellationToken: cancellationToken)
        );
        if (search is null || search.Items.Count == 0)
        {
            return null;
        }

        IReadOnlyList<Audiobook> candidates =
        [
            .. search.Items.Where(a =>
                a.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)
            ),
        ];
        if (candidates.Count == 0)
        {
            candidates = search.Items;
        }

        AudiobookDetails? fallback = null;
        foreach (Audiobook candidate in candidates.Take(5))
        {
            AudiobookDetails? details = await TryAsync(
                $"GetAudiobookDetailsAsync({candidate.Id})",
                () => client.GetAudiobookDetailsAsync(candidate.Id, cancellationToken)
            );
            if (details is null)
            {
                continue;
            }

            fallback ??= details;
            bool isHuman =
                !details.Audiobook.SupportsTextToSpeech && details.Audiobook.ToneIds.Count == 0;
            if (wantHumanNarrated ? isHuman : !isHuman)
            {
                return details;
            }
        }

        return wantHumanNarrated ? null : fallback;
    }
}
