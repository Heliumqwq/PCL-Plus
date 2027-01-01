using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PCL.Core.App;
using PCL.Core.UI;

namespace PCL;

/// <summary>版本打包+：将当前实例按勾选组件打包为独立单 EXE，支持体积预估、进度、取消与日志。</summary>
public partial class PageToolsPack
{
    private bool _busy;
    private bool _initialized;
    private bool _suppressComponentChange;
    private int _estimateVersion;
    private CancellationTokenSource? _cts;
    private string? _lastOutput;
    private string? _lastLog;
    private string? _inspectPath;
    private string? _inspectSummary;
    private string? _lastExtractDir;

    public PageToolsPack()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (!_initialized)
            {
                _initialized = true;
                RefreshInstance();
            }
        };
        Unloaded += (_, _) => _cts?.Cancel();
    }

    private void RefreshInstance()
    {
        var inst = ModInstanceList.McMcInstanceSelected;
        if (inst is null)
        {
            LabInstance.Text = "当前未选择实例。请先在「版本选择」中选中要打包的游戏版本。";
            LabPlan.Text = "未选择实例，无法预估体积。";
            BtnPack.IsEnabled = false;
            return;
        }

        BtnPack.IsEnabled = !_busy;
        LabInstance.Text = $"当前实例：{inst.Name}　版本目录：{inst.PathInstance}";
        if (string.IsNullOrWhiteSpace(TextPackName.Text))
        {
            TextPackName.Text = inst.Name + "-Pack";
            _initialized = true; // 避免 TextChanged 递归
        }

        _ = UpdateEstimateAsync();
    }

    private VersionPackComponents GetSelectedComponents()
    {
        var components = VersionPackComponents.None;
        if (ChkCore.Checked == true) components |= VersionPackComponents.GameCore;
        if (ChkMods.Checked == true) components |= VersionPackComponents.Mods;
        if (ChkResourcePacks.Checked == true) components |= VersionPackComponents.ResourcePacks;
        if (ChkShaderPacks.Checked == true) components |= VersionPackComponents.ShaderPacks;
        if (ChkConfig.Checked == true) components |= VersionPackComponents.Config;
        if (ChkSaves.Checked == true) components |= VersionPackComponents.Saves;
        if (ChkJava.Checked == true) components |= VersionPackComponents.JavaRuntime;
        return components;
    }

    private VersionPackOptions? BuildOptions(out string error)
    {
        error = "";
        var inst = ModInstanceList.McMcInstanceSelected;
        if (inst is null)
        {
            error = "请先选择一个实例。";
            return null;
        }

        var components = GetSelectedComponents();
        if (components == VersionPackComponents.None)
        {
            error = "请至少勾选一个需要打包的组件。";
            return null;
        }

        string? javaHome = null;
        if (components.HasFlag(VersionPackComponents.JavaRuntime))
        {
            javaHome = ModVersionPack.FindJavaHome();
            if (string.IsNullOrWhiteSpace(javaHome))
            {
                error = "已勾选 Java 运行时，但未在系统中找到可用的 Java，请取消勾选或先安装 Java 21。";
                return null;
            }
        }

        return new VersionPackOptions
        {
            PackName = string.IsNullOrWhiteSpace(TextPackName.Text) ? inst.Name + "-Pack" : TextPackName.Text.Trim(),
            InstanceName = inst.Name,
            InstanceDir = inst.PathInstance,
            IndieDir = inst.PathIndie,
            McRoot = ModFolder.mcFolderSelected,
            Components = components,
            JavaHome = javaHome,
            StubExePath = Basics.ExecutablePath
        };
    }

    private async Task UpdateEstimateAsync()
    {
        if (_busy) return;
        var version = Interlocked.Increment(ref _estimateVersion);
        if (ModInstanceList.McMcInstanceSelected is null) return;
        if (BuildOptions(out var error) is not { } options)
        {
            LabPlan.Text = "无法预估：" + error;
            return;
        }

        LabPlan.Text = "正在统计所选组件文件与依赖（可能需要几秒）…";
        try
        {
            var plan = await Task.Run(() => ModVersionPack.BuildPlan(options));
            if (version != _estimateVersion) return;
            var stubBytes = 0L;
            try
            {
                var stub = string.IsNullOrWhiteSpace(options.StubExePath) ? Environment.ProcessPath : options.StubExePath;
                if (!string.IsNullOrWhiteSpace(stub) && File.Exists(stub)) stubBytes = new FileInfo(stub).Length;
            }
            catch { }

            var byComponent = plan.Files.GroupBy(f => f.Component)
                .Select(g => $"{ComponentLabel(g.Key)} {g.Count()} 个 / {ModVersionPack.FormatSize(g.Sum(f => f.Size))}");
            var lines = new[]
            {
                $"已选组件：{ModVersionPack.DescribeComponents(plan.Components)}",
                $"文件数量：{plan.Files.Count} 个（另有本地库 {plan.NativeExtracts.Count} 个）",
                $"原始大小：{ModVersionPack.FormatSize(plan.TotalBytes)}",
                $"预估单 EXE：约 {ModVersionPack.EstimateOutputSize(plan.TotalBytes, stubBytes)}（含启动器模板 {ModVersionPack.FormatSize(stubBytes)}）",
                "明细：" + string.Join("；", byComponent),
                plan.Warnings.Count > 0 ? $"提示：{plan.Warnings.Count} 条警告（{plan.Warnings[0]}）" : "依赖检查：通过"
            };
            if (plan.Components.HasFlag(VersionPackComponents.JavaRuntime))
                lines = lines.Append("Java 运行时：" + (options.JavaHome ?? "未检测到")).ToArray();
            LabPlan.Text = string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            if (version != _estimateVersion) return;
            LabPlan.Text = "无法预估：" + ex.Message;
        }
    }

    private static string ComponentLabel(string component)
    {
        return component switch
        {
            "GameCore" => "游戏本体",
            "Mods" => "Mod",
            "ResourcePacks" => "材质包",
            "ShaderPacks" => "光影包",
            "Config" => "配置",
            "Saves" => "存档",
            "JavaRuntime" => "Java",
            _ => component
        };
    }

    private void Component_Changed(object sender, bool user)
    {
        if (!_initialized || _suppressComponentChange) return;
        _ = UpdateEstimateAsync();
    }

    private void SetComponents(VersionPackComponents components)
    {
        _suppressComponentChange = true;
        try
        {
            ChkCore.Checked = components.HasFlag(VersionPackComponents.GameCore);
            ChkMods.Checked = components.HasFlag(VersionPackComponents.Mods);
            ChkResourcePacks.Checked = components.HasFlag(VersionPackComponents.ResourcePacks);
            ChkShaderPacks.Checked = components.HasFlag(VersionPackComponents.ShaderPacks);
            ChkConfig.Checked = components.HasFlag(VersionPackComponents.Config);
            ChkSaves.Checked = components.HasFlag(VersionPackComponents.Saves);
            ChkJava.Checked = components.HasFlag(VersionPackComponents.JavaRuntime);
        }
        finally
        {
            _suppressComponentChange = false;
        }

        _ = UpdateEstimateAsync();
    }

    private void BtnSelectAll_Click(object sender, MouseButtonEventArgs e)
    {
        SetComponents(VersionPackComponents.All);
    }

    private void BtnSelectCore_Click(object sender, MouseButtonEventArgs e)
    {
        SetComponents(VersionPackComponents.GameCore);
    }

    private void BtnSelectNone_Click(object sender, MouseButtonEventArgs e)
    {
        SetComponents(VersionPackComponents.None);
    }

    private void TextPackName_Changed(object sender, TextChangedEventArgs e)
    {
        if (!_initialized) return;
        _ = UpdateEstimateAsync();
    }

    private void BtnRefresh_Click(object sender, MouseButtonEventArgs e)
    {
        RefreshInstance();
    }

    private async void BtnPack_Click(object sender, MouseButtonEventArgs e)
    {
        if (_busy) return;
        if (BuildOptions(out var error) is not { } options)
        {
            HintService.Hint(error, HintType.Error);

            LabProgress.Text = error;
            return;
        }

        var safeName = string.Join("_", options.PackName.Split(Path.GetInvalidFileNameChars(),
            StringSplitOptions.RemoveEmptyEntries)).Trim().TrimEnd('.', ' ');
        if (string.IsNullOrWhiteSpace(safeName)) safeName = "PCLPlusPack";
        var initialDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var output = SystemDialogs.SelectSaveFile("保存版本包为单 EXE", safeName + ".exe",
            "PCL+ 版本包 (*.exe)|*.exe", initialDir);
        if (string.IsNullOrWhiteSpace(output)) return;
        if (!output.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) output += ".exe";

        _busy = true;
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        SetControlsEnabled(false);
        BtnCancel.IsEnabled = true;
        ProgressPack.Value = 0;
        LabProgress.Text = "正在准备打包…";
        LabResult.Text = "";
        _lastOutput = null;
        _lastLog = null;
        BtnOpen.IsEnabled = false;
        BtnLog.IsEnabled = false;

        var progress = new Progress<VersionPackProgress>(p =>
        {
            ProgressPack.Value = Math.Clamp(p.Percent, 0, 100);
            LabProgress.Text = p.Message;
        });
        try
        {
            var result = await ModVersionPack.CreatePackAsync(options, output, progress, _cts.Token);
            _lastOutput = result.OutputPath;
            _lastLog = result.LogPath;
            ProgressPack.Value = 100;
            LabProgress.Text = $"打包完成：{Path.GetFileName(result.OutputPath)}";
            LabResult.Text = $"原始 {ModVersionPack.FormatSize(result.OriginalBytes)} → 输出 {ModVersionPack.FormatSize(result.OutputBytes)}，" +
                             $"文件 {result.FileCount} 个，SHA-256：{result.Sha256}\n打包日志：{result.LogPath}" +
                             (result.Warnings.Count > 0 ? $"\n警告 {result.Warnings.Count} 条，详见日志。" : "");
            HintService.Hint("版本包已生成：" + Path.GetFileName(result.OutputPath), HintType.Success);
            BtnOpen.IsEnabled = true;
            BtnLog.IsEnabled = true;
        }
        catch (OperationCanceledException)
        {
            LabProgress.Text = "已取消打包。";
            HintService.Hint("已取消打包。", HintType.Info);
            if (File.Exists(output + ".log")) _lastLog = output + ".log";
            BtnLog.IsEnabled = File.Exists(output + ".log");
        }
        catch (Exception ex)
        {
            LabProgress.Text = "打包失败：" + ex.Message;
            LabResult.Text = "日志：" + output + ".log";
            HintService.Hint("打包失败：" + ex.Message, HintType.Error);
            ModBase.Log(ex, "[Pack] 打包失败", ModBase.LogLevel.Debug);
            if (File.Exists(output + ".log"))
            {
                _lastLog = output + ".log";
                BtnLog.IsEnabled = true;
            }
        }
        finally
        {
            _busy = false;
            _cts?.Dispose();
            _cts = null;
            SetControlsEnabled(true);
            BtnCancel.IsEnabled = false;
        }
    }

    private void BtnCancel_Click(object sender, MouseButtonEventArgs e)
    {
        if (_cts is null) return;
        BtnCancel.IsEnabled = false;
        LabProgress.Text = "正在取消…";
        _cts.Cancel();
    }

    private void BtnOpen_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastOutput)) return;
        try
        {
            ModBase.OpenExplorer(_lastOutput);
        }
        catch (Exception ex)
        {
            HintService.Hint("打开目录失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnLog_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastLog) || !File.Exists(_lastLog)) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_lastLog) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            HintService.Hint("打开日志失败：" + ex.Message, HintType.Error);
        }
    }

    private async void BtnInspect_Click(object sender, MouseButtonEventArgs e)
    {
        if (_busy) return;
        var path = SystemDialogs.SelectFile("PCL+ 版本包 (*.exe)|*.exe", "选择要校验的版本包",
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        if (string.IsNullOrWhiteSpace(path)) return;
        LabInspect.Text = "正在校验版本包完整性…";
        BtnExtract.IsEnabled = false;
        BtnCopyInspect.IsEnabled = false;
        BtnOpenPack.IsEnabled = false;
        BtnExportInspect.IsEnabled = false;
        BtnInspect.IsEnabled = false;
        _inspectSummary = null;
        try
        {
            var info = await Task.Run(() => ModVersionPack.InspectPack(path));
            if (!info.Valid)
            {
                LabInspect.Text = "校验失败：" + info.Error;
                HintService.Hint("版本包校验失败：" + info.Error, HintType.Error);
                return;
            }

            _inspectPath = path;
            BtnExtract.IsEnabled = true;
            BtnOpenPack.IsEnabled = true;
            var components = string.IsNullOrWhiteSpace(info.Components) ? "未知" : info.Components;
            _inspectSummary = string.Join("\n", new[]
            {
                $"校验结果：通过（SHA-256 一致）",
                $"文件：{Path.GetFileName(path)}（{ModVersionPack.FormatSize(info.FileBytes)}）",
                $"版本包：{info.PackName}　游戏版本：{info.VersionName}",
                $"包含组件：{components}",
                $"主类：{info.MainClass}",
                $"文件数：{info.EntryCount} 个，解压后大小：{ModVersionPack.FormatSize(info.UncompressedBytes)}，负载：{ModVersionPack.FormatSize(info.PayloadBytes)}",
                $"负载 SHA-256：{info.Sha256}"
            });
            LabInspect.Text = _inspectSummary;
            BtnCopyInspect.IsEnabled = true;
            BtnExportInspect.IsEnabled = true;
            HintService.Hint("版本包校验通过。", HintType.Success);
        }
        catch (Exception ex)
        {
            LabInspect.Text = "校验失败：" + ex.Message;
            HintService.Hint("校验失败：" + ex.Message, HintType.Error);
        }
        finally
        {
            BtnInspect.IsEnabled = true;
        }
    }

    private async void BtnExtract_Click(object sender, MouseButtonEventArgs e)
    {
        if (_busy || string.IsNullOrWhiteSpace(_inspectPath)) return;
        var target = SystemDialogs.SelectFolder("选择解包目录");
        if (string.IsNullOrWhiteSpace(target)) return;
        _busy = true;
        _lastExtractDir = null;
        BtnInspect.IsEnabled = false;
        BtnExtract.IsEnabled = false;
        BtnOpenExtract.IsEnabled = false;
        ProgressPack.Value = 0;
        LabInspect.Text = "正在解包…";
        var progress = new Progress<VersionPackProgress>(p =>
        {
            ProgressPack.Value = Math.Clamp(p.Percent, 0, 100);
            LabInspect.Text = p.Message;
        });
        try
        {
            await ModVersionPack.ExtractExistingPackAsync(_inspectPath, target, progress);
            _lastExtractDir = target;
            ProgressPack.Value = 100;
            LabInspect.Text = $"解包完成：{target}\n已还原版本目录与所选组件，可直接用启动器或版本包继续使用。";
            HintService.Hint("版本包已解包到：" + target, HintType.Success);
            BtnOpenExtract.IsEnabled = true;
        }
        catch (Exception ex)
        {
            LabInspect.Text = "解包失败：" + ex.Message;
            HintService.Hint("解包失败：" + ex.Message, HintType.Error);
        }
        finally
        {
            _busy = false;
            BtnInspect.IsEnabled = true;
            BtnExtract.IsEnabled = _inspectPath is not null;
        }
    }

    private void BtnOpenPack_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_inspectPath)) return;
        try
        {
            ModBase.OpenExplorer(_inspectPath);
        }
        catch (Exception ex)
        {
            HintService.Hint("打开目录失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnExportInspect_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_inspectSummary))
        {
            HintService.Hint("请先校验一个版本包。", HintType.Info);
            return;
        }

        try
        {
            var baseName = string.IsNullOrWhiteSpace(_inspectPath)
                ? "版本包校验摘要"
                : Path.GetFileNameWithoutExtension(_inspectPath) + "-校验摘要";
            var path = SystemDialogs.SelectSaveFile("导出校验摘要", baseName + ".txt",
                "文本文件 (*.txt)|*.txt", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            if (string.IsNullOrWhiteSpace(path)) return;
            if (!path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) path += ".txt";
            File.WriteAllText(path, _inspectSummary, new System.Text.UTF8Encoding(true));
            HintService.Hint("校验摘要已导出到：" + path, HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("导出失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnCopyInspect_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_inspectSummary))
        {
            HintService.Hint("请先校验一个版本包。", HintType.Info);
            return;
        }

        try
        {
            Clipboard.SetText(_inspectSummary);
            HintService.Hint("已复制校验摘要。", HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnOpenExtract_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastExtractDir)) return;
        try
        {
            ModBase.OpenExplorer(_lastExtractDir);
        }
        catch (Exception ex)
        {
            HintService.Hint("打开目录失败：" + ex.Message, HintType.Error);
        }
    }

    private void SetControlsEnabled(bool enabled)
    {
        ChkCore.IsEnabled = enabled;
        ChkMods.IsEnabled = enabled;
        ChkResourcePacks.IsEnabled = enabled;
        ChkShaderPacks.IsEnabled = enabled;
        ChkConfig.IsEnabled = enabled;
        ChkSaves.IsEnabled = enabled;
        ChkJava.IsEnabled = enabled;
        BtnSelectAll.IsEnabled = enabled;
        BtnSelectCore.IsEnabled = enabled;
        BtnSelectNone.IsEnabled = enabled;
        TextPackName.IsEnabled = enabled;
        BtnPack.IsEnabled = enabled && ModInstanceList.McMcInstanceSelected is not null;
        BtnRefresh.IsEnabled = enabled;
    }
}
