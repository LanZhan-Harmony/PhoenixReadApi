using System.Globalization;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Comment;
using PhoenixReadApi.Internal.Contracts.App.Library;
using PhoenixReadApi.Internal.Infrastructure.Http;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Library;

/// <summary>剧集预约、预约列表和预约日历。</summary>
internal sealed class ReservationService : LibraryServiceBase
{
    internal ReservationService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    private async Task<PhoenixOperationResult> SetReservationCoreAsync(
        string dramaId,
        bool active,
        CancellationToken cancellationToken
    )
    {
        dramaId = NormalizeDramaId(dramaId);
        AppResponse<AppOperationResponse> response = await _appTransport
            .PostAsync<AppReservationActionPayload, AppOperationResponse>(
                "/reading/bookapi/search/uncover_subscribe/v",
                new AppReservationActionPayload
                {
                    ItemId = dramaId,
                    ItemType = 14,
                    OperationType = active ? 1 : 2,
                    WishListAllDelete = 0,
                    NotDeleteItemId = string.Empty,
                    SharkParameter = new AppSharkParameter
                    {
                        EnterFrom = "ShortSeriesActivity",
                        PreviousPage = "MainFragmentActivity",
                        PageList = "MainFragmentActivity,ShortSeriesActivity",
                    },
                },
                commentRequest: false,
                cancellationToken,
                retryMode: AppRequestRetryMode.NoRetry
            )
            .ConfigureAwait(false);
        return Succeeded(response.Message);
    }

    internal async Task<ReservationPage> GetReservationsAsync(
        int offset,
        int count,
        bool isAvailable,
        CancellationToken cancellationToken
    )
    {
        ValidatePage(count, offset);
        AppResponse<AppReservationData> response = await _appTransport
            .GetAsync<AppReservationData>(
                "/reading/user/subscribe/list/v:version/",
                [
                    new("bdhm_bid", "novelread_lynx"),
                    new("offset", offset.ToString(CultureInfo.InvariantCulture)),
                    new("active_panel", "2"),
                    new("session_id", string.Empty),
                    new("version", "1"),
                    new("gender_type", "2"),
                    new("bdhm_pid", "subscribe-list"),
                    new("tab_type", "1"),
                    new("subscribe_list_opt", "0"),
                    new("filter_type", "gender"),
                    new("limit", count.ToString(CultureInfo.InvariantCulture)),
                    new("tab_style", "2"),
                    new("device_platform", "android"),
                    new("is_online", isAvailable ? "true" : "false"),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);
        return MapReservations(response.Data ?? new());
    }

    internal async Task<ReservationPage> GetUpcomingReservationsAsync(
        int offset,
        int count,
        DramaType? type,
        AudienceChannel audience,
        ReservationSortOrder sort,
        CancellationToken cancellationToken
    )
    {
        ValidatePage(count, offset);
        if (type.HasValue)
        {
            if (!Enum.IsDefined(type.Value))
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, "不支持的短剧类型。");
            }

            if (type.Value == DramaType.AiDrama)
            {
                throw new ArgumentException("待播预约列表暂不支持单独筛选 AI 剧。", nameof(type));
            }
        }

        if (!Enum.IsDefined(audience))
        {
            throw new ArgumentOutOfRangeException(nameof(audience), audience, "不支持的受众频道。");
        }

        if (!Enum.IsDefined(sort))
        {
            throw new ArgumentOutOfRangeException(nameof(sort), sort, "不支持的排序方式。");
        }

        List<KeyValuePair<string, string>> query =
        [
            new("tab_type", "2"),
            new("limit", count.ToString(CultureInfo.InvariantCulture)),
            new("offset", offset.ToString(CultureInfo.InvariantCulture)),
            new("active_panel", "2"),
            new("filter_type", "gender"),
            new("tab_style", "2"),
            new("session_id", string.Empty),
            new("version", "0"),
            new("gender_type", "2"),
            new("device_platform", "android"),
        ];

        if (
            type.HasValue
            || audience != AudienceChannel.All
            || sort != ReservationSortOrder.MostExpected
        )
        {
            IReadOnlyList<string> genreFilter = type switch
            {
                DramaType.LiveDrama => ["shortplay"],
                DramaType.MotionComic => ["comic_series"],
                _ => [],
            };
            IReadOnlyList<string> genderFilter = audience switch
            {
                AudienceChannel.Male => ["male"],
                AudienceChannel.Female => ["female"],
                _ => [],
            };
            IReadOnlyList<string> sortFilter = sort switch
            {
                ReservationSortOrder.FastestOnline => ["fastest_online"],
                ReservationSortOrder.NewestAvailable => ["newest_online"],
                _ => [],
            };

            query.Add(
                new(
                    "select_items",
                    JsonAotSerializer.Serialize(
                        new AppSubscribeSelectItems
                        {
                            Genre = genreFilter,
                            Gender = genderFilter,
                            Sort = sortFilter,
                        }
                    )
                )
            );
        }

        AppResponse<AppReservationData> response = await _appTransport
            .GetAsync<AppReservationData>(
                "/reading/user/subscribe/list/v:version/",
                query,
                cancellationToken
            )
            .ConfigureAwait(false);
        return MapReservations(response.Data ?? new());
    }

    internal Task<PhoenixOperationResult> SetReservationAsync(
        string dramaId,
        bool active,
        CancellationToken cancellationToken
    ) => SetReservationCoreAsync(dramaId, active, cancellationToken);

    internal static ReservationPage MapReservations(AppReservationData data)
    {
        IReadOnlyList<AppReservationItem> items =
            data.Items is { Count: > 0 } ? data.Items
            : data.SubscribeItems is { Count: > 0 } ? data.SubscribeItems
            : data.LegacySubscribeItems ?? [];
        ReservationItem[] mapped = new ReservationItem[items.Count];
        for (int i = 0; i < mapped.Length; i++)
        {
            mapped[i] = MapReservation(items[i]);
        }

        return new ReservationPage
        {
            Items = mapped,
            NextOffset = data.NextOffset,
            HasMore = data.HasMore,
            Total = Math.Max(
                items.Count,
                Math.Max(data.Total, Math.Max(data.OnlineTotalCount, data.OfflineTotalCount))
            ),
        };
    }

    private static ReservationItem MapReservation(AppReservationItem item)
    {
        IReadOnlyList<string> rawTags =
            item.Categories.Count > 0 ? item.Categories : item.SubscribeData?.Tags ?? [];
        IReadOnlyList<string> tags = ValueNormalizer.DistinctLabels(rawTags, static tag => tag);
        AppReservationSubscribeData? sub = item.SubscribeData;
        return new ReservationItem
        {
            Id = ValueNormalizer.First(item.Id, item.ItemId),
            DramaId = ValueNormalizer.First(sub?.SeriesId, item.SeriesId, item.ItemId),
            VideoId = ValueNormalizer.First(sub?.VideoId, item.VideoId),
            Title = ValueNormalizer.First(sub?.Title, item.Title, item.Name),
            CoverUrl = ValueNormalizer.First(sub?.CoverUrl, item.CoverUrl),
            Category = ValueNormalizer.First(item.Category, tags.FirstOrDefault() ?? string.Empty),
            Tags = tags,
            ReservedAtUnixSeconds = Math.Max(0, item.ReservedAt),
            ReleaseAtUnixSeconds = Math.Max(item.ReleaseAt, item.ExpectedPublishAt),
            IsAvailable = item.IsOnline || item.ReleaseAt > 0,
            TrailerVideoIds = ValueNormalizer.ExtractTrailerVideoIds(item.Schema),
        };
    }
}
