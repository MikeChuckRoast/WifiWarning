using System.Runtime.InteropServices;

namespace WifiWarning.App;

internal static class Interop
{
    internal const int GWL_EXSTYLE = -20;

    internal const int WS_EX_TOOLWINDOW = 0x00000080;
    internal const int WS_EX_NOACTIVATE = 0x08000000;
    internal const int WS_EX_TOPMOST = 0x00000008;

    internal static readonly IntPtr HWND_TOPMOST = new(-1);

    internal const uint SWP_NOSIZE = 0x0001;
    internal const uint SWP_NOMOVE = 0x0002;
    internal const uint SWP_NOACTIVATE = 0x0010;
    internal const uint SWP_SHOWWINDOW = 0x0040;

    [DllImport("user32.dll", SetLastError = true, EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    /// <summary>
    /// Adds WS_EX_NOACTIVATE and WS_EX_TOOLWINDOW: the banner must never steal focus from the
    /// timing software, and must not appear in Alt-Tab or the taskbar.
    /// </summary>
    internal static void MakeNonActivatingToolWindow(IntPtr hWnd)
    {
        var style = (long)GetWindowLongPtr(hWnd, GWL_EXSTYLE);
        style |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
        SetWindowLongPtr(hWnd, GWL_EXSTYLE, new IntPtr(style));
    }

    /// <summary>
    /// Re-asserts top-most Z-order without activating. Called on a timer because another
    /// top-most window (or a full-screen app losing and regaining focus) can otherwise end
    /// up above the banner and hide it indefinitely.
    /// </summary>
    internal static void ReassertTopmost(IntPtr hWnd) =>
        SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    internal static void MoveWindow(IntPtr hWnd, int x, int y, int width, int height) =>
        SetWindowPos(hWnd, HWND_TOPMOST, x, y, width, height,
            SWP_NOACTIVATE | SWP_SHOWWINDOW);
}
