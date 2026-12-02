using System.Buffers.Text;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Contracts.App.Comment;
using PhoenixReadApi.Internal.Contracts.App.Playback;
using PhoenixReadApi.Internal.Contracts.App.Search;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Infrastructure.Crypto;

namespace PhoenixReadApi.Internal.Serialization;

/// <summary>转换红果接口可能以字符串或 JSON 标量值返回的数据。</summary>
internal sealed class FlexibleStringConverter : JsonConverter<string>
{
    public override string Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return string.Empty;
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString() ?? string.Empty;
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return document.RootElement.ToString();
    }

    public override void Write(
        Utf8JsonWriter writer,
        string value,
        JsonSerializerOptions options
    ) => writer.WriteStringValue(value ?? string.Empty);
}

/// <summary>转换可能以 JSON 数字或字符串形式返回的整数。</summary>
internal sealed class FlexibleIntConverter : JsonConverter<int>
{
    public override int Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int number))
        {
            return number;
        }

        if (
            reader.TokenType == JsonTokenType.String
            && Utf8Parser.TryParse(reader.ValueSpan, out int parsed, out int bytesConsumed)
            && bytesConsumed == reader.ValueSpan.Length
        )
        {
            return parsed;
        }

        string text = ReadText(ref reader);
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
            ? number
            : 0;
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value);

    private static string ReadText(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString() ?? string.Empty;
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return document.RootElement.ToString();
    }
}

/// <summary>转换可能以 JSON 数字或字符串形式返回的 Int64 值。</summary>
internal sealed class FlexibleLongConverter : JsonConverter<long>
{
    public override long Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out long number))
        {
            return number;
        }

        if (
            reader.TokenType == JsonTokenType.String
            && Utf8Parser.TryParse(reader.ValueSpan, out long parsed, out int bytesConsumed)
            && bytesConsumed == reader.ValueSpan.Length
        )
        {
            return parsed;
        }

        string text = ReadText(ref reader);
        return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
            ? number
            : 0;
    }

    public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value);

    private static string ReadText(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString() ?? string.Empty;
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return document.RootElement.ToString();
    }
}

/// <summary>转换可能以字符串形式返回的浮点值。</summary>
internal sealed class FlexibleDoubleConverter : JsonConverter<double>
{
    public override double Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetDouble(out double number))
        {
            return number;
        }

        if (
            reader.TokenType == JsonTokenType.String
            && Utf8Parser.TryParse(reader.ValueSpan, out double parsed, out int bytesConsumed)
            && bytesConsumed == reader.ValueSpan.Length
        )
        {
            return parsed;
        }

        string text = ReadText(ref reader);
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
            ? number
            : 0;
    }

    public override void Write(
        Utf8JsonWriter writer,
        double value,
        JsonSerializerOptions options
    ) => writer.WriteNumberValue(value);

    private static string ReadText(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString() ?? string.Empty;
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return document.RootElement.ToString();
    }
}

/// <summary>转换可能为布尔、数字、字符串或 null 的可空布尔值。</summary>
internal sealed class FlexibleNullableBoolConverter : JsonConverter<bool?>
{
    public override bool? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    ) =>
        reader.TokenType switch
        {
            JsonTokenType.Null => null,
            JsonTokenType.True => true,
            JsonTokenType.False => false,
            JsonTokenType.Number => reader.TryGetInt64(out long n) && n != 0,
            JsonTokenType.String => ParseString(reader.GetString()),
            _ => null,
        };

    public override void Write(
        Utf8JsonWriter writer,
        bool? value,
        JsonSerializerOptions options
    )
    {
        if (value.HasValue)
        {
            writer.WriteBooleanValue(value.Value);
        }
        else
        {
            writer.WriteNullValue();
        }
    }

    private static bool? ParseString(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (bool.TryParse(text, out bool parsed))
        {
            return parsed;
        }

        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n))
        {
            return n != 0;
        }

        return null;
    }
}

/// <summary>转换可能为布尔、数字、字符串或 null 的布尔值。</summary>
internal sealed class FlexibleBoolConverter : JsonConverter<bool>
{
    private static readonly FlexibleNullableBoolConverter Inner = new();

    public override bool Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    ) => Inner.Read(ref reader, typeof(bool?), options) ?? false;

    public override void Write(
        Utf8JsonWriter writer,
        bool value,
        JsonSerializerOptions options
    ) => writer.WriteBooleanValue(value);
}

/// <summary>读取播放接口中的 video_model，兼容 JSON 对象和 JSON 字符串。</summary>
internal sealed class VideoModelDtoConverter : JsonConverter<AppPlaybackModel>
{
    public override bool HandleNull => true;

    public override AppPlaybackModel Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return new AppPlaybackModel();
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            string text = reader.GetString() ?? string.Empty;
            if (text.Trim().Length == 0)
            {
                return new AppPlaybackModel();
            }

            if (!text.TrimStart().StartsWith('{'))
            {
                try
                {
                    byte[] decoded = Base64Decoder.Decode(text);
                    text = System.Text.Encoding.UTF8.GetString(decoded);
                }
                catch (FormatException) { }
            }

            try
            {
                return JsonAotSerializer.Deserialize<AppPlaybackModel>(text)
                    ?? new AppPlaybackModel();
            }
            catch (JsonException exception)
            {
                throw new JsonException("video_model 不是有效的 JSON。", exception);
            }
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return JsonAotSerializer.Deserialize<AppPlaybackModel>(document.RootElement)
            ?? new AppPlaybackModel();
    }

    public override void Write(
        Utf8JsonWriter writer,
        AppPlaybackModel value,
        JsonSerializerOptions options
    ) => JsonAotSerializer.Serialize(writer, value);
}

/// <summary>读取 App 分集记录，兼容数组和键值对象两种 video_list 格式。</summary>
internal sealed class FlexibleVideoListConverter : JsonConverter<IReadOnlyList<DramaEpisodeDto>>
{
    public override bool HandleNull => true;

    public override IReadOnlyList<DramaEpisodeDto> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Array)
        {
            List<DramaEpisodeDto> result = new(root.GetArrayLength());
            foreach (JsonElement value in root.EnumerateArray())
            {
                DramaEpisodeDto? item = JsonAotSerializer.Deserialize<DramaEpisodeDto>(value);
                if (item is not null)
                {
                    result.Add(item);
                }
            }
            return result;
        }
        if (root.ValueKind == JsonValueKind.Object)
        {
            List<DramaEpisodeDto> result = [];
            foreach (JsonProperty item in root.EnumerateObject())
            {
                DramaEpisodeDto? ep = JsonAotSerializer.Deserialize<DramaEpisodeDto>(item.Value);
                if (ep is not null)
                {
                    result.Add(ep);
                }
            }
            return result;
        }
        return [];
    }

    public override void Write(
        Utf8JsonWriter writer,
        IReadOnlyList<DramaEpisodeDto> value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartArray();
        foreach (DramaEpisodeDto item in value)
        {
            JsonAotSerializer.Serialize(writer, item);
        }
        writer.WriteEndArray();
    }
}

/// <summary>读取剧库的 video_data，兼容数组和键值对象两种格式。</summary>
internal sealed class FlexibleDramaListConverter : JsonConverter<IReadOnlyList<DramaDto>>
{
    public override bool HandleNull => true;

    public override IReadOnlyList<DramaDto> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Array)
        {
            List<DramaDto> result = new(root.GetArrayLength());
            foreach (JsonElement value in root.EnumerateArray())
            {
                DramaDto? item = JsonAotSerializer.Deserialize<DramaDto>(value);
                if (item is not null)
                {
                    result.Add(item);
                }
            }
            return result;
        }
        if (root.ValueKind == JsonValueKind.Object)
        {
            List<DramaDto> result = [];
            foreach (JsonProperty item in root.EnumerateObject())
            {
                DramaDto? itemVal = JsonAotSerializer.Deserialize<DramaDto>(item.Value);
                if (itemVal is not null)
                {
                    result.Add(itemVal);
                }
            }
            return result;
        }
        return [];
    }

    public override void Write(
        Utf8JsonWriter writer,
        IReadOnlyList<DramaDto> value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartArray();
        foreach (DramaDto item in value)
        {
            JsonAotSerializer.Serialize(writer, item);
        }

        writer.WriteEndArray();
    }
}

/// <summary>将红果接口返回的字符串或字符串数组统一转换为列表。</summary>
internal sealed class FlexibleStringListConverter : JsonConverter<IReadOnlyList<string>>
{
    public override bool HandleNull => true;

    public override IReadOnlyList<string> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.String)
        {
            return [root.GetString() ?? string.Empty];
        }

        if (root.ValueKind == JsonValueKind.Number)
        {
            return [root.GetRawText()];
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            if (
                root.TryGetProperty("url", out JsonElement singleUrl)
                && singleUrl.ValueKind == JsonValueKind.String
            )
            {
                string single = singleUrl.GetString() ?? string.Empty;
                return single.Length > 0 ? [single] : [];
            }

            return [];
        }

        if (root.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        List<string> result = new(root.GetArrayLength());
        foreach (JsonElement item in root.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                string text = item.GetString() ?? string.Empty;
                if (text.Length > 0)
                {
                    result.Add(text);
                }
            }
            else if (
                item.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False
            )
            {
                result.Add(item.GetRawText());
            }
            else if (
                item.ValueKind == JsonValueKind.Object
                && item.TryGetProperty("url", out JsonElement urlElem)
                && urlElem.ValueKind == JsonValueKind.String
            )
            {
                string text = urlElem.GetString() ?? string.Empty;
                if (text.Length > 0)
                {
                    result.Add(text);
                }
            }
        }

        return result;
    }

    public override void Write(
        Utf8JsonWriter writer,
        IReadOnlyList<string> value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartArray();
        foreach (string item in value)
        {
            writer.WriteStringValue(item);
        }

        writer.WriteEndArray();
    }
}

/// <summary>把 tags 的字符串、对象和数组形式统一为类型化标签列表。</summary>
internal sealed class DramaTagListConverter : JsonConverter<IReadOnlyList<DramaTagDto>>
{
    public override bool HandleNull => true;

    public override IReadOnlyList<DramaTagDto> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        List<DramaTagDto> result = [];
        Add(document.RootElement, result);
        return result;
    }

    public override void Write(
        Utf8JsonWriter writer,
        IReadOnlyList<DramaTagDto> value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartArray();
        foreach (DramaTagDto item in value)
        {
            writer.WriteStringValue(item.Name);
        }
        writer.WriteEndArray();
    }

    private static void Add(JsonElement value, List<DramaTagDto> result)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
            case JsonValueKind.Number:
                AddText(value.ToString(), result);
                return;
            case JsonValueKind.Array:
                foreach (JsonElement item in value.EnumerateArray())
                {
                    Add(item, result);
                }
                return;
            case JsonValueKind.Object:
                foreach (string name in new[]
                         {
                             "name",
                             "title",
                             "label",
                             "tag"
                         })
                {
                    if (value.TryGetProperty(name, out JsonElement item))
                    {
                        AddText(item.ToString(), result);
                        return;
                    }
                }
                return;
            default:
                return;
        }
    }

    private static void AddText(string? value, List<DramaTagDto> result)
    {
        foreach (
            string item in (value ?? string.Empty).Split(
                [',', '/', '，', '、', '|', ';'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
        )
        {
            if (item.Length > 0 && result.All(existing => existing.Name != item))
            {
                result.Add(new DramaTagDto
                {
                    Name = item
                });
            }
        }
    }
}

/// <summary>读取以数组或键值对象表示的媒体版本。</summary>
internal sealed class FlexibleMediaVariantListConverter
    : JsonConverter<IReadOnlyList<AppMediaVariantDto>>
{
    public override bool HandleNull => true;

    public override IReadOnlyList<AppMediaVariantDto> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Array)
        {
            List<AppMediaVariantDto> result = new(root.GetArrayLength());
            foreach (JsonElement value in root.EnumerateArray())
            {
                AppMediaVariantDto? item = JsonAotSerializer.Deserialize<AppMediaVariantDto>(value);
                if (item is not null)
                {
                    result.Add(item);
                }
            }
            return result;
        }
        if (root.ValueKind == JsonValueKind.Object)
        {
            List<AppMediaVariantDto> result = [];
            foreach (JsonProperty item in root.EnumerateObject())
            {
                AppMediaVariantDto? itemVal = JsonAotSerializer.Deserialize<AppMediaVariantDto>(
                    item.Value
                );
                if (itemVal is not null)
                {
                    result.Add(itemVal);
                }
            }
            return result;
        }
        return [];
    }

    public override void Write(
        Utf8JsonWriter writer,
        IReadOnlyList<AppMediaVariantDto> value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartArray();
        foreach (AppMediaVariantDto item in value)
        {
            JsonAotSerializer.Serialize(writer, item);
        }

        writer.WriteEndArray();
    }
}

/// <summary>读取分类结构值，兼容其中嵌套 JSON 文本的情况。</summary>
internal sealed class CategorySchemaConverter : JsonConverter<IReadOnlyList<string>>
{
    public override bool HandleNull => true;

    public override IReadOnlyList<string> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.String)
        {
            string? text = root.GetString();
            if (string.IsNullOrWhiteSpace(text))
            {
                return [];
            }

            try
            {
                using JsonDocument nested = JsonDocument.Parse(text);
                return ReadNames(nested.RootElement);
            }
            catch (JsonException)
            {
                return [text.Trim()];
            }
        }

        return ReadNames(root);
    }

    public override void Write(
        Utf8JsonWriter writer,
        IReadOnlyList<string> value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartArray();
        foreach (string item in value)
        {
            writer.WriteStringValue(item);
        }
        writer.WriteEndArray();
    }

    private static List<string> ReadNames(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return [.. root.EnumerateArray().SelectMany(ReadNames)];
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (string name in new[]
                     {
                         "name",
                         "title",
                         "label",
                         "tag"
                     })
            {
                if (
                    root.TryGetProperty(name, out JsonElement value)
                    && value.ValueKind == JsonValueKind.String
                )
                {
                    return [value.GetString()!.Trim()];
                }
            }
        }

        string text = root.ToString().Trim();
        return text.Length == 0 ? [] : [text];
    }
}

/// <summary>转换红果评论接口可能返回空对象 {}、空列表 [] 或图片数组的 image_data_list。</summary>
internal sealed class FlexibleCommentImageDataListConverter
    : JsonConverter<AppCommentImageDataListDto>
{
    public override AppCommentImageDataListDto Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return new AppCommentImageDataListDto();
        }

        if (reader.TokenType == JsonTokenType.StartArray)
        {
            reader.Skip();
            return new AppCommentImageDataListDto();
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        if (
            document.RootElement.TryGetProperty("image_data", out JsonElement array)
            && array.ValueKind == JsonValueKind.Array
        )
        {
            List<AppCommentImageDataDto> items = new(array.GetArrayLength());
            foreach (JsonElement item in array.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                string webUrl =
                    item.TryGetProperty("web_url", out JsonElement u)
                    && u.ValueKind == JsonValueKind.String
                        ? u.GetString() ?? string.Empty
                        : string.Empty;
                string expandUrl =
                    item.TryGetProperty("expand_web_url", out JsonElement eu)
                    && eu.ValueKind == JsonValueKind.String
                        ? eu.GetString() ?? string.Empty
                        : string.Empty;
                string webUri =
                    item.TryGetProperty("web_uri", out JsonElement wu)
                    && wu.ValueKind == JsonValueKind.String
                        ? wu.GetString() ?? string.Empty
                        : string.Empty;
                string id =
                    item.TryGetProperty("id", out JsonElement idElem)
                    && idElem.ValueKind == JsonValueKind.String
                        ? idElem.GetString() ?? string.Empty
                        : string.Empty;
                int width =
                    item.TryGetProperty("width", out JsonElement w) && w.TryGetInt32(out int wv)
                        ? wv
                        : 0;
                int height =
                    item.TryGetProperty("height", out JsonElement h) && h.TryGetInt32(out int hv)
                        ? hv
                        : 0;
                int imageType =
                    item.TryGetProperty("image_type", out JsonElement it)
                    && it.TryGetInt32(out int itv)
                        ? itv
                        : 0;
                string format =
                    item.TryGetProperty("format", out JsonElement fmt)
                    && fmt.ValueKind == JsonValueKind.String
                        ? fmt.GetString() ?? string.Empty
                        : string.Empty;

                items.Add(
                    new AppCommentImageDataDto
                    {
                        Id = id,
                        WebUrl = webUrl,
                        ExpandWebUrl = expandUrl,
                        WebUri = webUri,
                        Width = width,
                        Height = height,
                        ImageType = imageType,
                        Format = format,
                    }
                );
            }

            return new AppCommentImageDataListDto
            {
                ImageData = items
            };
        }

        return new AppCommentImageDataListDto();
    }

    public override void Write(
        Utf8JsonWriter writer,
        AppCommentImageDataListDto value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartObject();
        writer.WritePropertyName("image_data");
        writer.WriteStartArray();
        foreach (AppCommentImageDataDto item in value.ImageData)
        {
            writer.WriteStartObject();
            writer.WriteString("id", item.Id);
            writer.WriteString("web_url", item.WebUrl);
            writer.WriteString("expand_web_url", item.ExpandWebUrl);
            writer.WriteString("web_uri", item.WebUri);
            writer.WriteNumber("width", item.Width);
            writer.WriteNumber("height", item.Height);
            writer.WriteString("format", item.Format);
            writer.WriteNumber("image_type", item.ImageType);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}

/// <summary>将可能为数组、单个对象或 null 的 subscribe_items 统一转为只读列表。</summary>
internal sealed class FlexibleSubscribeItemListConverter
    : JsonConverter<IReadOnlyList<AppSearchSubscribeItemDto>>
{
    public override bool HandleNull => true;

    public override IReadOnlyList<AppSearchSubscribeItemDto> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return [];
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Array)
        {
            List<AppSearchSubscribeItemDto> result = new(root.GetArrayLength());
            foreach (JsonElement value in root.EnumerateArray())
            {
                if (value.ValueKind == JsonValueKind.Object)
                {
                    AppSearchSubscribeItemDto? item =
                        JsonAotSerializer.Deserialize<AppSearchSubscribeItemDto>(value);
                    if (item is not null)
                    {
                        result.Add(item);
                    }
                }
            }
            return result;
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            AppSearchSubscribeItemDto? item =
                JsonAotSerializer.Deserialize<AppSearchSubscribeItemDto>(root);
            return item is not null ? [item] : [];
        }

        return [];
    }

    public override void Write(
        Utf8JsonWriter writer,
        IReadOnlyList<AppSearchSubscribeItemDto> value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartArray();
        foreach (AppSearchSubscribeItemDto item in value)
        {
            JsonAotSerializer.Serialize(writer, item);
        }
        writer.WriteEndArray();
    }
}
