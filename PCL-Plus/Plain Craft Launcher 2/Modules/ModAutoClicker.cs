using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace PCL;

/// <summary>连点器使用的鼠标按键。</summary>
public enum ClickButton
{
    Left = 0,
    Right = 1
}

/// <summary>
///     鼠标连点器核心：按设定频率在当前鼠标位置发送左键 / 右键点击。
///     只发送鼠标点击事件，不模拟键盘、不读写任何文件；核心逻辑不依赖 WPF，便于离线测试。
/// </summary>
public sealed class AutoClicker
{
    private const int MinFrequency = 1;
    private const int MaxFrequency = 50;

    private readonly object _sync = new();
    private Thread? _thread;
    private ManualResetEventSlim? _stopEvent;
    private long _clickCount;

    public bool IsRunning { get; private set; }
    public long ClickCount => Interlocked.Read(ref _clickCount);
    public ClickButton Button { get; private set; } = ClickButton.Left;
    public int Frequency { get; private set; } = 10;
    public DateTime? StartedAt { get; private set; }

    public TimeSpan Elapsed
    {
        get
        {
            if (StartedAt is null) return TimeSpan.Zero;
            var span = DateTime.Now - StartedAt.Value;
            return span < TimeSpan.Zero ? TimeSpan.Zero : span;
        }
    }

    /// <summary>频率合法范围：每秒 1–50 次。</summary>
    public static int ClampFrequency(int frequency) => Math.Clamp(frequency, MinFrequency, MaxFrequency);

    /// <summary>每次点击后触发（参数为累计点击次数）。</summary>
    public event Action<long>? Clicked;

    /// <summary>开始连点；injector 为空时使用系统鼠标事件。</summary>
    public void Start(ClickButton button, int frequency, Action<ClickButton>? injector = null)
    {
        lock (_sync)
        {
            if (IsRunning) return;
            Button = button;
            Frequency = ClampFrequency(frequency);
            Interlocked.Exchange(ref _clickCount, 0);
            StartedAt = DateTime.Now;
            IsRunning = true;
            _stopEvent = new ManualResetEventSlim(false);
            var stop = _stopEvent;
            var action = injector ?? DefaultInjector;
            _thread = new Thread(() => Loop(stop, action))
            {
                IsBackground = true,
                Name = "PCL+ AutoClicker"
            };
            _thread.Start();
        }
    }

    /// <summary>停止连点。</summary>
    public void Stop()
    {
        Thread? thread;
        lock (_sync)
        {
            if (!IsRunning) return;
            IsRunning = false;
            _stopEvent?.Set();
            thread = _thread;
        }

        try
        {
            thread?.Join(1200);
        }
        catch
        {
            // 忽略线程结束异常
        }

        lock (_sync)
        {
            _stopEvent?.Dispose();
            _stopEvent = null;
            _thread = null;
        }
    }

    /// <summary>清零计数（不停止连点）。</summary>
    public void ResetCount() => Interlocked.Exchange(ref _clickCount, 0);

    private void Loop(ManualResetEventSlim stop, Action<ClickButton> injector)
    {
        var interval = 1000d / Math.Max(1, Frequency);
        while (!stop.IsSet)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                injector(Button);
            }
            catch
            {
                // 单次点击失败时继续下一次
            }

            var count = Interlocked.Increment(ref _clickCount);
            try
            {
                Clicked?.Invoke(count);
            }
            catch
            {
                // 忽略回调异常
            }

            var wait = (int)(interval - sw.ElapsedMilliseconds);
            if (wait > 0) stop.Wait(wait);
            else if (wait < -200) stop.Wait(1);
        }
    }

    /// <summary>默认注入器：使用系统鼠标事件发送一次点击。</summary>
    public static void DefaultInjector(ClickButton button)
    {
        switch (button)
        {
            case ClickButton.Right:
                NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, UIntPtr.Zero);
                NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_RIGHTUP, 0, 0, 0, UIntPtr.Zero);
                break;
            default:
                NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                break;
        }
    }

    private static class NativeMethods
    {
        public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        public const uint MOUSEEVENTF_LEFTUP = 0x0004;
        public const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        public const uint MOUSEEVENTF_RIGHTUP = 0x0010;

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);
    }
}
