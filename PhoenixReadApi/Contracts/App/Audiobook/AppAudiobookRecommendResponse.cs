using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Contracts.App.Book;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>有声听书推荐（<c>/reading/reader/recommend/book/</c>）顶层响应（<c>plan_data</c> 与 <c>data</c> 并列）。</summary>
internal sealed class AppAudiobookRecommendResponse
{
    [JsonPropertyName("code")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Code { get; init; } = string.Empty;

    [JsonPropertyName("message")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Message { get; init; } = string.Empty;

    [JsonPropertyName("data")]
    public IReadOnlyList<AppBookDetailInfoDto> Data { get; init; } = [];

    [JsonPropertyName("plan_data")]
    public AppRecommendDataPlanData? PlanData { get; init; }
}
