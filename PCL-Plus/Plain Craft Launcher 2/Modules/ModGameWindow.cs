using System;
using System.Runtime.InteropServices;

namespace PCL;

/// <summary>
///     Minecraft 游戏窗口的 Win32 辅助：无边框全屏、请求退出、强制关闭。
/// </summary>
public static class ModGameWindow
{
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const long WsOverlappedWindow = 0x00CF0000L;
    private const long WsPopup = 0x80000000L;
    private const long WsVisible = 0x10000000L;
    private const long WsExWindowEdge = 0x00000100L;
    private const long WsExClientEdge = 0x00000200L;
    private const long WsExDlgModalFrame = 0x00000001L;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoOwnerZOrder = 0x0200;
    private const uint SwpFrameChanged = 0x0020;
    private const uint SwpShowWindow = 0x0040;
    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint hWnd, uint dwFlags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(nint hMonitor, ref MonitorInfo lpmi);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hWnd, out Rect lpRect);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    public static bool IsAlive(nint hWnd) => hWnd != 0 && IsWindow(hWnd);

    /// <summary>去掉标题栏与边框，并把窗口铺满所在显示器，实现无边框全屏。</summary>
    public static bool ApplyBorderless(nint hWnd)
    {
        try
        {
            if (!IsAlive(hWnd)) return false;
            if (IsIconic(hWnd)) ShowWindow(hWnd, 9); // SW_RESTORE

            var style = GetWindowLongPtr(hWnd, GwlStyle).ToInt64();
            style &= ~WsOverlappedWindow;
            style |= WsPopup | WsVisible;
            SetWindowLongPtr(hWnd, GwlStyle, new nint(style));

            var exStyle = GetWindowLongPtr(hWnd, GwlExStyle).ToInt64();
            exStyle &= ~(WsExWindowEdge | WsExClientEdge | WsExDlgModalFrame);
            SetWindowLongPtr(hWnd, GwlExStyle, new nint(exStyle));

            var monitor = MonitorFromWindow(hWnd, MonitorDefaultToNearest);
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (monitor == 0 || !GetMonitorInfo(monitor, ref info))
            {
                if (!GetWindowRect(hWnd, out var rect)) return false;
                info.Monitor = rect;
            }

            var width = info.Monitor.Right - info.Monitor.Left;
            var height = info.Monitor.Bottom - info.Monitor.Top;
            SetWindowPos(hWnd, 0, info.Monitor.Left, info.Monitor.Top, width, height,
                SwpFrameChanged | SwpShowWindow | SwpNoZOrder | SwpNoOwnerZOrder);
            return true;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[GameWindow] 应用无边框全屏失败", ModBase.LogLevel.Debug);
            return false;
        }
    }

    /// <summary>向游戏窗口发送关闭请求（WM_CLOSE），由游戏自身走正常退出流程。</summary>
    public static bool RequestClose(nint hWnd)
    {
        if (!IsAlive(hWnd)) return false;
        return PostMessage(hWnd, 0x0010, 0, 0);
    }

    public const uint WmClose = 0x0010;

    public static bool PostClose(nint hWnd)
    {
        if (!IsAlive(hWnd)) return false;
        return PostMessage(hWnd, WmClose, 0, 0);
    }
}
