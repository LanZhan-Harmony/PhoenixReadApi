using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using PhoenixReadApi.Internal.Infrastructure.Runtime;

namespace PhoenixReadApi.Internal.Infrastructure.Crypto;

internal readonly record struct NativeSignHeaders(
    string Khronos,
    string Gorgon,
    string Ladon,
    string Argus,
    string Helios,
    string Medusa
);

/// <summary>
/// 基于原生 C++23 + Unicorn (metasec_signer) 的按需懒加载签名器，用于纯 C# 签名受阻时的兜底。
/// </summary>
internal sealed partial class NativeMetasecSigner : IDisposable
{
    private const string DllName = "metasec_signer";

    private const string DefaultConfigJson =
        "[\""
        + PhoenixReadDeviceProfile.AidString
        + "\",\"\",\"\",\"10CS\\/42gNkYsyh4LRwuHcdVaVjG2i5BUsDfHUqCVBaxa\\/Bx60+MQutso9T7Ps\\/7BndgAAaVpcAAujIDjnIJHII740GgosokBd09F6HCAKmqaazJTJ2rc04TNl663tZDc6cEiCsesc73XvCq\\/XcM0s5BbW8VhXBjzutaaL+a9WT3a5mtor2CRVX3DT5KKaSSVqNXsH9JW+LnbyzIZeLlzHvvhhigsIgRC0K4ANnZAR49HZswPeF73VDxugL2v8aWxtx2jAA0wuFsx6fN5oMDk5aG0RMVzgu0RIyoMGQaF3LK7ezON\",\"v04.10.03.04-bugfix\",\""
        + PhoenixReadDeviceProfile.Channel
        + "\",\"\",\"\",\"\",\"\",\"0\",\"-1\",\"99999\",\"\",\"1\",[],[]]";

    private static readonly Lazy<NativeMetasecSigner?> SharedInstance = new(
        CreateSharedOrNull,
        LazyThreadSafetyMode.ExecutionAndPublication
    );

    static NativeMetasecSigner()
    {
        NativeLibrary.SetDllImportResolver(
            typeof(NativeMetasecSigner).Assembly,
            ResolveNativeLibrary
        );
    }

    private static nint ResolveNativeLibrary(
        string libraryName,
        Assembly assembly,
        DllImportSearchPath? searchPath
    )
    {
        if (!string.Equals(libraryName, DllName, StringComparison.Ordinal))
        {
            return 0;
        }

        if (NativeLibrary.TryLoad(libraryName, assembly, searchPath, out nint handle))
        {
            return handle;
        }

        string? rid = GetRuntimeFolder();
        string? fileName = GetNativeFileName();
        if (rid is not null && fileName is not null)
        {
            string candidate = Path.Combine(
                AppContext.BaseDirectory,
                "runtimes",
                rid,
                "native",
                fileName
            );
            if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out handle))
            {
                return handle;
            }
        }

        return 0;
    }

    private static string? GetRuntimeFolder()
    {
        Architecture arch = RuntimeInformation.ProcessArchitecture;
        if (OperatingSystem.IsWindows())
        {
            return arch switch
            {
                Architecture.X64 => "win-x64",
                Architecture.Arm64 => "win-arm64",
                _ => null,
            };
        }
        if (OperatingSystem.IsLinux())
        {
            return arch switch
            {
                Architecture.X64 => "linux-x64",
                Architecture.Arm64 => "linux-arm64",
                _ => null,
            };
        }
        if (OperatingSystem.IsMacOS())
        {
            return arch switch
            {
                Architecture.X64 => "osx-x64",
                Architecture.Arm64 => "osx-arm64",
                _ => null,
            };
        }
        return null;
    }

    private static string? GetNativeFileName()
    {
        if (OperatingSystem.IsWindows())
        {
            return "metasec_signer.dll";
        }
        if (OperatingSystem.IsLinux())
        {
            return "libmetasec_signer.so";
        }
        if (OperatingSystem.IsMacOS())
        {
            return "libmetasec_signer.dylib";
        }
        return null;
    }

    private readonly Lock _signLock = new();
    private nint _handle;

    private NativeMetasecSigner(string config)
    {
        Span<byte> err = stackalloc byte[512];
        int rc = Native.ms_signer_create(config, out _handle, err, (nuint)err.Length);
        if (rc != 0 || _handle == 0)
        {
            throw new InvalidOperationException(
                $"metasec_signer init failed ({rc}): {DecodeCString(err)}"
            );
        }
    }

    internal static bool IsAvailable => SharedInstance.Value is not null;

    /// <summary>尝试使用原生 metasec_signer 为指定 URL 和请求体生成六神签名头。</summary>
    internal static bool TrySign(string url, ReadOnlySpan<byte> body, out NativeSignHeaders headers)
    {
        NativeMetasecSigner? instance = SharedInstance.Value;
        if (instance is null)
        {
            headers = default;
            return false;
        }

        return instance.TrySignCore(url, body, out headers);
    }

    private bool TrySignCore(string url, ReadOnlySpan<byte> body, out NativeSignHeaders headers)
    {
        if (_handle == 0)
        {
            headers = default;
            return false;
        }

        Span<byte> err = stackalloc byte[512];
        Span<byte> outText = stackalloc byte[4096];
        int rc;
        lock (_signLock)
        {
            if (_handle == 0)
            {
                headers = default;
                return false;
            }

            rc = Native.ms_signer_sign_text(
                _handle,
                url,
                body,
                (nuint)body.Length,
                outText,
                (nuint)outText.Length,
                err,
                (nuint)err.Length
            );
        }
        if (rc != 0)
        {
            headers = default;
            return false;
        }

        int nullIdx = outText.IndexOf((byte)0);
        ReadOnlySpan<byte> raw = nullIdx >= 0 ? outText[..nullIdx] : outText;

        string khronos = string.Empty;
        string gorgon = string.Empty;
        string ladon = string.Empty;
        string argus = string.Empty;
        string helios = string.Empty;
        string medusa = string.Empty;

        int pos = 0;
        while (pos < raw.Length)
        {
            int nl = raw[pos..].IndexOf((byte)'\n');
            ReadOnlySpan<byte> line = nl >= 0 ? raw.Slice(pos, nl) : raw[pos..];
            pos = nl >= 0 ? pos + nl + 1 : raw.Length;

            if (!line.IsEmpty && line[^1] == (byte)'\r')
            {
                line = line[..^1];
            }

            int eq = line.IndexOf((byte)'=');
            if (eq <= 0)
            {
                continue;
            }

            ReadOnlySpan<byte> key = line[..eq];
            ReadOnlySpan<byte> value = line[(eq + 1)..];

            if (AsciiEqualsIgnoreCase(key, "X-Khronos"u8))
            {
                khronos = Encoding.UTF8.GetString(value);
            }
            else if (AsciiEqualsIgnoreCase(key, "X-Gorgon"u8))
            {
                gorgon = Encoding.UTF8.GetString(value);
            }
            else if (AsciiEqualsIgnoreCase(key, "X-Ladon"u8))
            {
                ladon = Encoding.UTF8.GetString(value);
            }
            else if (AsciiEqualsIgnoreCase(key, "X-Argus"u8))
            {
                argus = Encoding.UTF8.GetString(value);
            }
            else if (AsciiEqualsIgnoreCase(key, "X-Helios"u8))
            {
                helios = Encoding.UTF8.GetString(value);
            }
            else if (AsciiEqualsIgnoreCase(key, "X-Medusa"u8))
            {
                medusa = Encoding.UTF8.GetString(value);
            }
        }

        headers = new NativeSignHeaders(khronos, gorgon, ladon, argus, helios, medusa);
        return !string.IsNullOrEmpty(medusa) && !string.IsNullOrEmpty(gorgon);
    }

    private static bool AsciiEqualsIgnoreCase(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right) =>
        Ascii.EqualsIgnoreCase(left, right);

    private static NativeMetasecSigner? CreateSharedOrNull()
    {
        try
        {
            return new NativeMetasecSigner(DefaultConfigJson);
        }
        catch (Exception ex)
            when (ex
                    is DllNotFoundException
                        or BadImageFormatException
                        or EntryPointNotFoundException
                        or InvalidOperationException
            )
        {
            return null;
        }
    }

    private static string DecodeCString(ReadOnlySpan<byte> buf)
    {
        int len = buf.IndexOf((byte)0);
        if (len >= 0)
        {
            buf = buf[..len];
        }
        return Encoding.UTF8.GetString(buf);
    }

    public void Dispose()
    {
        nint handle = Interlocked.Exchange(ref _handle, 0);
        if (handle != 0)
        {
            Native.ms_signer_destroy(handle);
        }
    }

    private static partial class Native
    {
        [LibraryImport(DllName, StringMarshalling = StringMarshalling.Utf8)]
        internal static partial int ms_signer_create(
            string config,
            out nint signer,
            Span<byte> errBuf,
            nuint errCap
        );

        [LibraryImport(DllName, StringMarshalling = StringMarshalling.Utf8)]
        internal static partial int ms_signer_sign_text(
            nint signer,
            string url,
            ReadOnlySpan<byte> body,
            nuint bodyLen,
            Span<byte> outText,
            nuint outCap,
            Span<byte> errBuf,
            nuint errCap
        );

        [LibraryImport(DllName)]
        internal static partial void ms_signer_destroy(nint signer);
    }
}
