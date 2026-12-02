using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Vms.Documents.Application;

/// <summary>
/// Asks the antivirus program of this computer through the Windows Antimalware Scan Interface.
/// The file stays in memory. Before the first scan the program must find the standard harmless
/// test text; if it does not, nothing is accepted.
/// </summary>
internal sealed partial class WindowsScanner : IMalwareScanner, IDisposable
{
    /// <summary>From here on: blocked by a rule of the administrator (16384) or found as malware (32768).</summary>
    private const int FirstUnsafe = 16384;
    private readonly Lock gate = new();
    private nint context;
    private bool? works;

    public ScanResult Scan(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!OperatingSystem.IsWindows())
        {
            return ScanResult.Unavailable;
        }

        lock (gate)
        {
            works ??= Start();
            return works == true ? Ask(content) : ScanResult.Unavailable;
        }
    }

    public void Dispose()
    {
        if (context != 0 && OperatingSystem.IsWindows())
        {
            AmsiUninitialize(context);
            context = 0;
        }
    }

    [SupportedOSPlatform("windows")]
    private bool Start()
    {
        if (context == 0 && AmsiInitialize("VMS", out context) != 0)
        {
            return false;
        }

        // In parts, so that this program is not mistaken for the test file itself.
        var test = string.Concat(@"X5O!P%@AP[4\PZX54(P^)7CC)7}$", "EICAR-STAND", "ARD-ANTIVIRUS", "-TEST-FILE!", "$H+H*");
        return Ask(Encoding.ASCII.GetBytes(test)) == ScanResult.Unsafe;
    }

    [SupportedOSPlatform("windows")]
    private ScanResult Ask(byte[] content)
    {
        if (content.Length == 0)
        {
            return ScanResult.Clean;
        }

        return AmsiScanBuffer(context, content, (uint)content.Length, null, 0, out var result) != 0
            ? ScanResult.Unavailable
            : result >= FirstUnsafe ? ScanResult.Unsafe : ScanResult.Clean;
    }

    [LibraryImport("amsi.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int AmsiInitialize(string appName, out nint amsiContext);

    [LibraryImport("amsi.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int AmsiScanBuffer(nint amsiContext, byte[] buffer, uint length, string? contentName, nint session, out int result);

    [LibraryImport("amsi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial void AmsiUninitialize(nint amsiContext);
}
