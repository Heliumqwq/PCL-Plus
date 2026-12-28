using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace PCL;

/// <summary>启动器迁移+：扫描其他启动器实例并安全复制导入当前游戏目录。</summary>
public partial class PageToolsImport
{
    private readonly List<string> _roots = [];
    private List<LauncherInstance> _items = [];
    private bool _busy;

    public PageToolsImport()
    {
        InitializeComponent();
        PageEnter += _OnPageEnter;
        ComboInstances.SelectionChanged += (_, _) => _UpdateDetail();
    }

    private void _OnPageEnter()
    {
        _RefreshCurrent();
        if (_roots.Count == 0) _LoadDefaultRoots();
        _UpdateRootsText();
    }

    private void _RefreshCurrent()
    {
        var mc = ModFolder.mcFolderSelected ?? "";
        LabCurrent.Text = string.IsNullOrWhiteSpace(mc)
            ? "当前尚未选择游戏目录。"
            : $"当前 PCL+ 游戏目录：{mc}";
    }

    private void _LoadDefaultRoots()
    {
        _roots.Clear();
        foreach (var r in ModLauncherImport.DiscoverDefaultRoots(ModFolder.mcFolderSelected))
            _roots.Add(r);
    }

    private void _UpdateRootsText()
    {
        TextRoots.Text = _roots.Count == 0
            ? "（未探测到常见启动器目录，可点击「添加目录」手动选择）"
            : string.Join("\r\n", _roots);
    }

    private void BtnResetRoots_Click(object sender, MouseButtonEventArgs e)
    {
        _LoadDefaultRoots();
        _UpdateRootsText();
        LabStatus.Text = "已恢复自动探测目录，点击「扫描实例」重新扫描。";
    }

    private void BtnAddRoot_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "选择其他启动器的 .minecraft 或 instances 目录" };
            if (dialog.ShowDialog() != true) return;
            var dir = dialog.FolderName;
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;
            var full = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (_roots.Any(r => string.Equals(r, full, StringComparison.OrdinalIgnoreCase)))
            {
                HintService.Hint("该目录已在扫描列表中。", HintType.Info);
                return;
            }

            _roots.Add(full);
            _UpdateRootsText();
            HintService.Hint("已添加目录，点击「扫描实例」查找实例。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Import] 选择目录失败", ModBase.LogLevel.Debug);
            HintService.Hint("选择目录失败：" + ex.Message, HintType.Error);
        }
    }

    private async void BtnScan_Click(object sender, MouseButtonEventArgs e)
    {
        await ScanAsync();
    }

    private async Task ScanAsync()
    {
        if (_busy) return;
        var mc = ModFolder.mcFolderSelected ?? "";
        if (string.IsNullOrWhiteSpace(mc))
        {
            LabStatus.Text = "尚未选择 PCL+ 游戏目录，无法扫描。";
            return;
        }

        _busy = true;
        BtnScan.IsEnabled = false;
        BtnImport.IsEnabled = false;
        BtnAddRoot.IsEnabled = false;
        BtnResetRoots.IsEnabled = false;
        LabStatus.Text = "正在扫描其他启动器实例并统计体积……";
        LabDetail.Text = "";
        ComboInstances.Items.Clear();
        _items = [];

        var roots = _roots.ToList();
        try
        {
            var items = await Task.Run(() =>
            {
                var found = ModLauncherImport.Discover(roots, mc);
                foreach (var item in found) ModLauncherImport.Measure(item);
                return found;
            });

            _items = items;
            if (items.Count == 0)
            {
                LabStatus.Text = "没有在已列出的目录中发现其他启动器的实例。\n可尝试「添加目录」指向其他启动器的 .minecraft 或 instances 文件夹，或确认其他启动器是否安装在自定义路径。";
            }
            else
            {
                foreach (var item in items)
                    ComboInstances.Items.Add(new MyComboBoxItem { Content = item.DisplayTitle });
                ComboInstances.SelectedIndex = 0;
                LabStatus.Text = $"共发现 {items.Count} 个可导入实例（已排除当前 PCL+ 版本目录内的实例）。";
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Import] 扫描实例失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "扫描失败：" + ex.Message;
        }
        finally
        {
            _busy = false;
            BtnScan.IsEnabled = true;
            BtnImport.IsEnabled = true;
            BtnAddRoot.IsEnabled = true;
            BtnResetRoots.IsEnabled = true;
            _UpdateDetail();
        }
    }

    private void _UpdateDetail()
    {
        var idx = ComboInstances.SelectedIndex;
        LabDetail.Text = idx >= 0 && idx < _items.Count ? _items[idx].Detail : "";
    }

    private async void BtnImport_Click(object sender, MouseButtonEventArgs e)
    {
        if (_busy) return;
        var idx = ComboInstances.SelectedIndex;
        if (idx < 0 || idx >= _items.Count)
        {
            HintService.Hint("请先扫描并选择一个要导入的实例。", HintType.Info);
            return;
        }

        var item = _items[idx];
        var mc = ModFolder.mcFolderSelected ?? "";
        if (string.IsNullOrWhiteSpace(mc)) return;
        var versionsFolder = Path.Combine(mc, "versions");

        _busy = true;
        BtnImport.IsEnabled = false;
        BtnScan.IsEnabled = false;
        BtnAddRoot.IsEnabled = false;
        BtnResetRoots.IsEnabled = false;
        LabResult.Text = $"正在导入「{item.Name}」……";
        try
        {
            var result = await Task.Run(() => ModLauncherImport.Import(item, versionsFolder));
            if (result.Success)
            {
                var text = result.Message;
                if (result.Warnings.Count > 0)
                    text += "\n提示：" + string.Join("；", result.Warnings);
                LabResult.Text = text;
                HintService.Hint($"已导入实例「{result.TargetName}」，已在版本列表中刷新。", HintType.Success);

                // 刷新版本列表，使新导入的实例立即可选
                try
                {
                    ModLoader.LoaderFolderRun(ModInstanceList.mcInstanceListLoader, ModFolder.mcFolderSelected,
                        ModLoader.LoaderFolderRunType.ForceRun, 1, @"versions\");
                }
                catch (Exception ex)
                {
                    ModBase.Log(ex, "[Import] 刷新版本列表失败", ModBase.LogLevel.Debug);
                }
            }
            else
            {
                LabResult.Text = result.Message;
                HintService.Hint("导入失败：" + result.Message, HintType.Error);
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Import] 导入实例异常", ModBase.LogLevel.Debug);
            LabResult.Text = "导入失败：" + ex.Message;
            HintService.Hint("导入失败：" + ex.Message, HintType.Error);
        }
        finally
        {
            _busy = false;
            BtnImport.IsEnabled = true;
            BtnScan.IsEnabled = true;
            BtnAddRoot.IsEnabled = true;
            BtnResetRoots.IsEnabled = true;
        }
    }
}
