using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using PCL.Core.App;

namespace PCL;

/// <summary>插件添加的新功能页：展示插件声明的说明、贴图图标与可执行动作。</summary>
public partial class PageToolsPluginFunction
{
    private ModPlugin? _plugin;
    private PluginFunction? _function;

    public PageToolsPluginFunction()
    {
        InitializeComponent();
    }

    public void ShowFunction(ModPlugin plugin, PluginFunction function)
    {
        _plugin = plugin;
        _function = function;
        CardMain.Title = function.Name;
        LabPlugin.Text = $"来自第三方插件：{plugin.Name} v{plugin.Version}（作者：{plugin.Author}）";
        LabDescription.Text = function.Description;
        LabDescription.Visibility = string.IsNullOrWhiteSpace(function.Description) ? Visibility.Collapsed : Visibility.Visible;
        LabContent.Text = function.Content;
        LabContent.Visibility = string.IsNullOrWhiteSpace(function.Content) ? Visibility.Collapsed : Visibility.Visible;
        LabStatus.Text = "";
        PanActions.Children.Clear();

        _RefreshIcon(plugin, function);

        foreach (var action in function.Actions)
        {
            var captured = action;
            var button = new MyButton
            {
                Height = 35,
                MinWidth = 140,
                Padding = new Thickness(13, 0, 13, 0),
                Margin = new Thickness(0, 0, 15, 15),
                Text = action.Label,
                ToolTip = action.Type switch
                {
                    "url" => "打开网站：" + action.Value,
                    "copy" => "复制文本到剪贴板",
                    "folder" => "打开文件夹：" + action.Value,
                    _ => ""
                }
            };
            button.Click += (_, _) => _RunAction(captured);
            PanActions.Children.Add(button);
        }

        if (function.Actions.Count == 0 && string.IsNullOrWhiteSpace(function.Content) &&
            string.IsNullOrWhiteSpace(function.Description))
            LabStatus.Text = "该插件功能没有提供说明或动作。";
    }

    private void _RefreshIcon(ModPlugin plugin, PluginFunction function)
    {
        try
        {
            var path = string.IsNullOrWhiteSpace(function.Icon) ? null : plugin.ExtractTexture(function.Icon);
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                ImgIcon.Source = null;
                ImgIcon.Visibility = Visibility.Collapsed;
                return;
            }

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(path);
            image.DecodePixelWidth = 96;
            image.EndInit();
            image.Freeze();
            ImgIcon.Source = image;
            ImgIcon.Visibility = Visibility.Visible;
        }
        catch (Exception)
        {
            ImgIcon.Source = null;
            ImgIcon.Visibility = Visibility.Collapsed;
        }
    }

    private void _RunAction(PluginFunctionAction action)
    {
        try
        {
            switch (action.Type)
            {
                case "url":
                    if (!ModPlugin.IsHttpUrl(action.Value))
                    {
                        LabStatus.Text = "插件提供的链接无效，已拒绝打开。";
                        return;
                    }

                    ModBase.OpenWebsite(action.Value);
                    LabStatus.Text = "已打开网站：" + action.Value;
                    break;
                case "copy":
                    Clipboard.SetText(action.Value);
                    HintService.Hint("已复制到剪贴板。", HintType.Success);
                    LabStatus.Text = "已复制文本到剪贴板。";
                    break;
                case "folder":
                    _OpenFolder(action.Value);
                    break;
                default:
                    LabStatus.Text = "不支持的插件动作类型：" + action.Type;
                    break;
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 执行插件功能动作失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "执行失败：" + ex.Message;
        }
    }

    private void _OpenFolder(string value)
    {
        try
        {
            var pclRoot = Path.GetFullPath(ModBase.exePath);
            var gameRoot = string.IsNullOrWhiteSpace(ModFolder.mcFolderSelected)
                ? ""
                : Path.GetFullPath(ModFolder.mcFolderSelected);
            string target;
            if (string.Equals(value, "pcl", StringComparison.OrdinalIgnoreCase))
                target = pclRoot;
            else if (string.Equals(value, "game", StringComparison.OrdinalIgnoreCase))
                target = gameRoot;
            else if (Path.IsPathRooted(value))
                target = Path.GetFullPath(value);
            else
                target = Path.GetFullPath(Path.Combine(pclRoot, value));

            if (target.Length == 0 || (!_IsUnder(target, pclRoot) && (gameRoot.Length == 0 || !_IsUnder(target, gameRoot))))
            {
                LabStatus.Text = "出于安全考虑，插件只能打开启动器目录或游戏目录内的文件夹。";
                return;
            }

            if (!Directory.Exists(target))
            {
                LabStatus.Text = "目录不存在：" + target;
                return;
            }

            ModBase.OpenExplorer(target);
            LabStatus.Text = "已打开文件夹：" + target;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 打开插件指定文件夹失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "打开文件夹失败：" + ex.Message;
        }
    }

    private static bool _IsUnder(string path, string root)
    {
        var normalizedPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(normalizedPath, normalizedRoot, StringComparison.OrdinalIgnoreCase)) return true;
        return normalizedPath.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
