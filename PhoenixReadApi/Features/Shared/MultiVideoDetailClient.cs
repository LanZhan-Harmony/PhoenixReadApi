using System.Runtime.InteropServices;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Drama;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Infrastructure.Http;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Shared;

/// <summary>批量请求 <c>/novel/player/multi_video_detail/player/v1</c> 并按请求顺序映射结果。</summary>
internal static class MultiVideoDetailClient
{
    private const int BatchSize = 10;

    internal static async Task<IReadOnlyList<T>> FetchAsync<T>(
        PhoenixReadAppTransport appTransport,
        IEnumerable<string> ids,
        string paramName,
        string invalidIdLabel,
        Func<string, DramaDto, T> mapper,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(ids);

        List<string> normalizedIds = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (string? raw in ids)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string id = raw.Trim();
            if (!ValueNormalizer.IsNumericId(id))
            {
                throw new ArgumentException($"{invalidIdLabel} '{raw}' 必须是数字。", paramName);
            }

            if (seen.Add(id))
            {
                normalizedIds.Add(id);
            }
        }

        if (normalizedIds.Count == 0)
        {
            return [];
        }

        List<T> results = new(normalizedIds.Count);
        for (int i = 0; i < normalizedIds.Count; i += BatchSize)
        {
            int take = Math.Min(BatchSize, normalizedIds.Count - i);
            string seriesIds = string.Join(
                ',',
                CollectionsMarshal.AsSpan(normalizedIds).Slice(i, take)
            );

            AppResponse<Dictionary<string, AppMultiVideoDetailEntry>> response = await appTransport
                .PostAsync<
                    AppMultiVideoDetailPayload,
                    Dictionary<string, AppMultiVideoDetailEntry>
                >(
                    "/novel/player/multi_video_detail/player/v1",
                    new AppMultiVideoDetailPayload { SeriesId = seriesIds },
                    commentRequest: false,
                    cancellationToken
                )
                .ConfigureAwait(false);

            Dictionary<string, AppMultiVideoDetailEntry> map = response.Data ?? [];
            for (int j = 0; j < take; j++)
            {
                string id = normalizedIds[i + j];
                if (
                    !map.TryGetValue(id, out AppMultiVideoDetailEntry? entry)
                    || entry?.VideoData is null
                )
                {
                    continue;
                }

                results.Add(mapper(id, entry.VideoData));
            }
        }

        return results;
    }
}
