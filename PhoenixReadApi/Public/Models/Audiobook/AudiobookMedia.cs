namespace PhoenixReadApi;

/// <summary>有声听书播放直链、音频规格与 CENC 解密元数据。</summary>
public sealed class AudiobookMedia
{
    /// <summary>所属作品 ID（真人讲书为有声书 ID，AI 智能朗读为原著小说 ID）。</summary>
    public string AudiobookId { get; init; } = string.Empty;

    /// <summary>章节 ID（<c>item_id</c>）。</summary>
    public string ChapterId { get; init; } = string.Empty;

    /// <summary>音色 ID（真人讲书为 <c>0</c>，AI 智能朗读为正整数音色 ID）。</summary>
    public int ToneId { get; init; }

    /// <summary>服务端音频资源 ID（<c>vid</c>）。用于核对与时间轴是否对应同一版音频流，或作为本地音频缓存与去重键；播放和解密本身不依赖此字段。</summary>
    public string VideoId { get; init; } = string.Empty;

    /// <summary>主播放直链。</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>备用播放直链。</summary>
    public string BackupUrl { get; init; } = string.Empty;

    /// <summary>音频总时长。</summary>
    public TimeSpan Duration { get; init; } = TimeSpan.Zero;

    /// <summary>标称码率档位数值（如 32、64、96、128）。</summary>
    public int Quality { get; init; }

    /// <summary>音频容器格式枚举。</summary>
    public AudioContainer Container { get; init; } = AudioContainer.Unknown;

    /// <summary>音频编码格式枚举。</summary>
    public AudioCodec Codec { get; init; } = AudioCodec.Unknown;

    /// <summary>音频采样率（Hz，如 24000、44100）。</summary>
    public int SampleRate { get; init; }

    /// <summary>平均码率（bit/s）。</summary>
    public long Bitrate { get; init; }

    /// <summary>音频文件大小（字节）。</summary>
    public long Size { get; init; }

    /// <summary>音频流是否受 CENC 加密保护。</summary>
    public bool IsEncrypted { get; init; }

    /// <summary>加密算法名称（如 <c>cenc-aes-ctr</c>）。</summary>
    public string EncryptionMethod { get; init; } = string.Empty;

    /// <summary>CENC 密钥标识（<c>kid</c>）。</summary>
    public string KeyId { get; init; } = string.Empty;

    /// <summary>CENC AES-128 内容解密密钥（16 字节小写十六进制字符串；敏感信息，请勿写入日志）。</summary>
    public string DecryptionKey { get; init; } = string.Empty;

    /// <summary>播放直链过期时间的 Unix 时间戳（秒）。</summary>
    public long ExpiresAtUnixSeconds { get; init; }
}
