namespace PhoenixReadApi;

/// <summary>解密后的小说章节正文及附加信息。</summary>
public sealed class NovelChapterContent
{
    /// <summary>章节 ID（<c>item_id</c>）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>所属小说 ID。</summary>
    public string NovelId { get; init; } = string.Empty;

    /// <summary>章节标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>解密解压后的原始 XHTML 正文。</summary>
    public string HtmlContent { get; init; } = string.Empty;

    /// <summary>去除标记并保留段落换行后的纯文本正文。</summary>
    public string Content { get; init; } = string.Empty;

    /// <summary>作者说/本章附言（对应协议字段 <c>author_speak</c>）。</summary>
    public string AuthorSpeak { get; init; } = string.Empty;

    /// <summary>章节段落数量。</summary>
    public int ParagraphCount { get; init; }

    /// <summary>服务端下发的解析模式标识（对应 <c>parse_mode</c>）。</summary>
    public int ParseMode { get; init; }

    /// <summary>服务端下发的正文类型标识（对应 <c>text_type</c>）。</summary>
    public int TextType { get; init; }
}
