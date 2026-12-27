using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using PCL.Core.App;

namespace PCL;

/// <summary>
///     PCL+ 输入法优化：针对 Minecraft 窗口，在非文字输入界面（游戏操作中）自动切到指定键盘或拦截输入法，
///     检测到聊天框等文字输入界面（T / 回车 / 斜杠打开，回车 / Esc 关闭，F6 可手动切换）时临时恢复输入法。
///     默认关闭；仅在设置中显式启用后生效，所有改动只作用于被监视的 Minecraft 窗口。
/// </summary>
public static class ModImeGuard
{
    private sealed class WindowState
    {
        public nint Hwnd;
        public int Pid;
        public string Name = "";
        public bool InputOpen;              // 逻辑上是否处于文字输入界面
        public bool ProtectionApplied;      // 当前是否已对游戏窗口施加非输入保护
        public ImeFixMode AppliedMode = (ImeFixMode)(-1);
        public nint OriginalHkl;            // 进入游戏前/聊天中用户使用的键盘布局
        public nint SavedHimc;              // 拦截模式下保存的输入上下文
        public long PendingRestoreAt;       // 打开聊天后延迟恢复输入法的时间戳（保证打开键先送达游戏）
        public long PendingProtectAt;       // 关闭聊天后延迟重新拦截的时间戳（保证关闭键先送达游戏）
    }

    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const uint WmInputLangChangeRequest = 0x0050;
    private const uint KlfActivate = 0x0001;
    private const uint VkReturn = 0x0D;
    private const uint VkEscape = 0x1B;
    private const uint VkT = 0x54;
    private const uint VkOem2 = 0xBF; // '/'
    private const uint VkF6 = 0x76;
    private const uint VkControl = 0x11;
    private const uint VkMenu = 0x12;
    private const int IaceDefault = 0x0001;

    private delegate nint LowLevelKeyboardProc(int nCode, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VkCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint LoadKeyboardLayout(string pwszKLID, uint flags);

    [DllImport("user32.dll")]
    private static extern nint GetKeyboardLayout(uint idThread);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hWnd);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? lpModuleName);

    [DllImport("imm32.dll")]
    private static extern nint ImmAssociateContext(nint hWnd, nint hIMC);

    [DllImport("imm32.dll")]
    private static extern bool ImmAssociateContextEx(nint hWnd, nint hIMC, uint dwFlags);

    private static bool _started;
    private static DispatcherTimer? _timer;
    private static nint _hook;
    private static LowLevelKeyboardProc? _hookProc;
    private static readonly Dictionary<nint, WindowState> States = new();
    private static ImeFixMode _lastMode = ImeFixMode.Off;

    public static int ActiveWindowCount => States.Count;

    public static string ModeDisplayName(ImeFixMode mode) => mode switch
    {
        ImeFixMode.SwitchKeyboard => "切换输入法",
        ImeFixMode.Intercept => "拦截输入",
        _ => "关闭"
    };

    /// <summary>注册一个 Minecraft 窗口（由 ModWatcher 在找到游戏窗口后调用，可从任意线程调用）。</summary>
    public static void Register(nint hwnd, int pid, string name)
    {
        if (hwnd == 0) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null) return;
        dispatcher.BeginInvoke(() =>
        {
            EnsureStartedUi();
            if (!States.ContainsKey(hwnd))
                States[hwnd] = new WindowState { Hwnd = hwnd, Pid = pid, Name = name };
            Evaluate();
        });
    }

    /// <summary>游戏退出时注销窗口并恢复该窗口的输入法状态。</summary>
    public static void Unregister(nint hwnd)
    {
        if (hwnd == 0) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null) return;
        dispatcher.BeginInvoke(() =>
        {
            if (States.Remove(hwnd, out var state)) RestoreAll(state);
        });
    }

    /// <summary>设置页修改模式或目标键盘后调用，立即按新设置重新评估。</summary>
    public static void RefreshMode()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null) return;
        dispatcher.BeginInvoke(() =>
        {
            EnsureStartedUi();
            _lastMode = (ImeFixMode)(-1);
            Evaluate();
        });
    }

    public static string DescribeActiveWindows()
    {
        if (States.Count == 0) return "当前没有正在运行的 Minecraft 窗口。";
        return "正在监视的窗口：" + string.Join("、", States.Values.Select(s => $"{s.Name}（PID {s.Pid}）"));
    }

    private static void EnsureStartedUi()
    {
        if (_started) return;
        _started = true;
        try
        {
            _hookProc = HookCallback;
            _hook = SetWindowsHookEx(WhKeyboardLl, _hookProc, GetModuleHandle(null), 0);
            if (_hook == 0)
                ModBase.Log("[ImeGuard] 键盘钩子安装失败，将改用定时器进行基础检测", ModBase.LogLevel.Debug);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[ImeGuard] 键盘钩子安装异常", ModBase.LogLevel.Debug);
        }

        _timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
        _timer.Tick += (_, _) => Evaluate();
        _timer.Start();
    }

    private static nint HookCallback(int nCode, nint wParam, nint lParam)
    {
        try
        {
            if (nCode >= 0 && (wParam == WmKeyDown || wParam == WmSysKeyDown) && States.Count > 0)
            {
                var info = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
                var state = FindActiveState();
                if (state is not null)
                {
                    var mode = Config.Launch.ImeFixMode;
                    if (mode != ImeFixMode.Off)
                    {
                        var vk = info.VkCode;
                        var ctrl = (GetAsyncKeyState((int)VkControl) & 0x8000) != 0;
                        var alt = (GetAsyncKeyState((int)VkMenu) & 0x8000) != 0;
                        var now = Environment.TickCount64;
                        if (vk == VkF6)
                        {
                            // 手动切换文本输入状态：用于告示牌、铁砧、创造模式搜索框等无法按键侦测的界面
                            if (state.InputOpen)
                            {
                                state.InputOpen = false;
                                state.PendingRestoreAt = 0;
                                state.PendingProtectAt = now + 60;
                            }
                            else
                            {
                                state.InputOpen = true;
                                state.PendingProtectAt = 0;
                                state.PendingRestoreAt = now + 60;
                            }
                        }
                        else if (!ctrl && !alt)
                        {
                            if (!state.InputOpen && (vk == VkT || vk == VkOem2 || vk == VkReturn))
                            {
                                // T / / / 回车 打开聊天框：延迟 60ms 再恢复输入法，避免打开键被输入法吞掉
                                state.InputOpen = true;
                                state.PendingProtectAt = 0;
                                state.PendingRestoreAt = now + 60;
                            }
                            else if (state.InputOpen && (vk == VkReturn || vk == VkEscape))
                            {
                                // 回车发送并关闭 / Esc 关闭聊天框：立即切回非输入保护，再让关闭键送达游戏
                                state.InputOpen = false;
                                state.PendingRestoreAt = 0;
                                state.PendingProtectAt = now + 55;
                                CaptureChatLayout(state);
                                ApplyProtection(state, mode);
                            }
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[ImeGuard] 键盘钩子回调异常", ModBase.LogLevel.Debug);
        }

        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private static WindowState? FindActiveState()
    {
        if (States.Count == 0) return null;
        var fg = GetForegroundWindow();
        if (fg == 0) return null;
        if (States.TryGetValue(fg, out var direct)) return direct;
        var fgPid = GetWindowThreadProcessId(fg, out var pid) == 0 ? 0u : pid;
        foreach (var state in States.Values)
        {
            if (!IsWindow(state.Hwnd)) continue;
            if (state.Pid == (int)fgPid) return state;
            var rootPid = GetWindowThreadProcessId(state.Hwnd, out var _);
            if (rootPid != 0 && state.Hwnd == fg) return state;
        }

        return null;
    }

    private static nint _CurrentHkl(nint hwnd)
    {
        var tid = GetWindowThreadProcessId(hwnd, out _);
        return tid == 0 ? 0 : GetKeyboardLayout(tid);
    }

    private static nint _TargetHkl(ImeSwitchTarget target)
    {
        var klid = target == ImeSwitchTarget.Chinese ? "00000804" : "00000409";
        var hkl = LoadKeyboardLayout(klid, KlfActivate);
        if (hkl != 0) return hkl;
        return target == ImeSwitchTarget.Chinese ? new nint(0x08040804) : new nint(0x04090409);
    }

    private static void CaptureChatLayout(WindowState state)
    {
        if (Config.Launch.ImeFixMode != ImeFixMode.SwitchKeyboard) return;
        var current = _CurrentHkl(state.Hwnd);
        var target = _TargetHkl(Config.Launch.ImeSwitchTarget);
        if (current != 0 && current != target) state.OriginalHkl = current;
    }

    /// <summary>对游戏窗口施加非输入界面保护。</summary>
    private static void ApplyProtection(WindowState state, ImeFixMode mode)
    {
        if (!IsWindow(state.Hwnd)) return;
        if (state.ProtectionApplied && state.AppliedMode == mode) return;
        if (state.AppliedMode != (ImeFixMode)(-1) && state.AppliedMode != mode) RestoreAll(state);
        if (mode == ImeFixMode.SwitchKeyboard)
        {
            var target = _TargetHkl(Config.Launch.ImeSwitchTarget);
            var current = _CurrentHkl(state.Hwnd);
            if (state.OriginalHkl == 0 && current != 0 && current != target) state.OriginalHkl = current;
            if (current != target)
                PostMessage(state.Hwnd, WmInputLangChangeRequest, 0, target);
            state.AppliedMode = mode;
            state.ProtectionApplied = true;
        }
        else if (mode == ImeFixMode.Intercept)
        {
            if (!state.ProtectionApplied)
            {
                // 先摘下窗口输入上下文，再关闭默认上下文，阻止输入法在非输入界面截获按键
                state.SavedHimc = ImmAssociateContext(state.Hwnd, 0);
                ImmAssociateContextEx(state.Hwnd, 0, 0);
            }

            state.AppliedMode = mode;
            state.ProtectionApplied = true;
        }
        else
        {
            RestoreAll(state);
        }
    }

    /// <summary>进入文字输入界面：恢复用户原本的键盘布局 / 输入法上下文。</summary>
    private static void RestoreInput(WindowState state)
    {
        var mode = state.AppliedMode;
        if (mode == ImeFixMode.SwitchKeyboard)
        {
            if (state.OriginalHkl != 0 && _CurrentHkl(state.Hwnd) != state.OriginalHkl)
                PostMessage(state.Hwnd, WmInputLangChangeRequest, 0, state.OriginalHkl);
        }
        else if (mode == ImeFixMode.Intercept)
        {
            if (state.SavedHimc != 0)
                ImmAssociateContext(state.Hwnd, state.SavedHimc);
            else
                ImmAssociateContextEx(state.Hwnd, 0, IaceDefault);
            state.SavedHimc = 0;
        }

        state.ProtectionApplied = false;
    }

    /// <summary>完全恢复窗口输入状态（离开游戏、切回启动器、注销或关闭功能时）。</summary>
    private static void RestoreAll(WindowState state)
    {
        if (IsWindow(state.Hwnd))
        {
            if (state.AppliedMode == ImeFixMode.SwitchKeyboard)
            {
                if (state.OriginalHkl != 0 && _CurrentHkl(state.Hwnd) != state.OriginalHkl)
                    PostMessage(state.Hwnd, WmInputLangChangeRequest, 0, state.OriginalHkl);
            }
            else if (state.AppliedMode == ImeFixMode.Intercept || state.SavedHimc != 0 || state.ProtectionApplied && state.AppliedMode == ImeFixMode.Intercept)
            {
                if (state.SavedHimc != 0)
                    ImmAssociateContext(state.Hwnd, state.SavedHimc);
                else
                    ImmAssociateContextEx(state.Hwnd, 0, IaceDefault);
            }
        }

        state.SavedHimc = 0;
        state.OriginalHkl = 0;
        state.ProtectionApplied = false;
        state.AppliedMode = (ImeFixMode)(-1);
        state.PendingRestoreAt = 0;
        state.PendingProtectAt = 0;
    }

    private static void Evaluate()
    {
        var mode = Config.Launch.ImeFixMode;
        if (mode != _lastMode)
        {
            _lastMode = mode;
            // 模式变化：先恢复所有窗口，再按新模式重新施加
            foreach (var s in States.Values.ToList())
            {
                RestoreAll(s);
                s.InputOpen = false;
            }
        }

        // 清理已关闭的窗口
        foreach (var dead in States.Values.Where(s => !IsWindow(s.Hwnd)).ToList())
        {
            RestoreAll(dead);
            States.Remove(dead.Hwnd);
        }

        if (States.Count == 0) return;
        if (mode == ImeFixMode.Off)
        {
            foreach (var s in States.Values)
            {
                if (s.ProtectionApplied || s.AppliedMode != (ImeFixMode)(-1)) RestoreAll(s);
                s.InputOpen = false;
            }

            return;
        }

        var active = FindActiveState();
        var now = Environment.TickCount64;
        foreach (var s in States.Values)
        {
            if (!ReferenceEquals(s, active))
            {
                // 游戏不在前台：完全恢复，避免影响启动器或其他程序的中文输入
                if (s.ProtectionApplied || s.AppliedMode != (ImeFixMode)(-1) || s.InputOpen)
                {
                    RestoreAll(s);
                    s.InputOpen = false;
                }

                continue;
            }

            if (s.InputOpen)
            {
                if (s.PendingRestoreAt != 0 && now >= s.PendingRestoreAt)
                {
                    s.PendingRestoreAt = 0;
                    RestoreInput(s);
                }
                else if (s.PendingRestoreAt == 0 && s.ProtectionApplied)
                {
                    RestoreInput(s);
                }
            }
            else
            {
                if (s.PendingProtectAt != 0 && now < s.PendingProtectAt) continue; // 等待关闭键送达游戏
                s.PendingProtectAt = 0;
                if (s.AppliedMode != mode)
                {
                    RestoreAll(s);
                    // 重新捕获原始键盘
                    var cur = _CurrentHkl(s.Hwnd);
                    if (mode == ImeFixMode.SwitchKeyboard && cur != 0 && cur != _TargetHkl(Config.Launch.ImeSwitchTarget))
                        s.OriginalHkl = cur;
                }

                ApplyProtection(s, mode);
            }
        }
    }
}
