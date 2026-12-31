using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PCL;

/// <summary>
///     版本包自解压运行模式：当启动器 EXE 尾部带有 PCLPACK1 负载时，在启动器初始化前拦截，
///     校验并解压内嵌版本到本地缓存，再用内置 / 系统 Java 直接启动游戏。
/// </summary>
public static class ModVersionPackRuntime
{
    public static bool TryRunPackMode()
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath)) return false;
            if (!ModVersionPack.TryReadTrailer(exePath, out var trailer) || trailer is null) return false;
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var window = new PackProgressWindow(exePath, trailer);
            app.Run(window);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

internal sealed class PackProgressWindow : Window
{
    private readonly string _exePath;
    private readonly VersionPackTrailer _trailer;
    private readonly TextBlock _status;
    private readonly ProgressBar _bar;
    private readonly Button _closeButton;
    private readonly Button _openButton;

    public PackProgressWindow(string exePath, VersionPackTrailer trailer)
    {
        _exePath = exePath;
        _trailer = trailer;
        Title = "PCL+ 版本包";
        Width = 520;
        Height = 230;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        Background = new SolidColorBrush(Color.FromRgb(245, 247, 250));

        var panel = new StackPanel { Margin = new Thickness(22, 18, 22, 16) };
        panel.Children.Add(new TextBlock
        {
            Text = "PCL+ 独立版本包",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        });
        _status = new TextBlock
        {
            Text = "正在准备…",
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12),
            MinHeight = 40
        };
        panel.Children.Add(_status);
        _bar = new ProgressBar { Height = 10, Minimum = 0, Maximum = 100, Margin = new Thickness(0, 0, 0, 14) };
        panel.Children.Add(_bar);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        _openButton = new Button { Content = "打开解压目录", Width = 110, Height = 30, Margin = new Thickness(0, 0, 10, 0), IsEnabled = false };
        _openButton.Click += (_, _) =>
        {
            try
            {
                var dir = GetTargetDir();
                if (Directory.Exists(dir)) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
            }
            catch { }
        };
        _closeButton = new Button { Content = "关闭", Width = 80, Height = 30, IsEnabled = false };
        _closeButton.Click += (_, _) => Close();
        buttons.Children.Add(_openButton);
        buttons.Children.Add(_closeButton);
        panel.Children.Add(buttons);
        Content = panel;

        Loaded += async (_, _) => await RunAsync();
    }

    private string GetTargetDir()
    {
        var baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCLPlus", "Packs");
        return Path.Combine(baseDir, _trailer.PayloadShaHex[..16]);
    }

    private void UpdateStatus(string message, double percent)
    {
        _status.Text = message;
        if (percent >= 0) _bar.Value = Math.Clamp(percent, 0, 100);
    }

    private async Task RunAsync()
    {
        try
        {
            var target = GetTargetDir();
            var progress = new Progress<VersionPackProgress>(p => UpdateStatus(p.Message, p.Percent));
            if (!ModVersionPack.IsExtractedReady(target, _trailer))
            {
                UpdateStatus("正在校验并解压版本包（首次运行需要解压，请稍候）…", 0);
                await ModVersionPack.ExtractPayloadAsync(_exePath, _trailer, target, progress);
            }
            else
            {
                UpdateStatus("已找到本地解压缓存，正在准备启动…", 100);
            }

            var manifest = ModVersionPack.ReadManifest(target);
            if (manifest is null || string.IsNullOrWhiteSpace(manifest.MainClass))
                throw new InvalidDataException("版本包清单缺失或不完整。");

            string javaExe;
            if (!string.IsNullOrWhiteSpace(manifest.JavaRelativePath))
            {
                javaExe = Path.Combine(target, manifest.JavaRelativePath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(javaExe))
                    throw new FileNotFoundException("版本包内未找到 Java 运行时：" + javaExe);
            }
            else
            {
                javaExe = ModVersionPack.FindJavaExecutable()
                          ?? throw new FileNotFoundException("未找到可用的 Java。请重新打包并勾选「Java 运行时」，或先安装 Java 21。");
            }

            var args = ModVersionPack.BuildLaunchArguments(manifest, target, javaExe);
            var startInfo = new ProcessStartInfo
            {
                FileName = javaExe,
                WorkingDirectory = target,
                UseShellExecute = false
            };
            foreach (var arg in args) startInfo.ArgumentList.Add(arg);
            Process.Start(startInfo);

            _bar.Value = 100;
            _status.Text = "游戏已启动，正在关闭版本包窗口…";
            _openButton.IsEnabled = true;
            await Task.Delay(1200);
            Close();
        }
        catch (OperationCanceledException)
        {
            _status.Text = "已取消。";
            _closeButton.IsEnabled = true;
            _openButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            _status.Text = "启动失败：" + ex.Message;
            _closeButton.IsEnabled = true;
            _openButton.IsEnabled = true;
            try
            {
                MessageBox.Show(this, "版本包启动失败：\n" + ex.Message, "PCL+ 版本包", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch { }
        }
    }
}
