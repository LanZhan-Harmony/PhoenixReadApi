using System.Globalization;

namespace PhoenixReadApi.Internal.Serialization;

/// <summary>规范化已反序列化的标量值、ID 和清晰度。</summary>
internal static class ValueNormalizer
{
    internal static bool IsNumericId(string? value)
    {
        return value is not null && IsNumericId(value.AsSpan());
    }

    private static bool IsNumericId(ReadOnlySpan<char> value)
    {
        if (value is { Length: 0 or > 32 })
        {
            return false;
        }

        foreach (char c in value)
        {
            if (!char.IsAsciiDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    internal static string SanitizeText(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && (char.IsWhiteSpace(value[start]) || char.IsControl(value[start])))
        {
            start++;
        }
        while (end > start && (char.IsWhiteSpace(value[end - 1]) || char.IsControl(value[end - 1])))
        {
            end--;
        }

        ReadOnlySpan<char> text = value.AsSpan(start, end - start);
        for (int i = 0; i < text.Length; i++)
        {
            if (NeedsReplacement(text[i]))
            {
                return string.Create(text.Length, text, static (destination, source) =>
                {
                    for (int index = 0; index < source.Length; index++)
                    {
                        char c = source[index];
                        destination[index] = NeedsReplacement(c) ? ' ' : c;
                    }
                });
            }
        }

        return value[start..end];

        static bool NeedsReplacement(char c) => char.IsControl(c) || c is '\u2028' or '\u2029';
    }

    internal static IReadOnlyList<string> DistinctLabels<T>(
        IReadOnlyList<T>? source,
        Func<T, string?> select
    )
    {
        if (source is not { Count: > 0 })
        {
            return [];
        }

        List<string> labels = new(source.Count);
        HashSet<string>? seen = source.Count > 8 ? new(StringComparer.Ordinal) : null;
        for (int i = 0; i < source.Count; i++)
        {
            string? label = select(source[i])?.Trim();
            if (!string.IsNullOrEmpty(label) && (seen?.Add(label) ?? !labels.Contains(label)))
            {
                labels.Add(label);
            }
        }
        return labels;
    }

    internal static string First(params ReadOnlySpan<string?> values)
    {
        foreach (string? value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return string.Empty;
    }

    internal static int Quality(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return 0;
        }

        ReadOnlySpan<char> span = name.AsSpan();
        int start = -1;
        for (int i = 0; i < span.Length; i++)
        {
            if (char.IsAsciiDigit(span[i]))
            {
                if (start < 0)
                {
                    start = i;
                }
            }
            else if (start >= 0)
            {
                return int.TryParse(
                    span[start..i],
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int val
                )
                    ? val
                    : 0;
            }
        }

        if (start >= 0)
        {
            return int.TryParse(
                span[start..],
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int val
            )
                ? val
                : 0;
        }

        return 0;
    }

    internal static MediaDefinition ParseDefinition(int height, string? rawDefinition)
    {
        int val = height;
        if (val <= 0 && !string.IsNullOrWhiteSpace(rawDefinition))
        {
            val = Quality(rawDefinition);
        }

        return val switch
        {
            360 => MediaDefinition.P360,
            480 => MediaDefinition.P480,
            540 => MediaDefinition.P540,
            720 => MediaDefinition.P720,
            1080 => MediaDefinition.P1080,
            _ => MediaDefinition.Unknown,
        };
    }

    internal static MediaCodec ParseCodec(string? rawCodec)
    {
        if (string.IsNullOrWhiteSpace(rawCodec))
        {
            return MediaCodec.Unknown;
        }

        ReadOnlySpan<char> span = rawCodec.AsSpan().Trim();
        if (
            span.Equals("h264", StringComparison.OrdinalIgnoreCase)
            || span.Equals("avc1", StringComparison.OrdinalIgnoreCase)
            || span.Equals("avc", StringComparison.OrdinalIgnoreCase)
        )
        {
            return MediaCodec.H264;
        }

        if (
            span.Equals("bytevc1", StringComparison.OrdinalIgnoreCase)
            || span.Equals("h265", StringComparison.OrdinalIgnoreCase)
            || span.Equals("hevc", StringComparison.OrdinalIgnoreCase)
        )
        {
            return MediaCodec.ByteVC1;
        }

        if (
            span.Equals("bytevc2", StringComparison.OrdinalIgnoreCase)
            || span.Equals("h266", StringComparison.OrdinalIgnoreCase)
            || span.Equals("vvc", StringComparison.OrdinalIgnoreCase)
        )
        {
            return MediaCodec.ByteVC2;
        }

        return MediaCodec.Unknown;
    }

    internal static string FormatCount(long count)
    {
        if (count < 0)
        {
            return "0";
        }

        if (count >= 100_000_000)
        {
            return (count / 100_000_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "亿";
        }

        if (count >= 10_000)
        {
            return (count / 10_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "万";
        }

        return count.ToString(CultureInfo.InvariantCulture);
    }

    internal static (ReleaseStatus Status, string StatusText) NovelStatus(string? rawStatus) =>
        rawStatus.AsSpan().Trim() switch
        {
            "1" or "连载中" => (ReleaseStatus.Ongoing, "连载中"),
            "0" or "2" or "已完结" or "完结" => (ReleaseStatus.Completed, "已完结"),
            _ => (ReleaseStatus.Unknown, string.Empty),
        };

    internal static double Score(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 0;
        }

        return
            double.TryParse(
                raw.AsSpan().Trim(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double value
            )
            && value > 0
            ? value
            : 0;
    }

    internal static long Heat(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 0;
        }

        ReadOnlySpan<char> span = raw.AsSpan().Trim();
        int start = -1;
        int end = -1;
        bool hasDot = false;
        for (int i = 0; i < span.Length; i++)
        {
            char c = span[i];
            if (char.IsAsciiDigit(c) || (c == '.' && start >= 0 && !hasDot))
            {
                if (c == '.')
                {
                    hasDot = true;
                }
                if (start < 0)
                {
                    start = i;
                }
                end = i + 1;
            }
            else if (start >= 0)
            {
                break;
            }
        }

        if (
            start < 0
            || !double.TryParse(
                span[start..end],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double number
            )
            || number <= 0
        )
        {
            return 0;
        }

        ReadOnlySpan<char> suffix = span[end..];
        double multiplier = 1;
        if (suffix.Contains('亿'))
        {
            multiplier = 100_000_000;
        }
        else if (suffix.Contains('万'))
        {
            multiplier = 10_000;
        }

        return (long)Math.Round(number * multiplier, MidpointRounding.AwayFromZero);
    }

    internal static IReadOnlyList<string> ExtractTrailerVideoIds(string? schema)
    {
        if (string.IsNullOrWhiteSpace(schema))
        {
            return [];
        }

        ReadOnlySpan<char> query = schema.AsSpan();
        int queryIndex = query.IndexOf('?');
        if (queryIndex >= 0)
        {
            query = query[(queryIndex + 1)..];
        }

        foreach (Range partRange in query.Split('&'))
        {
            ReadOnlySpan<char> part = query[partRange];
            int eq = part.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            ReadOnlySpan<char> key = part[..eq].Trim();
            if (!key.Equals("book_id", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ReadOnlySpan<char> rawIds = Uri.UnescapeDataString(part[(eq + 1)..]);
            List<string> ids = [];
            HashSet<string> seen = [with(StringComparer.Ordinal)];
            var lookup = seen.GetAlternateLookup<ReadOnlySpan<char>>();
            foreach (Range idRange in rawIds.Split(','))
            {
                ReadOnlySpan<char> token = rawIds[idRange].Trim();
                if (IsNumericId(token) && !lookup.Contains(token))
                {
                    string id = token.ToString();
                    seen.Add(id);
                    ids.Add(id);
                }
            }

            return ids;
        }

        return [];
    }
}
