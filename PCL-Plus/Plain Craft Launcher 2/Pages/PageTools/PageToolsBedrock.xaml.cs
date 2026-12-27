using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace PCL;

/// <summary>基岩版启动+：检测微软商店安装的基岩版正式版 / 预览版并通过 AppsFolder 启动。</summary>
public partial class PageToolsBedrock
{
    private List<BedrockInstall> _packages = [];
    private bool _detecting;

    public PageToolsBedrock()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (_packages.Count == 0 && !_detecting) _ = DetectAsync();
        };
    }

    private async void BtnDetect_Click(object sender, MouseButtonEventArgs e)
    {
        await DetectAsync();
    }

    private async Task DetectAsync()
    {
        if (_detecting) return;
        _detecting = true;
        BtnDetect.IsEnabled = false;
        LabStatus.Text = "正在通过 Windows 应用包信息检测基岩版……";
        try
        {
            var (packages, error) = await Task.Run(() =>
            {
                var list = ModBedrockLauncher.QueryInstalled(out var err);
                return (list, err);
            });
            _packages = packages;
            if (_packages.Count == 0)
            {
                LabStatus.Text = error.Length > 0
                    ? "未检测到已安装的基岩版。" + error
                    : "未检测到已安装的 Minecraft 基岩版（正式版或预览版）。可点击「打开微软商店」安装。";
                LabList.Text = "未发现 Microsoft.MinecraftUWP 或 Microsoft.MinecraftWindowsBeta 应用包。";
                return;
            }

            LabStatus.Text = $"检测完成：找到 {_packages.Count} 个基岩版应用包。" + (error.Length > 0 ? "（" + error + "）" : "");
            LabList.Text = string.Join("\n\n", _packages.Select(p =>
            {
                var exe = ModBedrockLauncher.GetGameExecutable(p.InstallLocation);
                var exeState = p.InstallLocation.Length > 0 && File.Exists(exe) ? "存在" : "未找到（可能受 WindowsApps 权限限制）";
                return $"{p.DisplayName}\n  包名：{p.PackageName}\n  版本：{p.Version}　状态：{p.Status}\n  AUMID：{p.AumId}\n  安装位置：{p.InstallLocation}\n  Minecraft.Windows.exe：{exeState}\n  存档目录：{ModBedrockLauncher.GetWorldsFolder(p.PackageName)}";
            }));
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Bedrock] 检测失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "检测失败：" + ex.Message;
        }
        finally
        {
            _detecting = false;
            BtnDetect.IsEnabled = true;
        }
    }

    private void _Launch(bool preview)
    {
        var target = _packages.FirstOrDefault(p => p.IsPreview == preview);
        if (target is null)
        {
            HintService.Hint(preview
                ? "未检测到已安装的基岩版预览版。请先点击「检测已安装版本」，或通过微软商店安装 Minecraft Preview。"
                : "未检测到已安装的基岩版正式版。请先点击「检测已安装版本」，或通过微软商店安装 Minecraft。", HintType.Info);
            return;
        }

        try
        {
            var psi = new ProcessStartInfo("explorer.exe", ModBedrockLauncher.BuildLaunchArguments(target))
            {
                UseShellExecute = true
            };
            Process.Start(psi);
            LabStatus.Text = $"已请求系统启动：{target.DisplayName} {target.Version}（AUMID：{target.AumId}）。";
            HintService.Hint($"已拉起 {target.DisplayName}，首次启动可能需要几秒。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Bedrock] 启动失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "启动失败：" + ex.Message;
            HintService.Hint("启动基岩版失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnLaunchRelease_Click(object sender, MouseButtonEventArgs e) => _Launch(false);

    private void BtnLaunchPreview_Click(object sender, MouseButtonEventArgs e) => _Launch(true);

    private void BtnStore_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var preview = _packages.Count > 0 && _packages.All(p => p.IsPreview);
            Process.Start(new ProcessStartInfo(ModBedrockLauncher.StoreUriFor(preview)) { UseShellExecute = true });
            LabStatus.Text = preview
                ? "已打开微软商店搜索 Minecraft Preview。"
                : "已打开微软商店的 Minecraft 基岩版页面（商品 ID 9NBLGGH2JHXJ）。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Bedrock] 打开商店失败", ModBase.LogLevel.Debug);
            HintService.Hint("打开微软商店失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnWorlds_Click(object sender, MouseButtonEventArgs e)
    {
        var target = _packages.FirstOrDefault(p => !p.IsPreview) ?? _packages.FirstOrDefault();
        if (target is null)
        {
            HintService.Hint("请先检测已安装的基岩版。", HintType.Info);
            return;
        }

        var worlds = ModBedrockLauncher.GetWorldsFolder(target.PackageName);
        try
        {
            if (!Directory.Exists(worlds))
            {
                HintService.Hint("尚未生成存档目录（首次进入游戏并创建/进入世界后才会出现）：" + worlds, HintType.Info);
                LabStatus.Text = "存档目录不存在：" + worlds;
                return;
            }

            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{worlds}\"") { UseShellExecute = true });
            LabStatus.Text = "已打开存档目录：" + worlds;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Bedrock] 打开存档目录失败", ModBase.LogLevel.Debug);
            HintService.Hint("打开存档目录失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnCopy_Click(object sender, MouseButtonEventArgs e)
    {
        var target = _packages.FirstOrDefault(p => !p.IsPreview) ?? _packages.FirstOrDefault();
        var aumid = target?.AumId ?? ModBedrockLauncher.ReleaseAumId;
        try
        {
            Clipboard.SetText($"explorer.exe shell:AppsFolder\\{aumid}");
            HintService.Hint("已复制启动命令（可在运行窗口直接执行）。", HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }
}
