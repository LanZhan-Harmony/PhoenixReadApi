namespace PhoenixReadApi;

/// <summary>推荐接口的输入游标。</summary>
public sealed class RecommendationQuery
{
    /// <summary>短剧内容大类（真人剧、漫剧、AI 剧）。</summary>
    public DramaType Type { get; init; } = DramaType.LiveDrama;

    /// <summary>分页偏移量。</summary>
    public int Offset { get; init; }

    /// <summary>分页会话标识。</summary>
    public string SessionId { get; init; } = string.Empty;

    /// <summary>之前返回过的剧集 ID。</summary>
    public IReadOnlyList<string> SeenIds { get; init; } = [];
}
