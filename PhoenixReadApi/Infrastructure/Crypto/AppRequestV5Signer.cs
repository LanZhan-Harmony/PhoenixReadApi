using System.Buffers.Binary;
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
        List<KeyValuePair<string, string>> ordered = new(allParams.Count + 2);
        HashSet<string> placed = new(StringComparer.Ordinal);

        foreach (string key in DeviceKeys)
        {
            if (allParams.TryGetValue(key, out string? value) && placed.Add(key))
            {
                ordered.Add(new KeyValuePair<string, string>(key, value));
            }
        }

        foreach (KeyValuePair<string, string> pair in allParams)
        {
            if (
                pair.Key is "ts" or "_rticket"
                || !placed.Add(pair.Key)
            )
            {
                continue;
            }

            ordered.Add(pair);
        }

        byte[] bodyMd5 = body.IsEmpty ? new byte[16] : MD5.HashData(body);
        long nowMillis = now.ToUnixTimeMilliseconds();
        uint msgRandom = (uint)RandomNumberGenerator.GetInt32(0, int.MaxValue);
        uint keyRandom = (uint)RandomNumberGenerator.GetInt32(0, int.MaxValue);
        uint packRandom = (uint)RandomNumberGenerator.GetInt32(0, int.MaxValue);
        uint gorgonRandom = (uint)RandomNumberGenerator.GetInt32(0, 65536);
        byte[] heliosRandom = RandomNumberGenerator.GetBytes(4);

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
        string channel = allParams.GetValueOrDefault(
            "channel",
            PhoenixReadDeviceProfile.Channel
        );

        string baseWithoutQuery = requestUri.GetLeftPart(UriPartial.Path);
        Span<byte> querySm3 = stackalloc byte[32];

        for (long offset = 0; offset < 256; offset++)
        {
            long ticket = nowMillis + offset;
            uint ts = checked((uint)(ticket / 1000L));
            string query = EncodeQuery(ordered, ts, ticket);
            byte[] queryUtf8 = Encoding.UTF8.GetBytes(query);
            Sm3.Compute(queryUtf8, querySm3);

            byte[]? f13 = XMedusaSigner.TryHashF13V5(querySm3, bodyMd5, ts);
            if (f13 is null)
            {
                continue;
            }

            Span<byte> beTs = stackalloc byte[4];
            Span<byte> leTs = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(beTs, ts);
            BinaryPrimitives.WriteUInt32LittleEndian(leTs, ts);

            SetHeader(request, "x-ss-req-ticket", ticket.ToString(CultureInfo.InvariantCulture));
            SetHeader(request, "x-tt-request-tag", "t=0;n=0");
            SetHeader(request, "x-khronos", XKhronosSigner.Format(ts));
            SetHeader(request, "x-ladon", Convert.ToBase64String(beTs));
            SetHeader(request, "x-argus", Convert.ToBase64String(leTs));
            SetHeader(
                request,
                "x-gorgon",
                XGorgonSigner.SignV5(query, body, ts, gorgonRandom, SdkCode, 0x00, 0x00)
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

            Uri signedUri = new($"{baseWithoutQuery}?{query}", UriKind.Absolute);
            request.RequestUri = signedUri;
            return signedUri;
        }

        throw new InvalidOperationException("无法为通用 App 请求生成 V5 六神签名。");
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        Dictionary<string, string> map = new(StringComparer.Ordinal);
        string trimmed = query.TrimStart('?');
        if (trimmed.Length == 0)
        {
            return map;
        }

        foreach (string part in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            if (eq < 0)
            {
                string key = Uri.UnescapeDataString(part.Replace('+', ' '));
                map[key] = string.Empty;
            }
            else
            {
                string key = Uri.UnescapeDataString(part[..eq].Replace('+', ' '));
                string value = Uri.UnescapeDataString(part[(eq + 1)..].Replace('+', ' '));
                map[key] = value;
            }
        }

        return map;
    }

    private static string EncodeQuery(
        List<KeyValuePair<string, string>> ordered,
        uint ts,
        long ticket
    )
    {
        StringBuilder sb = new(512);
        foreach (KeyValuePair<string, string> pair in ordered)
        {
            if (sb.Length > 0)
            {
                sb.Append('&');
            }
            sb.Append(EncodeComponent(pair.Key));
            sb.Append('=');
            sb.Append(EncodeComponent(pair.Value));
        }

        if (sb.Length > 0)
        {
            sb.Append('&');
        }
        sb.Append("ts=").Append(ts.ToString(CultureInfo.InvariantCulture));
        sb.Append("&_rticket=").Append(ticket.ToString(CultureInfo.InvariantCulture));
        return sb.ToString();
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
