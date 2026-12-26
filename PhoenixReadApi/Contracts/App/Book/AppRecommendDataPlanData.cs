using System.Text.Json.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Book;

/// <summary>书籍推荐计划（<c>recommend_data_plan/v:version/</c>）响应 data。</summary>
internal sealed class AppRecommendDataPlanData
{
    [JsonPropertyName("cell_data")]
    public IReadOnlyList<AppRecommendCellData> CellData { get; init; } = [];
}
