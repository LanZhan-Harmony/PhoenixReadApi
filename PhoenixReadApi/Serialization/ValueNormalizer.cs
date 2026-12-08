using System.Globalization;

namespace PhoenixReadApi.Internal.Serialization;

/// <summary>规范化已反序列化的标量值、ID 和清晰度。</summary>
internal static class ValueNormalizer
{
    internal static bool IsNumericId(string? value)
    {
        if (value is null or { Length: 0 or > 32 })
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

    internal static (NovelCreationStatus Status, string StatusText) NovelStatus(
        string? rawStatus
    ) =>
        rawStatus?.Trim() switch
        {
            "1" or "连载中" => (NovelCreationStatus.Ongoing, "连载中"),
            "0" or "2" or "已完结" or "完结" => (NovelCreationStatus.Completed, "已完结"),
            _ => (NovelCreationStatus.Unknown, string.Empty),
        };

    internal static double Score(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 0;
        }

        return
            double.TryParse(
                raw.Trim(),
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

        ReadOnlySpan<char> span = raw.Trim().AsSpan();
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

        int queryIndex = schema.IndexOf('?');
        string query = queryIndex >= 0 ? schema[(queryIndex + 1)..] : schema;
        foreach (string part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            string key = part[..eq].Trim();
            if (!string.Equals(key, "book_id", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string rawIds = Uri.UnescapeDataString(part[(eq + 1)..]);
            List<string> ids = [];
            HashSet<string> seen = [with(StringComparer.Ordinal)];
            foreach (
                string token in rawIds.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
            {
                if (IsNumericId(token) && seen.Add(token))
                {
                    ids.Add(token);
                }
            }

            return ids;
        }

        return [];
    }
}
