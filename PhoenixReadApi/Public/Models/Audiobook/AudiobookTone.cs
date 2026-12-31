namespace PhoenixReadApi;

/// <summary>单个在线或离线 TTS 朗读音色元数据。</summary>
public sealed class AudiobookTone
{
    /// <summary>音色 ID。</summary>
    public int Id { get; init; }

    /// <summary>音色显示名称。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>关联父音色 ID（如升级版指向原版音色；无父级时为 <c>0</c>）。</summary>
    public int ParentToneId { get; init; }

    /// <summary>音色性别倾向枚举。</summary>
    public ToneGender Gender { get; init; } = ToneGender.Unknown;

    /// <summary>该音色朗读当前章节的时长（离线音色可能为 <see cref="TimeSpan.Zero"/>）。</summary>
    public TimeSpan Duration { get; init; } = TimeSpan.Zero;

    /// <summary>音色图标 URL。</summary>
    public string IconUrl { get; init; } = string.Empty;

    /// <summary>是否为离线版音色。</summary>
    public bool IsOffline { get; init; }
}
