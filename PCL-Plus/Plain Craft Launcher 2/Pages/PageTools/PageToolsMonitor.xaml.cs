using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace PCL;

/// <summary>实例运行监控+：对 PCL+ 启动的游戏进程定时采样 CPU、内存、线程、句柄与日志告警。</summary>
public partial class PageToolsMonitor
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<string> _history = [];
    private InstanceMonitorSession? _session;
    private int _tick;
    private string _lastLogInfo = "";

    public PageToolsMonitor()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => _OnTick();
        Loaded += (_, _) =>
        {
            _RefreshInstanceLabel();
            _OnTick();
            _timer.Start();
        };
        Unloaded += (_, _) => _timer.Stop();
    }

    private void _RefreshInstanceLabel()
    {
        var inst = ModInstanceList.McMcInstanceSelected;
        LabInstance.Text = inst is null
            ? "当前未选择实例；仍可监控由 PCL+ 启动的游戏进程。"
            : $"当前实例：{inst.Name}　日志目录：{Path.Combine(inst.PathIndie, "logs")}";
    }

    private static bool _TryGetRunningProcess(out System.Diagnostics.Process? process)
    {
        process = null;
        try
        {
            var p = ModLaunch.mcLaunchProcess;
            if (p is null) return false;
            p.Refresh();
            if (p.HasExited) return false;
            process = p;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void _OnTick()
    {
        _RefreshInstanceLabel();
        _tick++;
        if (!_TryGetRunningProcess(out var process))
        {
            if (_session is not null && !_session.HasExited)
            {
                _session.Sample();
                LabStatus.Text = $"游戏进程已退出（PID {_session.ProcessId}）。本次共采样 {_session.SampleCount} 次，" +
                                 $"峰值 CPU {_session.PeakCpuPercent:0.0}% · 峰值工作集 {_session.PeakWorkingSetMb:0.0} MB。";
                _AppendHistory("—— 进程已退出 ——");
            }
            else if (_session is null)
            {
                LabStatus.Text = "尚未检测到运行中的游戏进程。请先通过 PCL+ 启动游戏，本页会自动开始监控。";
            }

            return;
        }

        var p = process!;
        if (_session is null || _session.ProcessId != p.Id)
        {
            _session = new InstanceMonitorSession(p);
            _history.Clear();
            _AppendHistory($"开始监控 PID {p.Id}");
        }

        var sample = _session.Sample();
        if (sample is null)
        {
            LabStatus.Text = $"游戏进程已退出（PID {_session.ProcessId}）。本次共采样 {_session.SampleCount} 次。";
            return;
        }

        UpdateMetrics(sample);
        LabStatus.Text = $"正在监控 PID {_session.ProcessId}（每秒采样一次，第 {_session.SampleCount} 次）";
        _AppendHistory($"{sample.Time:HH:mm:ss}  CPU {sample.CpuPercent,5:0.0}%  工作集 {sample.WorkingSetMb,7:0.0} MB  线程 {sample.Threads,3}");
        LabHistory.Text = string.Join("\n", _history.TakeLast(14));

        if (_tick % 3 == 0) _UpdateLogStats();

        BtnSample.IsEnabled = true;
        BtnCopy.IsEnabled = true;
    }

    private void UpdateMetrics(ProcessSample sample)
    {
        if (_session is null) return;
        LabCpu.Text = $"{sample.CpuPercent:0.0}%";
        LabWorkingSet.Text = $"{sample.WorkingSetMb:0.0} MB";
        LabPrivate.Text = $"{sample.PrivateMb:0.0} MB";
        LabThreads.Text = $"{sample.Threads} / {sample.Handles}";
        LabElapsed.Text = InstanceMonitorSession.FormatDuration(sample.Elapsed);
        LabPeak.Text = $"{_session.PeakCpuPercent:0.0}% / {_session.PeakWorkingSetMb:0.0} MB";
    }

    private void _UpdateLogStats()
    {
        try
        {
            var inst = ModInstanceList.McMcInstanceSelected;
            if (inst is null)
            {
                LabLog.Text = "未选择实例";
                _lastLogInfo = "";
                return;
            }

            var logPath = Path.Combine(inst.PathIndie, "logs", "latest.log");
            if (!File.Exists(logPath))
            {
                LabLog.Text = "未找到 logs/latest.log";
                _lastLogInfo = "latest.log：未找到";
                return;
            }

            using var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            const int maxBytes = 128 * 1024;
            var take = (int)Math.Min(fs.Length, maxBytes);
            fs.Seek(-take, SeekOrigin.End);
            var buf = new byte[take];
            var read = fs.Read(buf, 0, take);
            var text = Encoding.UTF8.GetString(buf, 0, read);
            var warn = 0;
            var error = 0;
            using (var reader = new StringReader(text))
            {
                while (reader.ReadLine() is { } line)
                {
                    if (line.Contains("/ERROR", StringComparison.OrdinalIgnoreCase) || line.Contains(" ERROR ", StringComparison.OrdinalIgnoreCase)) error++;
                    else if (line.Contains("/WARN", StringComparison.OrdinalIgnoreCase) || line.Contains(" WARN ", StringComparison.OrdinalIgnoreCase)) warn++;
                }
            }

            var sizeKb = fs.Length / 1024;
            LabLog.Text = $"大小 {sizeKb} KB · 最近 128 KB 内 WARN {warn} 行 / ERROR {error} 行";
            _lastLogInfo = $"latest.log：{sizeKb} KB，最近 128 KB 内 WARN {warn} 行 / ERROR {error} 行";
        }
        catch (Exception ex)
        {
            LabLog.Text = "读取日志失败：" + ex.Message;
            _lastLogInfo = "";
        }
    }

    private void _AppendHistory(string line)
    {
        _history.Add(line);
        if (_history.Count > 200) _history.RemoveRange(0, _history.Count - 200);
    }

    private void BtnSample_Click(object sender, MouseButtonEventArgs e)
    {
        _OnTick();
    }

    private void BtnReset_Click(object sender, MouseButtonEventArgs e)
    {
        _session = null;
        _history.Clear();
        _lastLogInfo = "";
        LabHistory.Text = "（暂无采样记录）";
        LabCpu.Text = LabWorkingSet.Text = LabPrivate.Text = LabThreads.Text = LabElapsed.Text = LabPeak.Text = LabLog.Text = "-";
        LabStatus.Text = "统计已重置，将在下一秒重新开始采样。";
        _OnTick();
    }

    private void BtnCopy_Click(object sender, MouseButtonEventArgs e)
    {
        if (_session is null)
        {
            HintService.Hint("还没有采样数据，请先启动游戏或点击「立即采样」。", HintType.Info);
            return;
        }

        try
        {
            var inst = ModInstanceList.McMcInstanceSelected;
            var report = _session.BuildReport(inst?.Name);
            if (_lastLogInfo.Length > 0) report += "\n" + _lastLogInfo;
            Clipboard.SetText(report);
            HintService.Hint("已复制运行监控报告。", HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }
}
