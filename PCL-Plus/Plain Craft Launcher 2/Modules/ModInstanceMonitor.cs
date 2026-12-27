using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace PCL;

/// <summary>一次进程采样结果。</summary>
public sealed record ProcessSample(
    DateTime Time, double CpuPercent, double WorkingSetMb, double PrivateMb, int Threads, int Handles, TimeSpan Elapsed);

/// <summary>
///     实例运行监控核心（参考方块盒子的实例级性能监控思路）：
///     对启动器拉起的游戏进程做定时采样，计算 CPU 占用（按逻辑处理器数归一化）、工作集 / 私有内存、
///     线程与句柄数，并记录峰值。只读读取进程计数器，不注入、不修改游戏。核心不依赖 WPF，便于离线测试。
/// </summary>
public sealed class InstanceMonitorSession
{
    private readonly Process _process;
    private TimeSpan _lastCpuTime;
    private DateTime _lastSampleAt;
    private bool _hasBaseline;
    private readonly List<ProcessSample> _samples = [];

    public int ProcessId { get; }
    public DateTime StartedAt { get; private set; }
    public bool HasExited { get; private set; }
    public int SampleCount => _samples.Count;
    public double PeakCpuPercent { get; private set; }
    public double PeakWorkingSetMb { get; private set; }
    public double PeakPrivateMb { get; private set; }
    public ProcessSample? LastSample => _samples.Count > 0 ? _samples[^1] : null;
    public IReadOnlyList<ProcessSample> Samples => _samples;

    public InstanceMonitorSession(Process process)
    {
        _process = process ?? throw new ArgumentNullException(nameof(process));
        ProcessId = process.Id;
        try
        {
            StartedAt = process.StartTime;
        }
        catch
        {
            StartedAt = DateTime.Now;
        }
    }

    /// <summary>执行一次采样；进程已退出时返回 null 并设置 HasExited。</summary>
    public ProcessSample? Sample()
    {
        if (HasExited) return null;
        try
        {
            _process.Refresh();
            if (_process.HasExited)
            {
                HasExited = true;
                return null;
            }

            var now = DateTime.Now;
            var cpuTime = _process.TotalProcessorTime;
            var cpuPercent = 0d;
            if (_hasBaseline)
            {
                var elapsed = (now - _lastSampleAt).TotalMilliseconds;
                if (elapsed > 0)
                {
                    var deltaCpu = (cpuTime - _lastCpuTime).TotalMilliseconds;
                    cpuPercent = Math.Clamp(deltaCpu / elapsed / Math.Max(1, Environment.ProcessorCount) * 100d, 0d, 100d);
                }
            }

            _lastCpuTime = cpuTime;
            _lastSampleAt = now;
            _hasBaseline = true;

            var workingSet = _process.WorkingSet64 / 1024d / 1024d;
            var privateBytes = _process.PrivateMemorySize64 / 1024d / 1024d;
            int handles = 0;
            try
            {
                handles = _process.HandleCount;
            }
            catch
            {
                // 某些权限下句柄数不可读
            }

            var threads = 0;
            try
            {
                threads = _process.Threads.Count;
            }
            catch
            {
                // 忽略线程数读取失败
            }

            var elapsedTotal = now - StartedAt;
            if (elapsedTotal < TimeSpan.Zero) elapsedTotal = TimeSpan.Zero;
            var sample = new ProcessSample(now, cpuPercent, workingSet, privateBytes, threads, handles, elapsedTotal);
            _samples.Add(sample);
            PeakCpuPercent = Math.Max(PeakCpuPercent, cpuPercent);
            PeakWorkingSetMb = Math.Max(PeakWorkingSetMb, workingSet);
            PeakPrivateMb = Math.Max(PeakPrivateMb, privateBytes);
            return sample;
        }
        catch (InvalidOperationException)
        {
            HasExited = true;
            return null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            HasExited = true;
            return null;
        }
    }

    public static string FormatDuration(TimeSpan span)
    {
        if (span.TotalHours >= 1) return $"{(int)span.TotalHours} 小时 {span.Minutes} 分 {span.Seconds} 秒";
        if (span.TotalMinutes >= 1) return $"{span.Minutes} 分 {span.Seconds} 秒";
        return $"{span.Seconds} 秒";
    }

    public string BuildReport(string? instanceName)
    {
        var sb = new StringBuilder();
        sb.AppendLine("PCL+ 实例运行监控报告");
        sb.AppendLine($"实例：{(string.IsNullOrWhiteSpace(instanceName) ? "未知（未选择实例）" : instanceName)}");
        sb.AppendLine($"进程 PID：{ProcessId}");
        sb.AppendLine($"采样次数：{SampleCount}");
        sb.AppendLine($"峰值 CPU：{PeakCpuPercent:0.0}%（按 {Environment.ProcessorCount} 个逻辑处理器归一化）");
        sb.AppendLine($"峰值工作集：{PeakWorkingSetMb:0.0} MB");
        sb.AppendLine($"峰值私有内存：{PeakPrivateMb:0.0} MB");
        if (LastSample is { } last)
        {
            sb.AppendLine($"最后采样：CPU {last.CpuPercent:0.0}% · 工作集 {last.WorkingSetMb:0.0} MB · 私有内存 {last.PrivateMb:0.0} MB · 线程 {last.Threads} · 句柄 {last.Handles}");
            sb.AppendLine($"已运行：{FormatDuration(last.Elapsed)}");
        }

        if (HasExited) sb.AppendLine("状态：进程已退出");
        return sb.ToString().TrimEnd();
    }
}
