using System.Text.Json.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Share;

internal sealed class AppMultiShareInfoPayload
{
    [JsonPropertyName("entrance")]
    public string Entrance { get; init; } = string.Empty;

    [JsonPropertyName("share_require_infos")]
    public Dictionary<string, AppMultiShareRequireInfo> ShareRequireInfos { get; init; } = [];
}

internal sealed class AppMultiShareRequireInfo
{
    [JsonPropertyName("group_id")]
    public string GroupId { get; init; } = string.Empty;

    [JsonPropertyName("item_data")]
    public string ItemData { get; init; } = "{}";

    [JsonPropertyName("poster_data")]
    public string PosterData { get; init; } = "{}";
}

internal sealed class AppMultiShareItemData
{
    [JsonPropertyName("author")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Author { get; init; }

    [JsonPropertyName("title")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Title { get; init; }

    [JsonPropertyName("current_chapter_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CurrentChapterId { get; init; }

    [JsonPropertyName("first_chapter_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FirstChapterId { get; init; }

    [JsonPropertyName("cover_image")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CoverImage { get; init; }

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }
}
