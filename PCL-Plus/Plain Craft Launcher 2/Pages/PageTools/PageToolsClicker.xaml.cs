using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace PCL;

/// <summary>鼠标连点器：可设置点击频率与左右键，F8 全局热键开始 / 停止。</summary>
public partial class PageToolsClicker
{
    private const int HotkeyId = 0x5043;
    private const int WmHotkey = 0x0312;
    private const int VkF8 = 0x77;
    private const uint ModNoRepeat = 0x4000;

    private readonly AutoClicker _clicker = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private HwndSource? _source;
    private bool _hotkeyRegistered;
    private bool _hookAttached;
    private bool _suppress;

    public PageToolsClicker()
    {
        InitializeComponent();

        ComboButton.Items.Add(new MyComboBoxItem { Content = "鼠标左键" });
        ComboButton.Items.Add(new MyComboBoxItem { Content = "鼠标右键" });
        ComboButton.SelectedIndex = 0;

        _clicker.Clicked += _ => Dispatcher.BeginInvoke(new Action(() => _UpdateStatus()));
        _timer.Tick += (_, _) => _UpdateStatus();

        Loaded += (_, _) =>
        {
            _RegisterHotkey();
            _UpdateStatus();
        };
        Unloaded += (_, _) =>
        {
            _UnregisterHotkey();
            _clicker.Stop();
            _timer.Stop();
        };
    }

    private ClickButton CurrentButton => ComboButton.SelectedIndex == 1 ? ClickButton.Right : ClickButton.Left;

    private int CurrentFrequency
    {
        get
        {
            var value = 0;
            if (!int.TryParse((TextFrequency.Text ?? "").Trim(), out value)) value = 10;
            return AutoClicker.ClampFrequency(value);
        }
    }

    private void SliderFrequency_Change(object sender, bool user)
    {
        if (_suppress) return;
        _suppress = true;
        TextFrequency.Text = SliderFrequency.Value.ToString();
        _suppress = false;
    }

    private void TextFrequency_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppress || SliderFrequency is null) return;
        _suppress = true;
        SliderFrequency.Value = CurrentFrequency;
        _suppress = false;
    }

    private void ComboButton_Change(object sender, SelectionChangedEventArgs e) => _UpdateStatus();

    private void BtnStart_Click(object sender, MouseButtonEventArgs e) => _Start();

    private void BtnStop_Click(object sender, MouseButtonEventArgs e) => _Stop();

    private void BtnReset_Click(object sender, MouseButtonEventArgs e)
    {
        _clicker.ResetCount();
        _UpdateStatus();
    }

    private void _Start()
    {
        if (_clicker.IsRunning)
        {
            HintService.Hint("连点器已在运行。", HintType.Info);
            return;
        }

        var frequency = CurrentFrequency;
        _suppress = true;
        TextFrequency.Text = frequency.ToString();
        SliderFrequency.Value = frequency;
        _suppress = false;
        _clicker.Start(CurrentButton, frequency);
        _timer.Start();
        _UpdateStatus();
        HintService.Hint($"已开始连点：{(CurrentButton == ClickButton.Right ? "右键" : "左键")}，每秒 {frequency} 次。", HintType.Success);
    }

    private void _Stop()
    {
        if (!_clicker.IsRunning)
        {
            HintService.Hint("连点器当前未运行。", HintType.Info);
            return;
        }

        _clicker.Stop();
        _timer.Stop();
        _UpdateStatus();
        HintService.Hint("已停止连点。", HintType.Info);
    }

    private void _UpdateStatus()
    {
        LabStatus.Text = _clicker.IsRunning
            ? $"状态：运行中　按键：{(CurrentButton == ClickButton.Right ? "右键" : "左键")}　频率：{_clicker.Frequency} 次/秒\n" +
              $"已点击：{_clicker.ClickCount} 次　已运行：{_clicker.Elapsed.TotalSeconds:0.0} 秒"
            : $"状态：未开始　上次点击数：{_clicker.ClickCount}";
    }

    // ================= 全局热键 =================

    private void _RegisterHotkey()
    {
        try
        {
            if (_hotkeyRegistered) return;
            _source ??= PresentationSource.FromVisual(this) as HwndSource;
            if (_source is null) return;
            if (!_hookAttached)
            {
                _source.AddHook(_OnHotkey);
                _hookAttached = true;
            }

            // MOD_NOREPEAT 避免按住 F8 时系统连续触发切换
            _hotkeyRegistered = RegisterHotKey(_source.Handle, HotkeyId, ModNoRepeat, VkF8);
            LabHotkey.Text = _hotkeyRegistered
                ? "F8（全局开始 / 停止）"
                : "F8 注册失败（可能已被其他程序占用），请使用页面按钮停止";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Clicker] 注册热键失败", ModBase.LogLevel.Debug);
            LabHotkey.Text = "F8 注册失败，请使用页面按钮停止";
        }
    }

    private void _UnregisterHotkey()
    {
        try
        {
            if (_source is not null)
            {
                if (_hotkeyRegistered) UnregisterHotKey(_source.Handle, HotkeyId);
                if (_hookAttached) _source.RemoveHook(_OnHotkey);
            }
        }
        catch
        {
            // 忽略热键注销异常
        }

        _hotkeyRegistered = false;
        _hookAttached = false;
        _source = null;
    }

    private nint _OnHotkey(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            if (_clicker.IsRunning)
                _Stop();
            else
                _Start();
        }

        return nint.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, int vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(nint hWnd, int id);
}
