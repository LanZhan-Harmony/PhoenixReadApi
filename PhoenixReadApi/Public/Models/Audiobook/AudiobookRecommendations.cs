namespace PhoenixReadApi;

/// <summary>有声听书详情页推荐结果（含主播其他书籍与“大家在听”）。</summary>
public sealed class AudiobookRecommendations
{
    /// <summary>主播的其他有声书籍（仅真人主播通常有值）。</summary>
    public IReadOnlyList<Audiobook> NarratorOtherAudiobooks { get; init; } = [];

    /// <summary>“大家在听”推荐有声书籍列表。</summary>
    public IReadOnlyList<Audiobook> RecommendedAudiobooks { get; init; } = [];
}
