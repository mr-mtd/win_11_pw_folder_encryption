using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace FolderVault.Shell;

/// <summary>
/// Out-of-process COM server for the Windows 11 context menu.
///
/// When FolderVault is installed as an MSIX package, Package.appxmanifest registers
/// <see cref="EncryptCommand"/> as a packaged COM class (com:ExeServer) and tells Explorer to
/// show it on folders (desktop4/desktop5 fileExplorerContextMenus). When the user right-clicks a
/// folder, COM starts "FolderVault.exe -Embedding"; this class registers the class factory and
/// keeps the process alive while Explorer talks to it, then exits after a quiet period.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class ExplorerCommandServer
{
    /// <summary>How long the server stays up after the last call from Explorer.</summary>
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(5);

    private static long _lastActivityTicks = Environment.TickCount64;

    public static bool IsEmbeddingRequest(string[] args) =>
        args.Any(a => a.Equals("-Embedding", StringComparison.OrdinalIgnoreCase)
                   || a.Equals("/Embedding", StringComparison.OrdinalIgnoreCase));

    /// <summary>Called by every COM entry point so the idle timer only fires when Explorer is done with us.</summary>
    internal static void Touch() => Interlocked.Exchange(ref _lastActivityTicks, Environment.TickCount64);

    public static int Run()
    {
        Guid clsid = EncryptCommand.Clsid;
        int hr = NativeMethods.CoRegisterClassObject(
            ref clsid,
            new ClassFactory(),
            NativeMethods.CLSCTX_LOCAL_SERVER,
            NativeMethods.REGCLS_MULTIPLEUSE,
            out uint cookie);
        if (hr < 0) return hr;

        try
        {
            // The main thread is STA, so COM delivers Explorer's calls through this message loop.
            using var context = new ApplicationContext();
            using var timer = new System.Windows.Forms.Timer { Interval = 15_000 };
            timer.Tick += (_, _) =>
            {
                long idleMs = Environment.TickCount64 - Interlocked.Read(ref _lastActivityTicks);
                if (idleMs >= IdleTimeout.TotalMilliseconds) context.ExitThread();
            };
            timer.Start();
            Application.Run(context);
        }
        finally
        {
            NativeMethods.CoRevokeClassObject(cookie);
        }
        return 0;
    }

    [ComVisible(true)]
    private sealed class ClassFactory : NativeMethods.IClassFactory
    {
        public int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject)
        {
            ppvObject = IntPtr.Zero;
            Touch();
            if (pUnkOuter != IntPtr.Zero) return NativeMethods.CLASS_E_NOAGGREGATION;

            IntPtr unknown = Marshal.GetIUnknownForObject(new EncryptCommand());
            try
            {
                return Marshal.QueryInterface(unknown, in riid, out ppvObject);
            }
            finally
            {
                Marshal.Release(unknown);
            }
        }

        public int LockServer(bool fLock)
        {
            Touch();
            return NativeMethods.S_OK;
        }
    }
}

/// <summary>"Encrypt with FolderVault" in the Windows 11 context menu for folders.</summary>
[SupportedOSPlatform("windows")]
[ComVisible(true)]
[Guid(ClsidString)]
[ClassInterface(ClassInterfaceType.None)]
internal sealed class EncryptCommand : NativeMethods.IExplorerCommand
{
    /// <summary>Must match the com:Class Id and desktop5:Verb Clsid in packaging/Package.appxmanifest.</summary>
    public const string ClsidString = "31736C91-D588-43EF-A992-7A7F39577AB2";
    public static readonly Guid Clsid = new(ClsidString);

    private const string Title = "Encrypt with FolderVault";

    public int GetTitle(NativeMethods.IShellItemArray? items, out IntPtr name)
    {
        ExplorerCommandServer.Touch();
        name = Marshal.StringToCoTaskMemUni(Title);
        return NativeMethods.S_OK;
    }

    public int GetIcon(NativeMethods.IShellItemArray? items, out IntPtr icon)
    {
        ExplorerCommandServer.Touch();
        string? exe = Environment.ProcessPath;
        if (exe is null)
        {
            icon = IntPtr.Zero;
            return NativeMethods.E_NOTIMPL;
        }
        icon = Marshal.StringToCoTaskMemUni($"{exe},0");
        return NativeMethods.S_OK;
    }

    public int GetToolTip(NativeMethods.IShellItemArray? items, out IntPtr infoTip)
    {
        infoTip = IntPtr.Zero;
        return NativeMethods.E_NOTIMPL;
    }

    public int GetCanonicalName(out Guid commandName)
    {
        commandName = Clsid;
        return NativeMethods.S_OK;
    }

    public int GetState(NativeMethods.IShellItemArray? items, bool okToBeSlow, out uint state)
    {
        ExplorerCommandServer.Touch();
        // The manifest only offers this verb on folders. Hide it for things that aren't on the
        // file system (This PC, Control Panel, libraries...).
        state = NativeMethods.ECS_ENABLED;
        try
        {
            if (items is not null && FolderPaths(items).Count == 0) state = NativeMethods.ECS_HIDDEN;
        }
        catch
        {
            state = NativeMethods.ECS_HIDDEN;
        }
        return NativeMethods.S_OK;
    }

    public int Invoke(NativeMethods.IShellItemArray? items, IntPtr bindContext)
    {
        ExplorerCommandServer.Touch();
        try
        {
            if (items is null) return NativeMethods.S_OK;
            string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Can't find FolderVault.exe.");

            // Run each encryption in its own FolderVault window so Explorer isn't kept waiting on this call.
            foreach (string folder in FolderPaths(items))
            {
                var psi = new ProcessStartInfo(exe) { UseShellExecute = false };
                psi.ArgumentList.Add("encrypt");
                psi.ArgumentList.Add(folder);
                Process.Start(psi)?.Dispose();
            }
            return NativeMethods.S_OK;
        }
        catch (Exception ex)
        {
            return ex.HResult < 0 ? ex.HResult : NativeMethods.E_FAIL;
        }
    }

    public int GetFlags(out uint flags)
    {
        flags = NativeMethods.ECF_DEFAULT;
        return NativeMethods.S_OK;
    }

    public int EnumSubCommands(out IntPtr enumCommands)
    {
        enumCommands = IntPtr.Zero;
        return NativeMethods.E_NOTIMPL;
    }

    private static List<string> FolderPaths(NativeMethods.IShellItemArray items)
    {
        var result = new List<string>();
        items.GetCount(out uint count);
        for (uint i = 0; i < count; i++)
        {
            items.GetItemAt(i, out NativeMethods.IShellItem item);
            try
            {
                if (item.GetDisplayName(NativeMethods.SIGDN_FILESYSPATH, out IntPtr pszPath) < 0 || pszPath == IntPtr.Zero)
                    continue;
                string? path;
                try { path = Marshal.PtrToStringUni(pszPath); }
                finally { Marshal.FreeCoTaskMem(pszPath); }
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path)) result.Add(path);
            }
            finally
            {
                Marshal.ReleaseComObject(item);
            }
        }
        return result;
    }
}
