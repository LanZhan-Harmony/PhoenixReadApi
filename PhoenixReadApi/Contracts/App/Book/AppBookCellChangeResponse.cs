using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Book;

/// <summary>书籍列表单元格翻页（同作者/同版权方作品）响应数据。</summary>
internal sealed class AppBookCellChangeData
{
    [JsonPropertyName("has_more")]
    public bool HasMore { get; init; }

    [JsonPropertyName("next_offset")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int NextOffset { get; init; }

    [JsonPropertyName("cell_view")]
    public AppBookCellViewDto CellView { get; init; } = new();
}

/// <summary>书籍列表单元格视图。</summary>
internal sealed class AppBookCellViewDto
{
    [JsonPropertyName("cell_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CellName { get; init; } = string.Empty;

    [JsonPropertyName("book_data")]
    public IReadOnlyList<AppBookDetailInfoDto> BookData { get; init; } = [];
}
