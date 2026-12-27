using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using PhoenixReadApi.Internal.Infrastructure.Runtime;

namespace PhoenixReadApi.Internal.Infrastructure.Crypto;

/// <summary>
/// 六神算法之 X-Medusa 签名器：用于 V5 播放协议的 Protobuf、SM3、Simon 与 AES-128 综合签名混淆。
/// </summary>
internal static class XMedusaSigner
{
    private const string V5License = "646637794";
    private const string AppId = PhoenixReadDeviceProfile.AidString;

    private static readonly byte[] V5Magic = Convert.FromHexString(
        "2d4b4fca49750d433fb5ae2c226dcc56"
    );

    private static readonly byte[] V5SignKey = Convert.FromHexString(
        "b23c2a470a20d105dc3f8c4438f8272ed46d6c89ffdcdedd5108698d26e9489d"
    );

    private static readonly byte[] StaticEncKey = MD5.HashData(V5SignKey.AsSpan(0, 16));
    private static readonly byte[] StaticEncIv = MD5.HashData(V5SignKey.AsSpan(16, 16));
    private static readonly byte[] StaticFlags = Convert.FromHexString("0800000000000000");
    private static readonly byte[] StaticDeviceFlags = new byte[8];

    private static readonly byte[] StaticBugfixStr = [.. "v04.10.03.04-bugfix"u8];
    private static readonly byte[] StaticVersionMlStr = [.. "v04.10.03-ml-android"u8];
    private static readonly byte[] StaticNoneStr = [.. "none"u8];
    private static readonly byte[] StaticAppIdBytes = Encoding.UTF8.GetBytes(AppId);
    private static readonly byte[] StaticV5LicenseBytes = Encoding.UTF8.GetBytes(V5License);
    private static readonly byte[] StaticTag24Json =
    [
        .. "{\"cmr\":16777216,\"cmr2\":16777216,\"un_h\":2398682137,\"vpn\":0,\"sts\":27,\"kd\":0,\"fkd\":1963693275,\"pd\":1442983616,\"lp\":\"2|520830913092|521433182354|2078052786776|1081701896\",\"fl\":\"0|0|2523408538|2586339478|997724116|0|0|0|0|606600138\",\"dyn\":\"\",\"do\":0,\"tk\":true}"u8,
    ];

    private static readonly byte[] V5Sbox = Convert.FromHexString(
        "53290fe9e51f316f90f74a7e034d367784ab49237cd0135cdc632c322fd3be0e"
            + "2624a417ecd9151a7ff64f60730a87f9445ec6ada2f865d22b696c4188f24c0d"
            + "f37b75510b939f6bc2fe6883e68bc8c722181ba0bdb08c9871b50c9a16b46eea"
            + "8eed20ba4b8a14e0fcf1468dbbef05a93e5a9d7dcf06898635c1fd99f5de287a"
            + "80c594daaab19b6279fbd75070cb52eb2555c456e39e7839853874e2f0013ac0"
            + "b64742d8ca10e4b79c955de8b843ce4ed464a6a72ed508091c92e7b3eedd1e1d"
            + "d12afac321618fa3d65f9167c982f43d66a53c6a1997585b346dbf9672ff37cd"
            + "bc073b2dae11453304df00815476b2a13fccdb30b957a8acafe1274002485912"
            + "38922563e36406d37a24100b7902a028044e218453c2a399199c9d13dc40c55b"
            + "a67e502273850ebdc1a2e2188b8f2d9e3cb909b8c46a2a9f4a6dd93007eafa65"
            + "b7b3a881aa908cc74f0ad76bbbb58617c37012ca05a469fd44e62eecf1e4272c"
            + "e860c0ae5eadf99b20d8f0234174006f3f110d7657d01645d4eff8f71471cbfe"
            + "1cb2f52648727bf3c9de55153e031b4d61757db63dbf7782eeafe9018a889136"
            + "2fb14759ac32bab03b349aeb5a377c5156be4c8dfbe13a684bda39cf836697c8"
            + "94545fe0f2491acea9fc6252f4ff1e0fe72bd2df6e67a7f635e5bcc6d1a5dd95"
            + "1d89960887a18eb40c785cdb1f80ed42299333ab98cdd67f316cd54346585dcc"
            + "d759fb722789b08807cc0fda293f7e5e1819bb0353517020b31d3d00374952be"
            + "a2c421e862040a9ec892a05b266b7a0d0cc316f483b81af39715657ffe32ad8d"
            + "e0c13077646035236ee5363e5f900e9a7cf850a81cd9960b6df73317226f99ea"
            + "a6fff15cec34acb98246639b918ab2851466a7cdfc4ad1b52c2ae95a58d3734e"
            + "47ddd5b7560193f644ef9c408b7dee39b4d6aabf4de761e3252d4c7ba3843187"
            + "745d55e6a5db05d42b45caed43c0c5d0b64bfa9d94a4a9d8f2f0e1a108dcfd28"
            + "8fd2bc1fc7bd675412138169cb09249875ba3b68cfb11180afae104fc9789571"
            + "c6dfce02413886796ae21e3c488cc21b9f423a066c2eabf98e2fdeeb5776e4f5"
            + "d09a515ba58cbbab3e37b09fd4f6d9244df80512e84cd7956be301cf64f1429d"
            + "58577cc241f3a2c655144f81aaf95a4e108da894b38970561ae9002619fbbac9"
            + "1fa922ed202bfc62cb08e0de2a7f3631435f8b47c8a3c563b4db4071ce74c46d"
            + "a6fa696a9e282d1e825d663b93bfd56c48dce1884bb10fccea063929f746443f"
            + "d830a4232e53da21a1f2d1bdfebc3a02c10a1b8ad31d04fd616590d272ac737e"
            + "98eb33af60528716bee78ec0ee8699031177277d9cff32542c67caf5f4459168"
            + "1335ae0e178f3409a7803db83892dde5b9b7f0c750e24aef077badd678a09b85"
            + "0b84ec1597e4963cb5e675df1c0d6fb618496ecd76c35c798325590c2fb27a5e"
    );

    private static readonly uint[] HashTable =
    [
        0xEBB64FAF,
        0x07AADCC2,
        0xCF3187BF,
        0xE01138FF,
        0x6D0BFCFF,
        0x5A30A3BE,
        0xB41AD638,
        0x34180EB8,
        0xF233EB6F,
        0xB1A584CC,
        0xCCC30DC7,
        0x47D1DB51,
        0xD55653DE,
        0x70A84FA1,
        0x57473C12,
        0xF76F0288,
        0x2C077F0A,
        0xDA0DCAD0,
        0xFBB86F6C,
        0xFDC4CF00,
        0x688A020D,
        0xE676C6A6,
        0x8CD6338B,
        0x1A3C8D0E,
        0xCCE8B06B,
        0x6AD0ED0B,
        0xA0522717,
        0xDC71AC83,
        0x2285DB71,
        0xD5B4DDA6,
        0x736F8650,
        0x6560306C,
        0x617CE2A6,
        0xE423417E,
        0x0A40E143,
        0x544E4032,
        0x88DFFB2A,
        0x716C1AE0,
        0x4C467A88,
        0x05B23BB3,
        0xE1D0B866,
        0xBAA3DCB8,
        0xAE3374D3,
        0xC3381A50,
        0x1702F75B,
        0xFE6DA368,
        0xF0B4CF48,
        0x4E0FFBB8,
        0x72AAD10D,
        0x26C53A3D,
        0xF2BCE0F6,
        0xB4557581,
        0x4A257FDD,
        0x8C3182A2,
        0xAB0B3B86,
        0x3D5DFB14,
        0x4F103634,
        0xD37B52D7,
        0x444EFF16,
        0xEB0A33D1,
        0x6CA86F6E,
        0x00284BA7,
        0x08387CFA,
        0x5FB37586,
    ];

    private static readonly int[][] Con =
    [
        [2, 0, 3, 1],
        [1, 3, 2, 0],
        [3, 2, 1, 0],
        [2, 3, 1, 0],
    ];

    private static readonly int[][] Order =
    [
        [0, 9, 14, 15, 4, 13, 2, 7, 8, 1, 6, 3, 12, 5, 10, 11],
        [0, 9, 14, 11, 4, 13, 2, 3, 8, 1, 6, 15, 12, 5, 10, 7],
        [0, 9, 14, 3, 4, 13, 2, 15, 8, 1, 6, 11, 12, 5, 10, 7],
        [0, 9, 14, 15, 4, 13, 2, 3, 8, 1, 6, 11, 12, 5, 10, 7],
    ];

    private static readonly uint[] InitialWords = [0xBBB5DE72, 0xD4638D5B, 0x92A5F73B, 0x89F8A1C9];
    private static readonly int[] Wire = [6, 5, 3, 4, 2, 7, 1, 0];
    private static readonly int[] Compact = [1, 7, 3, 6, 2, 0, 4, 5];

    private static readonly int[] V5Chosen = [96, 1, 3, 4, 0, 6, 5, 2, 0, 7, 7];
    private static readonly uint[] V5Initials =
    [
        0x7ABA4FC8,
        0x67166507,
        0x6403FA00,
        0x340F512F,
        984304912,
        3005047866,
        2874125293,
        2152413264,
    ];

    // 进程级稳定的 Nonce 与启动时间（与官方客户端行为对齐，防止被服务端风控判空）
    private static readonly string ProcessNonceBase64 = Convert.ToBase64String(
        RandomNumberGenerator.GetBytes(18)
    )[..24];
    private static readonly long ProcessStartMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    private static readonly long s_processSeed = RandomNumberGenerator.GetInt32(0, int.MaxValue);
    private static readonly long s_pid = 3000L + (s_processSeed % 25000L);
    private static readonly long s_ppid = 500L + ((s_processSeed / 25000L) % 700L);
    private static long s_medusaCounter = 20L + (s_processSeed % 100L);

    private static readonly uint[] F13V5Iv = [0x79E0F2FBu, 0xC8B52570u, 0xEBC2F8CDu, 0x7C104D93u];
    private static readonly uint[] F13V5Final =
    [
        0x19BE4866u,
        0xE85986B4u,
        0xE19B326Eu,
        0x71D1D7D4u,
    ];
    private static readonly byte[] F13V5Pad = [0x84, 0x96, 0x77, 0x9D, 0xD4, 0x15, 0x0B, 0xF8];
    private static readonly uint[] F13V5K =
    [
        0xA7AEFE20u,
        0x7149F1D6u,
        0x47E4CA07u,
        0xE9B58F67u,
        0x93B924DEu,
        0xC614D0F5u,
        0x38AFE0EFu,
        0xB2BBAD73u,
        0xE24444C3u,
        0x9D3AEC9Bu,
        0xDF7B37E4u,
        0xD8B16D40u,
        0xF8AC31B8u,
        0x76B9A90Bu,
        0x31D833EEu,
        0x953FCE64u,
        0x6A6B2B48u,
        0x8C138276u,
        0x6D24A010u,
        0x18DA124Bu,
        0xBBEB82EEu,
        0x39F7EA56u,
        0x149F4FE1u,
        0x229946BCu,
        0x0327F309u,
        0xF4F50E66u,
        0x62D569AAu,
        0x78419F92u,
        0x4DB088A7u,
        0x7430A018u,
        0xF31D88F4u,
        0x2F4ED651u,
        0x9B13FE59u,
        0x45C5910Du,
        0x374BF0ECu,
        0xD5A5B69Eu,
        0xEFACEB16u,
        0x714F4811u,
        0x4C98233Bu,
        0xC9E6E7B1u,
        0xD0623B3Fu,
        0xDF5E4F6Fu,
        0xCCB31244u,
        0xADDAB856u,
        0x6FAF9C9Eu,
        0x62804E10u,
        0x6FA7E29Du,
        0x7E429D51u,
        0xCDB31E01u,
        0xB339E419u,
        0xE497A8A3u,
        0xEBECA6BCu,
        0x1746CD57u,
        0xFBF4F54Au,
        0xD5EA2A8Bu,
        0xB4F02ED2u,
        0x0512B192u,
        0xEFAD4D29u,
        0xD59BEC05u,
        0x2A1436E2u,
        0xFAEA73C1u,
        0x1EBDBAE8u,
        0x8FF257BDu,
        0x2D59351Du,
    ];
    private static readonly int[] F13V5Order =
    [
        0,
        1,
        2,
        3,
        4,
        5,
        6,
        7,
        8,
        9,
        10,
        11,
        12,
        13,
        14,
        15,
        0,
        10,
        5,
        14,
        3,
        4,
        15,
        13,
        6,
        1,
        12,
        8,
        9,
        7,
        11,
        2,
        8,
        10,
        3,
        1,
        14,
        3,
        7,
        2,
        5,
        0,
        13,
        9,
        11,
        4,
        15,
        12,
        8,
        9,
        15,
        10,
        2,
        6,
        5,
        13,
        13,
        1,
        7,
        3,
        11,
        14,
        4,
        12,
    ];
    private static readonly int[] F13V5Shift =
    [
        7,
        12,
        17,
        22,
        7,
        12,
        17,
        22,
        7,
        12,
        17,
        22,
        7,
        12,
        17,
        22,
        5,
        9,
        14,
        20,
        5,
        9,
        14,
        20,
        5,
        9,
        14,
        20,
        5,
        9,
        14,
        20,
        4,
        11,
        16,
        23,
        4,
        11,
        16,
        23,
        4,
        11,
        16,
        23,
        4,
        11,
        16,
        23,
        6,
        10,
        15,
        21,
        6,
        10,
        15,
        21,
        6,
        10,
        15,
        21,
        6,
        10,
        15,
        21,
    ];

    /// <summary>尝试计算通用 V5 请求的 field13（支持分支 5 与分支 12）。</summary>
    internal static bool TryHashF13V5(
        ReadOnlySpan<byte> querySm3,
        ReadOnlySpan<byte> bodyMd5,
        uint timestamp,
        Span<byte> destination
    )
    {
        if (destination.Length < 20)
        {
            throw new ArgumentException("field13 缓冲区至少需要 20 字节。", nameof(destination));
        }

        Span<byte> tsLe = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(tsLe, timestamp);
        uint variant = GetIv(GetIv(GetIv(0x20230928u, querySm3), bodyMd5), tsLe) & 15u;
        if (variant == 12)
        {
            HashF13V5(querySm3, bodyMd5, timestamp, destination);
            return true;
        }

        if (variant == 5)
        {
            HashF13V5HeadMd5(querySm3, bodyMd5, timestamp, destination[..16]);
            HashF13Tail(destination[..16], destination.Slice(16, 4));
            return true;
        }

        return false;
    }

    private static uint GetIv(uint iv, ReadOnlySpan<byte> data)
    {
        uint value = iv;
        for (int i = 0; i < data.Length; i++)
        {
            byte b = data[i];
            if ((i & 1) == 0)
            {
                value = (value >> 4) ^ value ^ (value << 6) ^ b;
            }
            else
            {
                value = ~((value >> 7) ^ value ^ (b | (value << 12)));
            }
        }
        return value;
    }

    private static void HashF13V5HeadMd5(
        ReadOnlySpan<byte> querySm3,
        ReadOnlySpan<byte> bodyMd5,
        uint timestamp,
        Span<byte> destination
    )
    {
        Span<byte> input = stackalloc byte[52];
        querySm3[..32].CopyTo(input[..32]);
        bodyMd5[..16].CopyTo(input.Slice(32, 16));
        BinaryPrimitives.WriteUInt32LittleEndian(input.Slice(48, 4), timestamp);

        Span<byte> pad = stackalloc byte[8];
        int rorCount = (int)((unchecked(timestamp - 1u)) & 7u);
        for (int i = 0; i < 8; i++)
        {
            byte v = F13V5Pad[i];
            pad[i] = rorCount == 0 ? v : (byte)((v >> rorCount) | (v << (8 - rorCount)));
        }

        Span<uint> m =
        [
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(36, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(32, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(pad.Slice(0, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(24, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(40, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(28, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(pad.Slice(4, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(44, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(0, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(4, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(8, 4)),
            0x1A0u,
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(48, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(16, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(20, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(12, 4)),
        ];

        int ivShift = (int)((unchecked(timestamp + 2u)) & 31u);
        Span<uint> iv =
        [
            BitOperations.RotateRight(F13V5Iv[0], ivShift),
            BitOperations.RotateRight(F13V5Iv[1], ivShift),
            BitOperations.RotateRight(F13V5Iv[2], ivShift),
            BitOperations.RotateRight(F13V5Iv[3], ivShift),
        ];

        uint a = iv[0];
        uint b = iv[1];
        uint c = iv[2];
        uint d = iv[3];

        for (int i = 0; i < 64; i++)
        {
            uint f = (i / 16) switch
            {
                0 => d ^ (b & (c ^ d)),
                1 => c ^ (d & (b ^ c)),
                2 => b ^ c ^ d,
                _ => c ^ (b | ~d),
            };
            int kShift = (int)((unchecked(timestamp + 3u + (uint)(i / 16))) & 31u);
            uint k = BitOperations.RotateRight(F13V5K[i], kShift);
            uint x = unchecked(a + f + m[F13V5Order[i]] + k);
            uint nextB = unchecked(b + BitOperations.RotateLeft(x, F13V5Shift[i]));
            a = d;
            d = c;
            c = b;
            b = nextB;
        }

        int finalShift = (int)((unchecked(timestamp + 8u)) & 31u);
        Span<uint> state = [a, b, c, d];
        for (int i = 0; i < 4; i++)
        {
            uint word =
                unchecked(iv[i] + state[i]) ^ BitOperations.RotateRight(F13V5Final[i], finalShift);
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(i * 4, 4), word);
        }
    }

    /// <summary>为通用 V5 App 请求生成真机布局（全零风险标志）的 X-Medusa 签名。</summary>
    internal static string SignAppRequestV5(
        ReadOnlySpan<byte> querySm3,
        ReadOnlySpan<byte> f13,
        uint timestamp,
        string deviceId,
        string appVersion,
        string model,
        string brand,
        string osVersion,
        string channel,
        uint msgRandom,
        uint keyRandom,
        uint packRandom
    )
    {
        long nextCount = Interlocked.Increment(ref s_medusaCounter);
        uint effectiveMsg = msgRandom & 0x7FFFFFFFu;
        uint effectiveKey = keyRandom & 0x7FFFFFFFu;
        uint effectivePack = packRandom & 0x7FFFFFFFu;
        long uptime = Math.Max(1L, timestamp - (ProcessStartMs / 1000L));
        long nowMillis = (timestamp * 1000L) + (effectiveMsg % 1000u);

        ProtoWriter deviceInfo = new(stackalloc byte[384]);
        WriteDeviceInfo(
            ref deviceInfo,
            deviceId,
            ProcessStartMs,
            nowMillis,
            osVersion,
            model,
            brand
        );

        string effectiveAppVersion = string.IsNullOrEmpty(appVersion) ? "!notset!" : appVersion;
        ProtoWriter env = new(stackalloc byte[512]);
        env.WriteSigned(1, uptime);
        env.WriteBytes(6, StaticBugfixStr);
        env.WriteSigned(7, s_pid);
        env.WriteString(
            8,
            string.IsNullOrEmpty(channel) ? PhoenixReadDeviceProfile.Channel : channel
        );
        env.WriteBytes(12, deviceInfo.WrittenSpan);
        env.WriteString(14, effectiveAppVersion);
        env.WriteSigned(15, s_ppid);
        env.WriteSigned(18, timestamp + 766353820L);
        env.WriteSigned(19, timestamp + 16L);
        env.WriteSigned(20, timestamp - 1072050540L);

        ProtoWriter sub15 = new(stackalloc byte[32]);
        sub15.WriteSigned(1, nextCount);
        sub15.WriteSigned(2, 5);
        sub15.WriteSigned(3, 694367);
        sub15.WriteSigned(5, 694367);

        ProtoWriter message = new(stackalloc byte[768]);
        message.WriteBytes(1, V5Magic);
        message.WriteSigned(2, 5);
        message.WriteSigned(3, effectiveMsg);
        message.WriteBytes(4, StaticAppIdBytes);
        message.WriteString(5, deviceId);
        message.WriteBytes(6, StaticV5LicenseBytes);
        message.WriteString(7, appVersion);
        message.WriteBytes(8, StaticVersionMlStr);
        message.WriteSigned(9, 0x040A0300);
        message.WriteBytes(10, StaticDeviceFlags);
        message.WriteSigned(12, timestamp);
        message.WriteBytes(13, f13);
        message.WriteBytes(14, querySm3[..6]);
        message.WriteBytes(15, sub15.WrittenSpan);
        message.WriteSigned(17, timestamp);
        message.WriteBytes(20, StaticNoneStr);
        message.WriteSigned(21, 369);
        message.WriteBytes(23, env.WrittenSpan);
        message.WriteBytes(24, StaticTag24Json);

        return SealMedusaV5(
            message.WrittenSpan,
            StaticDeviceFlags,
            querySm3,
            f13,
            timestamp,
            effectiveKey,
            effectivePack
        );
    }

    /// <summary>为 V5 播放请求生成 X-Medusa 签名。</summary>
    public static string SignV5(
        string fullUrl,
        byte[] gzipBody,
        uint timestamp,
        string deviceId,
        string? osVersion = null,
        string? deviceType = null,
        string? version = null,
        string? channel = null
    ) =>
        GenerateMedusaCore(
            fullUrl,
            gzipBody,
            timestamp,
            deviceId,
            ProcessNonceBase64,
            ProcessStartMs,
            (uint)RandomNumberGenerator.GetInt32(0, int.MaxValue),
            BinaryPrimitives.ReadUInt32LittleEndian(RandomNumberGenerator.GetBytes(4)),
            BinaryPrimitives.ReadUInt32LittleEndian(RandomNumberGenerator.GetBytes(4)),
            osVersion,
            deviceType,
            version,
            channel
        );

    /// <summary>V5 Medusa 核心算法（支持外部指定设备参数，便于黄金测试向量回归与统一设备配置）。</summary>
    public static string GenerateMedusaCore(
        string fullUrl,
        byte[] gzipBody,
        uint timestamp,
        string deviceId,
        string nonceB64,
        long startMs,
        uint msgRandom,
        uint nonce,
        uint packRand,
        string? osVersion = null,
        string? deviceType = null,
        string? version = null,
        string? channel = null
    )
    {
        string queryStr = fullUrl.Contains('?')
            ? fullUrl[(fullUrl.IndexOf('?') + 1)..]
            : string.Empty;

        string effectiveOs = osVersion
            ?? ExtractParam(queryStr, "os_version")
            ?? PhoenixReadDeviceProfile.OsVersion;
        string effectiveDevice = deviceType
            ?? ExtractParam(queryStr, "device_type")
            ?? PhoenixReadDeviceProfile.DeviceModel;
        string effectiveVersion = version
            ?? ExtractParam(queryStr, "version_name")
            ?? PhoenixReadDeviceProfile.VersionName;
        string effectiveChannel = channel
            ?? ExtractParam(queryStr, "channel")
            ?? PhoenixReadDeviceProfile.Channel;
        string effectiveDeviceId =
            !string.IsNullOrEmpty(deviceId) && deviceId != "0"
                ? deviceId
                : ExtractParam(queryStr, "device_id") ?? deviceId;

        Span<byte> querySm3 = stackalloc byte[32];
        int byteCount = Encoding.UTF8.GetByteCount(queryStr);
        byte[]? rented = null;
        Span<byte> queryBytes =
            byteCount <= 2048
                ? stackalloc byte[byteCount]
                : (rented = ArrayPool<byte>.Shared.Rent(byteCount));
        try
        {
            int written = Encoding.UTF8.GetBytes(queryStr, queryBytes);
            Sm3.Compute(queryBytes[..written], querySm3);
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<byte>.Shared.Return(rented, clearArray: true);
            }
        }

        Span<byte> bodyMd5 = stackalloc byte[16];
        if (gzipBody.Length == 0)
        {
            bodyMd5.Clear();
        }
        else
        {
            MD5.HashData(gzipBody, bodyMd5);
        }

        Span<byte> f13 = stackalloc byte[20];
        HashF13V5(querySm3, bodyMd5, timestamp, f13);

        byte[] flags = StaticFlags;
        long started = startMs <= 0 ? ProcessStartMs : startMs;

        // Protobuf deviceInfo (emulator layout accepted by server with field 21 = 369)
        ProtoWriter deviceInfo = new(stackalloc byte[384]);
        WriteEmulatorDeviceInfo(ref deviceInfo, effectiveDeviceId, started);

        // Protobuf env
        ProtoWriter env = new(stackalloc byte[512]);
        env.WriteBytes(6, StaticBugfixStr);
        env.WriteSigned(7, s_pid);
        env.WriteString(8, effectiveChannel);
        env.WriteBytes(12, deviceInfo.WrittenSpan);
        env.WriteString(14, "!notset!");
        env.WriteSigned(15, s_ppid);
        env.WriteSigned(18, timestamp + 766353820L);
        env.WriteSigned(19, timestamp + 16L);
        env.WriteSigned(20, timestamp - 1072050540L);

        ProtoWriter sub15 = new(stackalloc byte[32]);
        sub15.WriteSigned(1, 694367);
        sub15.WriteSigned(2, 694367);
        sub15.WriteSigned(3, 694367);
        sub15.WriteSigned(5, 694367);

        // Protobuf message
        ProtoWriter message = new(stackalloc byte[768]);
        message.WriteBytes(1, V5Magic);
        message.WriteSigned(2, 5);
        message.WriteSigned(3, msgRandom);
        message.WriteBytes(4, StaticAppIdBytes);
        message.WriteString(5, effectiveDeviceId);
        message.WriteBytes(6, StaticV5LicenseBytes);
        message.WriteBytes(8, StaticVersionMlStr);
        message.WriteSigned(9, 0x040A0300);
        message.WriteBytes(10, flags);
        message.WriteSigned(12, timestamp);
        message.WriteBytes(13, f13);
        message.WriteBytes(14, querySm3[..6]);
        message.WriteBytes(15, sub15.WrittenSpan);
        message.WriteSigned(17, timestamp);
        message.WriteBytes(20, StaticNoneStr);
        message.WriteSigned(21, 369);
        message.WriteBytes(23, env.WrittenSpan);
        message.WriteBytes(24, StaticTag24Json);

        return SealMedusaV5(message.WrittenSpan, flags, querySm3, f13, timestamp, nonce, packRand);
    }

    private static string SealMedusaV5(
        ReadOnlySpan<byte> message,
        byte[] flags,
        ReadOnlySpan<byte> querySm3,
        ReadOnlySpan<byte> f13,
        uint timestamp,
        uint nonce,
        uint packRand
    )
    {
        Span<byte> nonceLe = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(nonceLe, nonce);

        Span<byte> sm3KeyInput = stackalloc byte[V5SignKey.Length + 4 + V5SignKey.Length];
        V5SignKey.CopyTo(sm3KeyInput);
        nonceLe.CopyTo(sm3KeyInput[V5SignKey.Length..]);
        V5SignKey.CopyTo(sm3KeyInput[(V5SignKey.Length + 4)..]);

        Span<byte> keySm3 = stackalloc byte[32];
        Sm3.Compute(sm3KeyInput, keySm3);

        uint high = (nonce >> 16) & 255;
        uint seedVal = ~(((high << 11) | (nonce >> 24)) ^ (high >> 5) ^ high);
        Span<byte> seedBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(seedBytes, seedVal);

        byte[] packed = new byte[9 + flags.Length + message.Length + 2];
        Span<byte> combined = packed.AsSpan(9, flags.Length + message.Length);
        flags.CopyTo(combined);
        XmXor(message, keySm3, combined[flags.Length..]);
        combined.Reverse();

        for (int i = 0; i < combined.Length; i++)
        {
            combined[i] ^= seedBytes[(~i) & 3];
        }

        uint check = 0x18000001u | ((querySm3[0] & 63u) << 14) | ((f13[0] & 63u) << 8);

        packed[0] = 0xCA;
        BinaryPrimitives.WriteUInt32LittleEndian(packed.AsSpan(1, 4), packRand);
        BinaryPrimitives.WriteUInt32LittleEndian(packed.AsSpan(5, 4), check);
        packed[^2] = (byte)((nonce >> 16) & 0xFF);
        packed[^1] = (byte)((nonce >> 24) & 0xFF);

        byte[] encrypted = AesV3Encrypt(packed, StaticEncKey, StaticEncIv, timestamp);

        byte[] result = new byte[4 + V5Magic.Length + 4 + encrypted.Length];
        Span<byte> prefix = result.AsSpan(0, 4 + V5Magic.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(prefix, 5);
        V5Magic.CopyTo(prefix[4..]);

        for (int i = 0; i < prefix.Length; i++)
        {
            prefix[i] ^= (byte)(timestamp >> ((i & 3) * 8));
        }

        result[prefix.Length] = (byte)(nonce & 0xFF);
        result[prefix.Length + 1] = (byte)((nonce >> 8) & 0xFF);
        result[prefix.Length + 2] = 0;
        result[prefix.Length + 3] = 1;
        encrypted.CopyTo(result, prefix.Length + 4);

        return Convert.ToBase64String(result);
    }

    internal static string MedusaV5Token(string nonce)
    {
        if (nonce.Length == 25 && nonce[0] == 'A')
        {
            return nonce;
        }
        if (nonce.Length >= 24)
        {
            return "A" + nonce[..24];
        }
        return "A" + nonce + new string('A', 24 - nonce.Length);
    }

    private static void DeriveDeviceMetrics(
        string deviceId,
        out float storage,
        out float freeStorage,
        out float memory,
        out float freeMemory,
        out long installMillis
    )
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes("medusa-device\0" + deviceId));
        ulong Pick(int idx, ulong mod) =>
            BinaryPrimitives.ReadUInt32LittleEndian(hash.AsSpan(idx * 4, 4)) % mod;

        ReadOnlySpan<float> storageOptions = [106.83f, 108.57f, 229.36f, 233.91f, 487.62f];
        storage = storageOptions[(int)Pick(0, 5)] + Pick(1, 400) / 1000f;

        ReadOnlySpan<float> memoryOptions = [5.37f, 7.42f, 11.18f, 15.07f];
        memory = memoryOptions[(int)Pick(2, 4)] + Pick(3, 90) / 1000f;

        freeStorage = storage * (0.25f + Pick(5, 500) / 1000f);
        freeMemory = 0.35f + Pick(6, 900) / 1000f;

        const long DayMs = 86_400_000L;
        const long Anchor = 1795440816000L;
        installMillis = Anchor - DayMs - (long)Pick(4, 20 * DayMs);
    }

    internal static byte[] EncodeDeviceInfo(
        string deviceId,
        string nonceB64,
        long startMs,
        string osVersion,
        string deviceType
    ) =>
        EncodeDeviceInfo(
            deviceId,
            startMs,
            startMs,
            osVersion,
            deviceType,
            PhoenixReadDeviceProfile.DeviceBrand
        );

    internal static byte[] EncodeDeviceInfo(
        string deviceId,
        string secToken,
        long startMs,
        long nowMs,
        string osVersion,
        string deviceType,
        string? deviceBrand = null
    ) => EncodeDeviceInfo(deviceId, startMs, nowMs, osVersion, deviceType, deviceBrand);

    internal static byte[] EncodeEmulatorDeviceInfo(string deviceId, long launchMillis)
    {
        ProtoWriter writer = new(stackalloc byte[384]);
        WriteEmulatorDeviceInfo(ref writer, deviceId, launchMillis);
        return writer.WrittenSpan.ToArray();
    }

    private static void WriteEmulatorDeviceInfo(
        ref ProtoWriter writer,
        string deviceId,
        long launchMillis
    )
    {
        const string notSet = "!notset!";
        const int unsetInt = -999999;

        writer.WriteSigned(1, 1);
        writer.WriteBytes(3, StaticAppIdBytes);
        writer.WriteString(4, deviceId);

        for (int tag = 5; tag <= 40; tag++)
        {
            if (
                tag == 5
                || tag == 6
                || (tag >= 11 && tag <= 13)
                || tag == 15
                || tag == 22
                || (tag >= 30 && tag <= 37)
            )
            {
                writer.WriteString(tag, notSet);
            }
            else if (
                (tag >= 7 && tag <= 10)
                || tag == 14
                || (tag >= 23 && tag <= 25)
                || tag == 27
                || tag == 29
                || tag == 38
            )
            {
                writer.WriteSigned(tag, unsetInt);
            }
            else if (tag >= 16 && tag <= 21)
            {
                writer.WriteFloat(tag, unsetInt);
            }
            else if (tag == 26 || tag == 28 || tag == 40)
            {
                writer.WriteSigned(tag, launchMillis);
            }
        }
    }

    internal static byte[] EncodeDeviceInfo(
        string deviceId,
        long launchMillis,
        long nowMillis,
        string osVersion,
        string deviceType,
        string? deviceBrand = null
    )
    {
        ProtoWriter writer = new(stackalloc byte[384]);
        WriteDeviceInfo(
            ref writer,
            deviceId,
            launchMillis,
            nowMillis,
            osVersion,
            deviceType,
            deviceBrand
        );
        return writer.WrittenSpan.ToArray();
    }

    private static void WriteDeviceInfo(
        ref ProtoWriter writer,
        string deviceId,
        long launchMillis,
        long nowMillis,
        string osVersion,
        string deviceType,
        string? deviceBrand
    )
    {
        string brand = string.IsNullOrEmpty(deviceBrand)
            ? PhoenixReadDeviceProfile.DeviceBrand
            : deviceBrand;
        string model = string.IsNullOrEmpty(deviceType)
            ? PhoenixReadDeviceProfile.DeviceModel
            : deviceType;
        string os = string.IsNullOrEmpty(osVersion)
            ? PhoenixReadDeviceProfile.OsVersion
            : osVersion;

        DeriveDeviceMetrics(
            deviceId,
            out float storage,
            out float freeStorage,
            out float memory,
            out float freeMemory,
            out long installMillis
        );

        const string notSet = "!notset!";
        const string noPerm = "!noperm!";
        const int noPermInt = -888888;

        writer.WriteSigned(1, 1);
        writer.WriteString(3, AppId);
        writer.WriteString(4, deviceId);
        writer.WriteString(5, notSet);
        writer.WriteString(6, noPerm);
        writer.WriteSigned(7, noPermInt);
        writer.WriteSigned(8, noPermInt);
        writer.WriteSigned(9, 2);
        writer.WriteSigned(10, noPermInt);
        writer.WriteString(11, notSet);
        writer.WriteString(12, "Asia/Shanghai,8");
        writer.WriteString(13, "zh_CN");
        writer.WriteSigned(14, 8);
        writer.WriteFloat(16, storage);
        writer.WriteFloat(17, freeStorage);
        writer.WriteFloat(18, memory);
        writer.WriteFloat(19, freeMemory);
        writer.WriteFloat(20, storage * 2f);
        writer.WriteFloat(21, freeStorage * 2f);
        writer.WriteString(22, os);
        writer.WriteSigned(23, 60);
        writer.WriteSigned(24, 10);
        writer.WriteSigned(25, installMillis);
        writer.WriteSigned(26, launchMillis + 540L);
        writer.WriteSigned(27, installMillis);
        writer.WriteSigned(28, nowMillis);
        writer.WriteSigned(29, 1);
        writer.WriteString(30, model);
        writer.WriteString(31, brand);
        writer.WriteString(32, notSet);
        writer.WriteString(33, notSet);
        writer.WriteString(34, notSet);
        writer.WriteString(35, brand);
        writer.WriteString(36, notSet);
        writer.WriteSigned(38, 3);
        writer.WriteSigned(40, launchMillis);
    }

    internal static byte[] HashF13V5(
        ReadOnlySpan<byte> querySm3,
        ReadOnlySpan<byte> bodyMd5,
        uint timestamp
    )
    {
        byte[] result = new byte[20];
        HashF13V5(querySm3, bodyMd5, timestamp, result);
        return result;
    }

    private static void HashF13V5(
        ReadOnlySpan<byte> querySm3,
        ReadOnlySpan<byte> bodyMd5,
        uint timestamp,
        Span<byte> destination
    )
    {
        if (destination.Length < 20)
        {
            throw new ArgumentException("field13 缓冲区至少需要 20 字节。", nameof(destination));
        }

        const uint ivV1 = 0x9D4A97C2u;
        uint countV1 = (ivV1 + timestamp + 1) & 255;
        uint countV2 = ivV1 + timestamp;

        Span<uint> tt = stackalloc uint[64];
        for (int i = 0; i < 64; i++)
        {
            tt[i] = BitOperations.RotateRight(HashTable[i], (int)countV1);
        }

        int shift = (int)((countV2 + 2) & 7);
        Span<byte> pad =
        [
            (byte)(((0xFA | (0xFA << 8)) >> shift) & 0xFF),
            (byte)(((0x45 | (0x45 << 8)) >> shift) & 0xFF),
            (byte)(((0x61 | (0x61 << 8)) >> shift) & 0xFF),
            (byte)(((0xD7 | (0xD7 << 8)) >> shift) & 0xFF),
        ];

        Span<byte> data = stackalloc byte[64];
        querySm3[..32].CopyTo(data[..32]);
        bodyMd5[..16].CopyTo(data.Slice(32, 16));
        BinaryPrimitives.WriteUInt32LittleEndian(data.Slice(48, 4), timestamp);
        pad.CopyTo(data[52..]);
        data[56] = 0;
        data[57] = 0;
        data[58] = 0;
        data[59] = 0;
        data[60] = 0;
        data[61] = 0;
        data[62] = 0x01;
        data[63] = 0xa0;

        Span<uint> di = stackalloc uint[128];
        for (int i = 0; i < 16; i++)
        {
            di[i] = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(i * 4, 4));
        }

        for (int i = 0; i < 112; i++)
        {
            uint x = di[i + 1];
            uint y = di[i + 14];
            uint xRot =
                BitOperations.RotateLeft(x, 14) ^ BitOperations.RotateLeft(x, 25) ^ (x >> 3);
            uint yRot =
                BitOperations.RotateLeft(y, 13) ^ BitOperations.RotateLeft(y, 15) ^ (y >> 10);
            di[16 + i] = di[i] + di[i + 9] + xRot + yRot;
        }

        Span<uint> initial = stackalloc uint[8];
        for (int i = 0; i < 8; i++)
        {
            initial[i] = BitOperations.RotateRight(V5Initials[i], (int)(countV2 & 31));
        }

        Span<uint> d = stackalloc uint[8];
        initial.CopyTo(d);
        for (int i = 0; i < V5Chosen[0]; i++)
        {
            int b = unchecked((int)ivV1) + i;
            uint n1 = ((d[V5Chosen[3]] ^ d[V5Chosen[4]]) & d[V5Chosen[1]]) ^ d[V5Chosen[3]];
            uint n2 =
                BitOperations.RotateLeft(d[V5Chosen[1]], 26)
                ^ BitOperations.RotateLeft(d[V5Chosen[1]], 21)
                ^ BitOperations.RotateLeft(d[V5Chosen[1]], 7);
            uint n4 = unchecked(
                (uint)((int)di[b & 127] + (int)n1 + (int)n2 + (int)tt[b & 63] + (int)d[V5Chosen[5]])
            );
            uint n5 =
                BitOperations.RotateLeft(d[V5Chosen[2]], 30)
                ^ BitOperations.RotateLeft(d[V5Chosen[2]], 19)
                ^ BitOperations.RotateLeft(d[V5Chosen[2]], 10);
            uint n6 =
                (d[V5Chosen[2]] & d[V5Chosen[6]])
                | ((d[V5Chosen[2]] | d[V5Chosen[6]]) & d[V5Chosen[7]]);

            uint old = d[V5Chosen[9]];
            uint last = d[7];
            for (int k = 7; k > 0; k--)
            {
                d[k] = d[k - 1];
            }
            d[0] = last;
            d[V5Chosen[10]] = unchecked((uint)((int)n5 + (int)n6 + (int)n4));
            d[V5Chosen[8]] = unchecked((uint)((int)old + (int)n4));
        }

        Span<byte> ret = stackalloc byte[32];
        for (int i = 0; i < 8; i++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(ret.Slice(i * 4, 4), d[i] + initial[i]);
        }

        Span<byte> folded = destination[..16];
        for (int i = 0; i < 16; i++)
        {
            folded[i] = (byte)(ret[i] ^ ret[16 + i]);
        }

        HashF13Tail(folded, destination.Slice(16, 4));
    }

    internal static void HashF13Tail(ReadOnlySpan<byte> head, Span<byte> destination)
    {
        uint hash = 0x20220420u;
        for (int i = 0; i < 8; i++)
        {
            if ((i & 1) == 0)
            {
                hash = (hash << 7) ^ head[i] ^ (hash >> 3) ^ hash;
            }
            else
            {
                hash = ~(((hash << 11) | head[i]) ^ (hash >> 5) ^ hash);
            }
        }
        BinaryPrimitives.WriteUInt32LittleEndian(destination, hash);
        destination[0] &= 0xdb;
        destination[3] ^= 1;
    }

    internal static byte[] HashF13Tail(ReadOnlySpan<byte> head)
    {
        byte[] tail = new byte[4];
        HashF13Tail(head, tail);
        return tail;
    }

    private static void XmXor(ReadOnlySpan<byte> data, ReadOnlySpan<byte> key, Span<byte> encoded)
    {
        int n = data.Length;
        for (int i = 0; i < n; i++)
        {
            int at = (i * 4) & 28;
            uint d0 = key[at];
            uint d1 = key[at + 1];
            uint v = data[i];
            uint d2 = (((v << 4) | (v >> 4)) & 255) + d0;
            d2 = (~d2) ^ d1;
            uint m = d2 & 255;
            d2 = ((m << 3) | (m >> 5)) & 255;
            d2 = (d2 + d1) & 255;
            d2 = (d2 ^ d0) & 255;
            encoded[n - i - 1] = (byte)(~d2);
        }

        byte last = (byte)(encoded[^1] ^ encoded[^2]);
        byte first = encoded[0];
        encoded[0] = (byte)((~last) + first);
        encoded[1] = (byte)((encoded[0] ^ encoded[^1] ^ 254) + encoded[1]);
        byte t = (byte)(((encoded[1] << 3) | (encoded[1] >> 5)) & 255);
        encoded[2] = (byte)(encoded[2] + (((last - first) ^ t ^ 2) & 255));

        for (int i = 0; i < n - 4; i++)
        {
            byte temp = (byte)(
                (((encoded[i + 2] << 3) | (encoded[i + 2] >> 5)) ^ encoded[i + 1] ^ (i + 3)) & 255
            );
            encoded[i + 3] = (byte)((~temp) + encoded[i + 3]);
        }

        encoded[^1] = (byte)(encoded[^1] ^ encoded[^2]);
        uint ssum = 0;
        for (int i = 1; i < n; i++)
        {
            ssum += encoded[i];
        }
        encoded[0] = (byte)((encoded[0] ^ encoded[1]) + ssum);
    }

    internal static byte[] AesV3Encrypt(byte[] source, byte[] key, byte[] iv, uint timestamp)
    {
        int word = (int)(timestamp & 3);
        ReadOnlySpan<byte> box = V5Sbox.AsSpan(word * 256, 256);
        int[] con = Con[word];
        int[] order = Order[word];
        uint initial = InitialWords[word];

        Span<byte> expanded = stackalloc byte[80];
        Span<byte> leInit = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(leInit, initial);
        for (int i = 0; i < 16; i++)
        {
            expanded[i] = (byte)(leInit[i % 4] ^ key[i % 16]);
        }

        int rounds = 8;
        for (int i = 4; i < 12; i++)
        {
            int at = 4 * (i - 1);
            byte a = expanded[at];
            byte b = expanded[at + 1];
            byte c = expanded[at + 2];
            byte d = expanded[at + 3];

            if ((i & 3) == 0)
            {
                byte t = (byte)(((initial >> (rounds & 24)) ^ box[b]) & 255);
                b = box[c];
                c = box[d];
                d = box[a];
                a = t;
            }
            rounds += 2;
            expanded[at + 4] = (byte)(a ^ expanded[at - 12]);
            expanded[at + 5] = (byte)(b ^ expanded[at - 11]);
            expanded[at + 6] = (byte)(c ^ expanded[at - 10]);
            expanded[at + 7] = (byte)(d ^ expanded[at - 9]);
        }

        Span<byte> pt = stackalloc byte[32];
        pt.Clear();
        for (int i = 0; i < 31; i++)
        {
            for (int j = 0; j < 8; j++)
            {
                int at = i * 8 + j;
                byte srcByte = (uint)at < (uint)source.Length ? source[at] : (byte)0;
                int bit = (srcByte >> Wire[j]) & 1;
                pt[i] |= (byte)(bit << Compact[j]);
            }
        }
        pt[31] = 1;

        Span<byte> fullKey = stackalloc byte[32];
        Span<byte> firstBlockInput = stackalloc byte[16];
        for (int i = 0; i < 16; i++)
        {
            firstBlockInput[i] = (byte)(pt[i] ^ iv[i]);
        }
        AesV3Block(firstBlockInput, fullKey.Slice(0, 16), expanded, box, con, order);

        Span<byte> secondBlockInput = stackalloc byte[16];
        for (int i = 0; i < 16; i++)
        {
            secondBlockInput[i] = (byte)(pt[16 + i] ^ fullKey[i]);
        }
        AesV3Block(secondBlockInput, fullKey.Slice(16, 16), expanded, box, con, order);

        byte[] finalBytes = new byte[1 + source.Length];
        finalBytes[0] = fullKey[31];
        source.CopyTo(finalBytes.AsSpan(1));
        Span<byte> result = finalBytes.AsSpan(1);

        for (int i = 0; i < 31; i++)
        {
            for (int j = 0; j < 8; j++)
            {
                int at = i * 8 + j;
                if ((uint)at < (uint)result.Length)
                {
                    byte cur = result[at];
                    result[at] = (byte)(
                        (cur & (~(1 << Wire[j]) & 0xFF))
                        | (((fullKey[i] >> Compact[j]) & 1) << Wire[j])
                    );
                }
            }
        }

        return finalBytes;
    }

    private static void AesV3Block(
        ReadOnlySpan<byte> value,
        Span<byte> output,
        ReadOnlySpan<byte> expanded,
        ReadOnlySpan<byte> box,
        int[] con,
        int[] order
    )
    {
        Span<byte> rows = stackalloc byte[16];
        value.CopyTo(rows);

        for (int i = 0; i < 4; i++)
        {
            int rowIdx = i * 4;
            int keyIdx = i * 4;
            for (int j = 0; j < 4; j++)
            {
                rows[rowIdx + j] ^= expanded[keyIdx + con[j]];
            }
        }

        Span<byte> before = stackalloc byte[16];

        for (int rnd = 1; rnd <= 2; rnd++)
        {
            for (int i = 0; i < 16; i++)
            {
                rows[i] = box[rows[i]];
            }

            rows.CopyTo(before);
            for (int i = 0; i < 4; i++)
            {
                int ci = con[i];
                for (int j = 0; j < 4; j++)
                {
                    rows[i * 4 + j] = before[ci * 4 + j];
                }
            }

            rows.CopyTo(before);
            for (int i = 0; i < 16; i++)
            {
                rows[i] = before[order[i]];
            }

            if (rnd == 1)
            {
                rows.CopyTo(before);
                for (int i = 0; i < 4; i++)
                {
                    int rowIdx = i * 4;
                    for (int j = 0; j < 4; j++)
                    {
                        rows[rowIdx + j] = before[rowIdx + con[j]];
                    }
                }

                static byte Xt(byte x) => (byte)(((x << 1) ^ ((x & 128) != 0 ? 0x1B : 0)) & 255);

                for (int i = 0; i < 4; i++)
                {
                    byte t = (byte)(rows[i] ^ rows[4 + i] ^ rows[8 + i] ^ rows[12 + i]);
                    byte u = rows[i];
                    rows[i] ^= (byte)(t ^ Xt((byte)(rows[i] ^ rows[4 + i])));
                    rows[4 + i] ^= (byte)(t ^ Xt((byte)(rows[4 + i] ^ rows[8 + i])));
                    rows[8 + i] ^= (byte)(t ^ Xt((byte)(rows[8 + i] ^ rows[12 + i])));
                    rows[12 + i] ^= (byte)(t ^ Xt((byte)(rows[12 + i] ^ u)));
                }
            }

            int off = rnd * 4;
            for (int i = 0; i < 4; i++)
            {
                int rowIdx = i * 4;
                int keyIdx = (off + i) * 4;
                for (int j = 0; j < 4; j++)
                {
                    rows[rowIdx + j] ^= expanded[keyIdx + con[j]];
                }
            }
        }

        for (int i = 0; i < 4; i++)
        {
            int rowIdx = i * 4;
            int keyIdx = (4 + i) * 4;
            for (int j = 0; j < 4; j++)
            {
                rows[rowIdx + j] ^= expanded[keyIdx + j];
            }
        }

        rows.CopyTo(output);
    }

    private static string? ExtractParam(string query, string key)
    {
        if (string.IsNullOrEmpty(query))
        {
            return null;
        }

        int start = 0;
        while (start < query.Length)
        {
            int eq = query.IndexOf('=', start);
            if (eq < 0)
            {
                break;
            }

            int next = query.IndexOf('&', eq);
            if (next < 0)
            {
                next = query.Length;
            }

            if (eq - start == key.Length && query.AsSpan(start, key.Length).SequenceEqual(key))
            {
                return Uri.UnescapeDataString(query.AsSpan(eq + 1, next - eq - 1));
            }

            start = next + 1;
        }

        return null;
    }
}
