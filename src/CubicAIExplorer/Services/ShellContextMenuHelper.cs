using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace CubicAIExplorer.Services;

public static class ShellContextMenuHelper
{
    private const uint TPM_LEFTALIGN = 0x0000;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_RIGHTBUTTON = 0x0002;

    private const uint CMF_NORMAL = 0x00000000;

    private const int WM_INITMENUPOPUP = 0x0117;
    private const int WM_DRAWITEM = 0x002B;
    private const int WM_MEASUREITEM = 0x002C;
    private const int WM_MENUCHAR = 0x0120;

    private const uint FirstCommandId = 1;
    private const uint LastCommandId = 0x7FFF;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetDesktopFolder(out IShellFolder ppshf);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hWnd, IntPtr lpcpm);

    /// <summary>Shows the shell menu of a folder's background (New, Paste, ...).</summary>
    /// <param name="commandInvoked">True when the user picked a command, false when the menu was dismissed.</param>
    /// <returns>False when the shell menu could not be shown at all.</returns>
    public static bool ShowBackgroundContextMenu(IntPtr hWnd, string folderPath, int x, int y, out bool commandInvoked)
    {
        commandInvoked = false;
        if (string.IsNullOrEmpty(folderPath)) return false;

        IShellFolder? desktop = null;
        IShellFolder? folder = null;
        IntPtr pidlFolder = IntPtr.Zero;
        IContextMenu? contextMenu = null;

        try
        {
            if (SHGetDesktopFolder(out desktop) != 0 || desktop == null) return false;

            uint pchEaten = 0;
            uint pdwAttributes = 0;
            if (desktop.ParseDisplayName(IntPtr.Zero, IntPtr.Zero, folderPath, ref pchEaten, out pidlFolder, ref pdwAttributes) != 0)
                return false;

            Guid guidIShellFolder = typeof(IShellFolder).GUID;
            if (desktop.BindToObject(pidlFolder, IntPtr.Zero, ref guidIShellFolder, out var pv) != 0)
                return false;

            folder = (IShellFolder)pv;

            Guid guidIContextMenu = typeof(IContextMenu).GUID;
            // CreateViewObject with IID_IContextMenu on a folder gets the background context menu
            if (folder.CreateViewObject(hWnd, ref guidIContextMenu, out var pvContextMenu) != 0 || pvContextMenu == IntPtr.Zero)
                return false;

            try
            {
                contextMenu = (IContextMenu)Marshal.GetObjectForIUnknown(pvContextMenu);
            }
            finally
            {
                // The wrapper holds its own reference.
                Marshal.Release(pvContextMenu);
            }

            return TrackAndInvoke(hWnd, contextMenu, x, y, out commandInvoked);
        }
        catch
        {
            return false;
        }
        finally
        {
            if (contextMenu != null) Marshal.ReleaseComObject(contextMenu);
            if (pidlFolder != IntPtr.Zero) Marshal.FreeCoTaskMem(pidlFolder);
            if (folder != null && folder != desktop) Marshal.ReleaseComObject(folder);
            if (desktop != null) Marshal.ReleaseComObject(desktop);
        }
    }

    /// <summary>Shows the shell menu of one or more items that share a parent folder.</summary>
    /// <param name="commandInvoked">True when the user picked a command, false when the menu was dismissed.</param>
    /// <returns>False when the shell menu could not be shown at all.</returns>
    public static bool ShowContextMenu(IntPtr hWnd, List<string> paths, int x, int y, out bool commandInvoked)
    {
        commandInvoked = false;
        if (paths.Count == 0) return false;

        IShellFolder? desktop = null;
        IShellFolder? parentFolder = null;
        IntPtr pidlParent = IntPtr.Zero;
        IntPtr[]? pidls = null;
        IContextMenu? contextMenu = null;

        try
        {
            if (SHGetDesktopFolder(out desktop) != 0 || desktop == null) return false;

            string firstPath = paths[0];
            string? parentPath = Path.GetDirectoryName(firstPath);
            string[] names = paths.Select(Path.GetFileName).Where(n => n != null).Cast<string>().ToArray();

            // The names are resolved inside the first item's folder: an item from another
            // folder (search results) would fail, or worse, match a namesake there.
            if (paths.Any(p => !string.Equals(Path.GetDirectoryName(p), parentPath, StringComparison.OrdinalIgnoreCase)))
                return false;

            if (string.IsNullOrEmpty(parentPath))
            {
                parentFolder = desktop;
            }
            else
            {
                uint pchEaten = 0;
                uint pdwAttributes = 0;
                if (desktop.ParseDisplayName(IntPtr.Zero, IntPtr.Zero, parentPath, ref pchEaten, out pidlParent, ref pdwAttributes) != 0)
                    return false;

                Guid guidIShellFolder = typeof(IShellFolder).GUID;
                if (desktop.BindToObject(pidlParent, IntPtr.Zero, ref guidIShellFolder, out var pv) != 0)
                    return false;

                parentFolder = (IShellFolder)pv;
            }

            // Every PIDL parsed so far is freed once, in the finally block.
            pidls = new IntPtr[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                uint pchEaten = 0;
                uint pdwAttributes = 0;
                if (parentFolder.ParseDisplayName(IntPtr.Zero, IntPtr.Zero, names[i], ref pchEaten, out pidls[i], ref pdwAttributes) != 0)
                    return false;
            }

            Guid guidIContextMenu = typeof(IContextMenu).GUID;
            if (parentFolder.GetUIObjectOf(hWnd, (uint)pidls.Length, pidls, ref guidIContextMenu, IntPtr.Zero, out var pvContextMenu) != 0)
                return false;

            contextMenu = (IContextMenu)pvContextMenu;

            return TrackAndInvoke(hWnd, contextMenu, x, y, out commandInvoked);
        }
        catch
        {
            return false;
        }
        finally
        {
            if (contextMenu != null) Marshal.ReleaseComObject(contextMenu);
            if (pidls != null)
            {
                foreach (var pidl in pidls) if (pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(pidl);
            }
            if (pidlParent != IntPtr.Zero) Marshal.FreeCoTaskMem(pidlParent);
            if (parentFolder != null && parentFolder != desktop) Marshal.ReleaseComObject(parentFolder);
            if (desktop != null) Marshal.ReleaseComObject(desktop);
        }
    }

    private static bool TrackAndInvoke(IntPtr hWnd, IContextMenu contextMenu, int x, int y, out bool commandInvoked)
    {
        commandInvoked = false;

        IntPtr hMenu = CreatePopupMenu();
        if (hMenu == IntPtr.Zero) return false;

        // Owner-drawn items and the submenus the shell fills on demand ("New", "Send to",
        // "Open with") only work when the owner window passes the menu's messages on to
        // the context menu while it is open.
        var contextMenu2 = contextMenu as IContextMenu2;
        var contextMenu3 = contextMenu as IContextMenu3;
        HwndSourceHook hook = (IntPtr _, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
            => ForwardMenuMessage(contextMenu2, contextMenu3, msg, wParam, lParam, ref handled);
        var source = HwndSource.FromHwnd(hWnd);

        try
        {
            if (contextMenu.QueryContextMenu(hMenu, 0, FirstCommandId, LastCommandId, CMF_NORMAL) < 0)
                return false;

            uint command;
            source?.AddHook(hook);
            try
            {
                command = (uint)TrackPopupMenuEx(hMenu, TPM_LEFTALIGN | TPM_RETURNCMD | TPM_RIGHTBUTTON, x, y, hWnd, IntPtr.Zero);
            }
            finally
            {
                source?.RemoveHook(hook);
            }

            if (command >= FirstCommandId)
            {
                CMINVOKECOMMANDINFOEX invoke = new CMINVOKECOMMANDINFOEX();
                invoke.cbSize = (uint)Marshal.SizeOf(invoke);
                invoke.hwnd = hWnd;
                invoke.lpVerb = (IntPtr)(command - FirstCommandId);
                invoke.nShow = 1; // SW_SHOWNORMAL

                contextMenu.InvokeCommand(ref invoke);
                commandInvoked = true;
            }

            return true;
        }
        finally
        {
            DestroyMenu(hMenu);
        }
    }

    // Runs inside the window procedure, called from native code: an exception must not escape.
    private static IntPtr ForwardMenuMessage(
        IContextMenu2? contextMenu2, IContextMenu3? contextMenu3, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WM_INITMENUPOPUP && msg != WM_DRAWITEM && msg != WM_MEASUREITEM && msg != WM_MENUCHAR)
            return IntPtr.Zero;

        try
        {
            if (contextMenu3 != null)
            {
                if (contextMenu3.HandleMenuMsg2((uint)msg, wParam, lParam, out var result) >= 0)
                {
                    handled = true;
                    return result;
                }
            }
            else if (contextMenu2 != null && msg != WM_MENUCHAR)
            {
                if (contextMenu2.HandleMenuMsg((uint)msg, wParam, lParam) >= 0)
                {
                    handled = true;
                    return msg == WM_INITMENUPOPUP ? IntPtr.Zero : (IntPtr)1;
                }
            }
        }
        catch
        {
            // Leave the message to the window's own handling.
        }

        return IntPtr.Zero;
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214E6-0000-0000-C000-000000000046")]
    private interface IShellFolder
    {
        [PreserveSig]
        int ParseDisplayName(IntPtr hwnd, IntPtr pbc, [MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName, ref uint pchEaten, out IntPtr ppidl, ref uint pdwAttributes);
        [PreserveSig]
        int EnumObjects(IntPtr hwnd, uint grfFlags, out IntPtr ppenumIDList);
        [PreserveSig]
        int BindToObject(IntPtr pidl, IntPtr pbc, [In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        [PreserveSig]
        int BindToStorage(IntPtr pidl, IntPtr pbc, [In] ref Guid riid, out IntPtr ppv);
        [PreserveSig]
        int CompareIDs(IntPtr lParam, IntPtr pidl1, IntPtr pidl2);
        [PreserveSig]
        int CreateViewObject(IntPtr hwndOwner, [In] ref Guid riid, out IntPtr ppv);
        [PreserveSig]
        int GetAttributesOf(uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, ref uint rgfInOut);
        [PreserveSig]
        int GetUIObjectOf(IntPtr hwndOwner, uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, [In] ref Guid riid, IntPtr rgfReserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        [PreserveSig]
        int GetDisplayNameOf(IntPtr pidl, uint uFlags, out STRRET pName);
        [PreserveSig]
        int SetNameOf(IntPtr hwnd, IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszName, uint uFlags, out IntPtr ppidlOut);
    }

    // A COM interface that derives from another must declare the base interface's methods
    // again, in order: .NET lays out only the methods declared on the interface itself.
    // Without them HandleMenuMsg / HandleMenuMsg2 land on QueryContextMenu's vtable slot.
    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214E4-0000-0000-C000-000000000046")]
    private interface IContextMenu
    {
        [PreserveSig]
        int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig]
        int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig]
        int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214f4-0000-0000-c000-000000000046")]
    private interface IContextMenu2 : IContextMenu
    {
        [PreserveSig]
        new int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig]
        new int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig]
        new int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
        [PreserveSig]
        int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("bcfce0a0-182d-11d1-b350-00a0c9055d8e")]
    private interface IContextMenu3 : IContextMenu2
    {
        [PreserveSig]
        new int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig]
        new int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig]
        new int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
        [PreserveSig]
        new int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
        [PreserveSig]
        int HandleMenuMsg2(uint uMsg, IntPtr wParam, IntPtr lParam, out IntPtr plResult);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CMINVOKECOMMANDINFOEX
    {
        public uint cbSize;
        public uint fMask;
        public IntPtr hwnd;
        public IntPtr lpVerb;
        public IntPtr lpParameters;
        public IntPtr lpDirectory;
        public int nShow;
        public uint dwHotKey;
        public IntPtr hIcon;
        public IntPtr lpTitle;
        public IntPtr lpVerbW;
        public IntPtr lpParametersW;
        public IntPtr lpDirectoryW;
        public IntPtr lpTitleW;
        public POINT ptInvoke;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct STRRET
    {
        public uint uType;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 260)]
        public byte[] data;
    }
}
