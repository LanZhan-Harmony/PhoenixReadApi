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

    private static readonly string DefaultConfigJson =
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

    private nint _handle;

    private NativeMetasecSigner(string config)
    {
        byte[] err = new byte[512];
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

        byte[] bodyArr = body.IsEmpty ? [] : body.ToArray();
        byte[] err = new byte[512];
        byte[] outText = new byte[8192];
        int rc = Native.ms_signer_sign_text(
            _handle,
            url,
            bodyArr,
            (nuint)bodyArr.Length,
            outText,
            (nuint)outText.Length,
            err,
            (nuint)err.Length
        );
        if (rc != 0)
        {
            headers = default;
            return false;
        }

        string text = DecodeCString(outText);
        string khronos = string.Empty;
        string gorgon = string.Empty;
        string ladon = string.Empty;
        string argus = string.Empty;
        string helios = string.Empty;
        string medusa = string.Empty;

        foreach (string line in text.Split('\n'))
        {
            int eq = line.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            string key = line[..eq];
            string value = line[(eq + 1)..].TrimEnd('\r');
            if (key.Equals("X-Khronos", StringComparison.OrdinalIgnoreCase))
            {
                khronos = value;
            }
            else if (key.Equals("X-Gorgon", StringComparison.OrdinalIgnoreCase))
            {
                gorgon = value;
            }
            else if (key.Equals("X-Ladon", StringComparison.OrdinalIgnoreCase))
            {
                ladon = value;
            }
            else if (key.Equals("X-Argus", StringComparison.OrdinalIgnoreCase))
            {
                argus = value;
            }
            else if (key.Equals("X-Helios", StringComparison.OrdinalIgnoreCase))
            {
                helios = value;
            }
            else if (key.Equals("X-Medusa", StringComparison.OrdinalIgnoreCase))
            {
                medusa = value;
            }
        }

        headers = new NativeSignHeaders(khronos, gorgon, ladon, argus, helios, medusa);
        return !string.IsNullOrEmpty(medusa) && !string.IsNullOrEmpty(gorgon);
    }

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

    private static string DecodeCString(byte[] buf)
    {
        int len = Array.IndexOf(buf, (byte)0);
        if (len < 0)
        {
            len = buf.Length;
        }
        return Encoding.UTF8.GetString(buf, 0, len);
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
            [Out, MarshalAs(UnmanagedType.LPArray)] byte[] errBuf,
            nuint errCap
        );

        [LibraryImport(DllName, StringMarshalling = StringMarshalling.Utf8)]
        internal static partial int ms_signer_sign_text(
            nint signer,
            string url,
            [In, MarshalAs(UnmanagedType.LPArray)] byte[] body,
            nuint bodyLen,
            [Out, MarshalAs(UnmanagedType.LPArray)] byte[] outText,
            nuint outCap,
            [Out, MarshalAs(UnmanagedType.LPArray)] byte[] errBuf,
            nuint errCap
        );

        [LibraryImport(DllName)]
        internal static partial void ms_signer_destroy(nint signer);
    }
}
