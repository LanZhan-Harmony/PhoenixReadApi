using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Book;

/// <summary>通用章节正文（<c>/reading/reader/batch_full/v</c>）单章响应数据，供小说与漫画共用。</summary>
internal sealed class AppBookChapterContentData
{
    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("content")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Content { get; init; } = string.Empty;

    [JsonPropertyName("author_speak")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AuthorSpeak { get; init; } = string.Empty;

    [JsonPropertyName("code")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Code { get; init; }

    [JsonPropertyName("code_i32")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int CodeInt32 { get; init; }

    [JsonPropertyName("crypt_status")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int CryptStatus { get; init; }

    [JsonPropertyName("compress_status")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int CompressStatus { get; init; }

    [JsonPropertyName("key_version")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int KeyVersion { get; init; }

    [JsonPropertyName("paragraphs_num")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ParagraphsCount { get; init; }

    [JsonPropertyName("parse_mode")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ParseMode { get; init; }

    [JsonPropertyName("text_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int TextType { get; init; }
}
