using System.Buffers;
using System.Buffers.Binary;
using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using PhoenixReadApi.Internal.Infrastructure.Runtime;

namespace PhoenixReadApi.Internal.Infrastructure.Crypto;

/// <summary>
/// 通用 App 请求 V5 六神签名器（对齐 OpenHongguoRequestSigning：真机布局、全零标志位、
/// 固定 29 键参数顺序、field13 分支 5/12 与精简版 X-Argus/X-Ladon）。
/// </summary>
internal static class AppRequestV5Signer
{
    private const uint SdkCode = 0x040A0300u;

    private static readonly string[] DeviceKeys =
    [
        "iid",
        "device_id",
        "ac",
        "channel",
        "aid",
        "app_name",
        "cdid",
        "version_code",
        "version_name",
        "device_platform",
        "os",
        "ssmix",
        "device_type",
        "device_brand",
        "language",
        "os_api",
        "os_version",
        "manifest_version_code",
        "resolution",
        "dpi",
        "update_version_code",
        "host_abi",
        "dragon_device_type",
        "pv_player",
        "compliance_status",
        "need_personal_recommend",
        "player_so_load",
        "is_android_pad_screen",
        "openudid",
    ];

    /// <summary>按固定参数顺序重排查询串并生成 V5 六神请求头，返回必须原样发送的最终 URI。</summary>
    internal static Uri Sign(
        HttpRequestMessage request,
        Uri requestUri,
        ReadOnlySpan<byte> body,
        string deviceId,
        DateTimeOffset now
    )
    {
        Dictionary<string, string> allParams = ParseQuery(requestUri.Query);

        string effectiveDeviceId =
            !string.IsNullOrWhiteSpace(deviceId) && deviceId != "0"
                ? deviceId
                : allParams.GetValueOrDefault("device_id", string.Empty);
        string appVersion = allParams.GetValueOrDefault(
            "version_name",
            PhoenixReadDeviceProfile.VersionName
        );
        string model = allParams.GetValueOrDefault(
            "device_type",
            PhoenixReadDeviceProfile.DeviceModel
        );
        string brand = allParams.GetValueOrDefault(
            "device_brand",
            PhoenixReadDeviceProfile.DeviceBrand
        );
        string osVersion = allParams.GetValueOrDefault(
            "os_version",
            PhoenixReadDeviceProfile.OsVersion
        );
        string channel = allParams.GetValueOrDefault("channel", PhoenixReadDeviceProfile.Channel);

        Span<byte> bodyMd5 = stackalloc byte[16];
        if (body.IsEmpty)
        {
            bodyMd5.Clear();
        }
        else
        {
            MD5.HashData(body, bodyMd5);
        }
        long nowMillis = now.ToUnixTimeMilliseconds();
        uint msgRandom = (uint)RandomNumberGenerator.GetInt32(0, int.MaxValue);
        uint keyRandom = (uint)RandomNumberGenerator.GetInt32(0, int.MaxValue);
        uint packRandom = (uint)RandomNumberGenerator.GetInt32(0, int.MaxValue);
        uint gorgonRandom = (uint)RandomNumberGenerator.GetInt32(0, 65536);
        Span<byte> heliosRandom = stackalloc byte[4];
        RandomNumberGenerator.Fill(heliosRandom);
        string baseWithoutQuery = requestUri.GetLeftPart(UriPartial.Path);
        // 每个 UTF-8 字节最多转义为 %HH，另外保留分隔符及两个时间字段的位置。
        int maxQueryBytes = 64;
        foreach ((string key, string value) in allParams)
        {
            int bytes = Encoding.UTF8.GetByteCount(key) + Encoding.UTF8.GetByteCount(value);
            maxQueryBytes = checked(maxQueryBytes + 3 * bytes + 2);
        }
        byte[]? rentedQuery = null;
        Span<byte> queryBuffer =
            maxQueryBytes <= 2048
                ? stackalloc byte[maxQueryBytes]
                : (rentedQuery = ArrayPool<byte>.Shared.Rent(maxQueryBytes));
        Span<byte> queryMd5 = stackalloc byte[16];
        Span<byte> querySm3 = stackalloc byte[32];
        Span<byte> f13 = stackalloc byte[20];
        Span<byte> beTs = stackalloc byte[4];
        Span<byte> leTs = stackalloc byte[4];
        try
        {
            int prefixLength = WriteQueryPrefix(allParams, queryBuffer);
            "ts="u8.CopyTo(queryBuffer[prefixLength..]);
            int suffixStart = prefixLength + "ts="u8.Length;

            for (long offset = 0; offset < 256; offset++)
            {
                long ticket = nowMillis + offset;
                uint ts = checked((uint)(ticket / 1000L));
                int position = suffixStart;
                Utf8Formatter.TryFormat(ts, queryBuffer[position..], out int written);
                position += written;
                "&_rticket="u8.CopyTo(queryBuffer[position..]);
                position += "&_rticket="u8.Length;
                Utf8Formatter.TryFormat(ticket, queryBuffer[position..], out written);
                int queryLength = position + written;
                ReadOnlySpan<byte> queryUtf8 = queryBuffer[..queryLength];
                Sm3.Compute(queryUtf8, querySm3);

                if (!XMedusaSigner.TryHashF13V5(querySm3, bodyMd5, ts, f13))
                {
                    continue;
                }

                BinaryPrimitives.WriteUInt32BigEndian(beTs, ts);
                BinaryPrimitives.WriteUInt32LittleEndian(leTs, ts);
                MD5.HashData(queryUtf8, queryMd5);
                SetHeader(
                    request,
                    "x-ss-req-ticket",
                    ticket.ToString(CultureInfo.InvariantCulture)
                );
                SetHeader(request, "x-tt-request-tag", "t=0;n=0");
                SetHeader(request, "x-khronos", XKhronosSigner.Format(ts));
                SetHeader(request, "x-ladon", Convert.ToBase64String(beTs));
                SetHeader(request, "x-argus", Convert.ToBase64String(leTs));
                SetHeader(
                    request,
                    "x-gorgon",
                    XGorgonSigner.SignV5Hashes(queryMd5, bodyMd5, ts, gorgonRandom, SdkCode, 0, 0)
                );
                SetHeader(request, "x-helios", XHeliosSigner.SignV5(ts, heliosRandom));
                SetHeader(
                    request,
                    "x-medusa",
                    XMedusaSigner.SignAppRequestV5(
                        querySm3,
                        f13,
                        ts,
                        effectiveDeviceId,
                        appVersion,
                        model,
                        brand,
                        osVersion,
                        channel,
                        msgRandom,
                        keyRandom,
                        packRandom
                    )
                );
                SetHeader(request, "x-tt-dt", string.Empty);

                if (!body.IsEmpty)
                {
                    SetHeader(request, "x-ss-stub", Convert.ToHexString(bodyMd5));
                }

                string url = string.Create(
                    baseWithoutQuery.Length + 1 + queryLength,
                    queryUtf8,
                    (chars, bytes) =>
                    {
                        baseWithoutQuery.CopyTo(chars);
                        chars[baseWithoutQuery.Length] = '?';
                        Encoding.ASCII.GetChars(bytes, chars[(baseWithoutQuery.Length + 1)..]);
                    }
                );
                Uri signedUri = new(url, UriKind.Absolute);
                request.RequestUri = signedUri;
                return signedUri;
            }
        }
        finally
        {
            if (rentedQuery is not null)
            {
                ArrayPool<byte>.Shared.Return(rentedQuery, clearArray: true);
            }
        }

        throw new InvalidOperationException("无法为通用 App 请求生成 V5 六神签名。");
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        ReadOnlySpan<char> trimmed = query.AsSpan().TrimStart('?');
        Dictionary<string, string> map = new(
            Math.Min(trimmed.Count('&') + 1, 64),
            StringComparer.Ordinal
        );
        foreach (Range range in trimmed.Split('&'))
        {
            ReadOnlySpan<char> part = trimmed[range];
            if (!part.IsEmpty)
            {
                int eq = part.IndexOf('=');
                string key = DecodeQueryComponent(eq < 0 ? part : part[..eq]);
                map[key] = eq < 0 ? string.Empty : DecodeQueryComponent(part[(eq + 1)..]);
            }
        }
        return map;
    }

    private static int WriteQueryPrefix(Dictionary<string, string> parameters, Span<byte> buffer)
    {
        int length = 0;
        foreach (string key in DeviceKeys)
        {
            if (parameters.Remove(key, out string? value))
            {
                length += WritePair(key, value, buffer[length..]);
            }
        }
        foreach ((string key, string value) in parameters)
        {
            if (key is not ("ts" or "_rticket"))
            {
                length += WritePair(key, value, buffer[length..]);
            }
        }
        return length;

        static int WritePair(string key, string value, Span<byte> target)
        {
            int written = Encoding.ASCII.GetBytes(EncodeComponent(key), target);
            target[written++] = (byte)'=';
            written += Encoding.ASCII.GetBytes(EncodeComponent(value), target[written..]);
            target[written++] = (byte)'&';
            return written;
        }
    }

    private static string DecodeQueryComponent(ReadOnlySpan<char> value)
    {
        if (!value.Contains('+'))
        {
            return Uri.UnescapeDataString(value);
        }

        char[]? rented = null;
        Span<char> buffer =
            value.Length <= 256
                ? stackalloc char[value.Length]
                : (rented = ArrayPool<char>.Shared.Rent(value.Length)).AsSpan(0, value.Length);
        try
        {
            value.CopyTo(buffer);
            buffer.Replace('+', ' ');
            return Uri.UnescapeDataString(buffer);
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<char>.Shared.Return(rented, clearArray: true);
            }
        }
    }

    private static string EncodeComponent(string value) =>
        Uri.EscapeDataString(value)
            .Replace("%21", "!", StringComparison.Ordinal)
            .Replace("%27", "'", StringComparison.Ordinal)
            .Replace("%28", "(", StringComparison.Ordinal)
            .Replace("%29", ")", StringComparison.Ordinal);

    private static void SetHeader(HttpRequestMessage request, string name, string value)
    {
        request.Headers.Remove(name);
        request.Headers.TryAddWithoutValidation(name, value);
    }
}
