using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows;
using PCL.Core.App;

namespace PCL;

/// <summary>
///     插件管理页：列出、安装、卸载声明式插件。
/// </summary>
public partial class PageToolsPlugin
{
    private List<ModPlugin> _plugins = [];
    private List<PluginIndexEntry> _sourceItems = [];

    public PageToolsPlugin()
    {
        InitializeComponent();
        Loaded += (_, _) => _Refresh();
        LabFormat.Text = ModPlugin.SampleJson + "\n\n" + ModPlugin.PackageHelp;
        ComboPlugins.SelectionChanged += (_, _) => _RefreshIcon();
    }

    private void _Refresh()
    {
        var (plugins, failures) = ModPlugin.LoadAll();
        _plugins = plugins;

        ComboPlugins.Items.Clear();
        foreach (var plugin in plugins)
            ComboPlugins.Items.Add(new MyComboBoxItem
            {
                Content = $"{plugin.Name} v{plugin.Version}"
            });

        if (plugins.Count > 0) ComboPlugins.SelectedIndex = 0;
        _RefreshIcon();

        var builder = new StringBuilder();
        builder.AppendLine($"插件目录：{ModPlugin.PluginFolder}（含子文件夹）");
        builder.AppendLine($"已安装 {plugins.Count} 个插件，来自 {plugins.Select(p => p.SourceFile).Distinct().Count()} 个文件。");
        foreach (var package in plugins.GroupBy(p => p.SourceFile))
        {
            builder.AppendLine();
            builder.AppendLine($"▸ {Path.GetFileName(package.Key)}" +
                               (package.Count() > 1 ? $"（{package.Count()} 个插件）" : ""));
            foreach (var plugin in package)
            {
                builder.AppendLine($"  {plugin.Name} v{plugin.Version}　by {plugin.Author}" +
                                   (plugin.IsDisabled ? "　[已禁用]" : ""));
                if (!string.IsNullOrWhiteSpace(plugin.Description)) builder.AppendLine("    " + plugin.Description);
                if (plugin.EntryName.Length > 0) builder.AppendLine("    条目：" + plugin.EntryName);
                var parts = new List<string>();
                if (plugin.ColorTheme is not null || plugin.ColorMode is not null) parts.Add("主题");
                if (plugin.Links.Count > 0) parts.Add($"{plugin.Links.Count} 个链接");
                if (plugin.Rules.Count > 0) parts.Add($"{plugin.Rules.Count} 条规则");
                if (plugin.Functions.Count > 0) parts.Add($"{plugin.Functions.Count} 个功能");
                if (plugin.Textures.Count > 0) parts.Add($"{plugin.Textures.Count} 张贴图");
                if (plugin.BackgroundTexture.Length > 0) parts.Add("背景贴图：" + plugin.BackgroundTexture);
                builder.AppendLine("    包含：" + (parts.Count > 0 ? string.Join("、", parts) : "仅信息"));
                if (plugin.Permissions.Count > 0)
                    builder.AppendLine("    权限：" + string.Join("、", plugin.Permissions));
            }
        }

        var (duplicateIds, duplicateRules) = ModPlugin.DetectConflicts(plugins);
        if (duplicateIds.Count > 0 || duplicateRules.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("冲突提示：");
            if (duplicateIds.Count > 0) builder.AppendLine("  重复插件 ID：" + string.Join("、", duplicateIds));
            if (duplicateRules.Count > 0) builder.AppendLine("  重复规则关键词：" + string.Join("、", duplicateRules));
        }

        if (failures.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine($"无法解析的文件（{failures.Count}）：");
            foreach (var (file, error) in failures.Take(6)) builder.AppendLine($"  ✗ {file}：{error}");
        }

        LabPlugins.Text = builder.ToString();
        ModMain.frmToolsLeft?.RefreshPluginFunctions();
    }

    /// <summary>第三方插件导入确认：必须点击确定才继续导入并加载。</summary>
    private static bool _ConfirmThirdPartyPlugin(string detail) =>
        ModMain.MyMsgBox(
            $"你即将导入的是第三方插件，可能含有恶意程序或危险内容。\n\n{detail}\n\n" +
            "插件可以在启动器中添加新功能和贴图，也能修改主题、网页工具与检查规则。请仅导入你信任的来源。\n\n" +
            "点击「确定」继续导入并加载，点击「取消」放弃。",
            "第三方插件警告", "确定", "取消", isWarn: true) == 1;

    private void BtnPluginRefresh_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) => _Refresh();

    private void BtnPluginFolder_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        Directory.CreateDirectory(ModPlugin.PluginFolder);
        ModBase.OpenExplorer(ModPlugin.PluginFolder);
    }

    private void BtnPluginTheme_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var plugin = _Selected();
        if (plugin is null)
        {
            HintService.Hint("请先选择一个插件。", HintType.Error);
            return;
        }

        if (plugin.ColorTheme is null && plugin.ColorMode is null)
        {
            HintService.Hint("该插件没有提供主题。", HintType.Warning);
            return;
        }

        try
        {
            if (!plugin.ApplyTheme())
            {
                HintService.Hint("该插件未声明 theme 权限，已拒绝应用主题。", HintType.Error);
                return;
            }

            HintService.Hint($"已应用「{plugin.Name}」的主题（配色 {(plugin.ColorTheme ?? "不变")}，明暗 {(plugin.ColorMode ?? "不变")}）。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 应用插件主题失败", ModBase.LogLevel.Msgbox, userSummary: "应用插件主题失败");
        }
    }

    private void BtnPluginTexture_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var plugin = _Selected();
        if (plugin is null)
        {
            HintService.Hint("请先选择一个插件。", HintType.Error);
            return;
        }

        var (ok, message, path) = plugin.ApplyBackgroundTexture();
        if (!ok || path is null)
        {
            HintService.Hint(message, HintType.Warning);
            return;
        }

        try
        {
            ModVideoBack.VideoStop();
            ModMain.frmMain.ImgBack.Background = new MyBitmap(path);
            ModMain.frmMain.ImgBack.Visibility = Visibility.Visible;
            HintService.Hint($"{message}（{Path.GetFileName(path)}）", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 显示插件贴图失败", ModBase.LogLevel.Debug);
            HintService.Hint("应用贴图失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnPluginRemove_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var plugin = _Selected();
        if (plugin is null)
        {
            HintService.Hint("请先选择一个插件。", HintType.Error);
            return;
        }

        var packageCount = _plugins.Count(p => p.SourceFile == plugin.SourceFile);
        var extra = packageCount > 1 ? $"\n该文件是插件包，包含 {packageCount} 个插件，会一并卸载。" : "";
        if (ModMain.MyMsgBox($"将删除插件文件：\n{Path.GetFileName(plugin.SourceFile)}\n{extra}\n是否继续？",
                "卸载插件", "卸载", "取消") != 1)
            return;

        var (ok, count) = ModPlugin.Remove(plugin);
        if (ok)
        {
            HintService.Hint(count > 1 ? $"已卸载整个插件包（{count} 个插件）。" : "已卸载。", HintType.Success);
            _Refresh();
        }
        else
        {
            HintService.Hint("卸载失败，文件可能正被占用。", HintType.Error);
        }
    }

    private void BtnPluginInstall_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile(
            "插件文件|*.pclplugin;*.json;*.zip|单个插件|*.json|插件包|*.zip", "选择插件文件");
        if (string.IsNullOrWhiteSpace(path)) return;
        _Install(path);
    }

    private void BtnPluginSite_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        ModBase.OpenWebsite("https://heliumqwq.github.io/PCL-Plus/plugins/");
    }

    private void BtnPluginSample_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        Clipboard.SetText(ModPlugin.SampleJson);
        HintService.Hint("模板已复制。保存为 .pclplugin 后拖回本页即可安装。", HintType.Success);
    }

    private void BtnPluginToggle_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var plugin = _Selected();
        if (plugin is null)
        {
            HintService.Hint("请先选择一个插件。", HintType.Error);
            return;
        }

        var (ok, message) = ModPlugin.Toggle(plugin);
        HintService.Hint(message, ok ? HintType.Success : HintType.Error);
        if (ok) _Refresh();
    }

    private async void BtnSourceAdd_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var source = TextPluginSource.Text?.Trim() ?? "";
        if (source.Length == 0)
        {
            HintService.Hint("请先填写源地址或本地路径。", HintType.Error);
            return;
        }

        var sources = ModPluginSource.Load();
        if (!sources.Contains(source, StringComparer.OrdinalIgnoreCase))
        {
            sources.Add(source);
            ModPluginSource.Save(sources);
        }

        await _RefreshSourceAsync();
    }

    private async void BtnSourceRefresh_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        await _RefreshSourceAsync();
    }

    private async Task _RefreshSourceAsync()
    {
        var sources = ModPluginSource.Load();
        if (sources.Count == 0)
        {
            LabSource.Text = "还没有配置任何插件源。填写一个网址或本地路径后点「添加并读取」。";
            return;
        }

        BtnSourceRefresh.IsEnabled = false;
        LabSource.Text = "正在读取插件源……";
        try
        {
            var all = new List<PluginIndexEntry>();
            var errors = new List<string>();
            var skipped = new List<string>();
            foreach (var source in sources)
            {
                var (entries, error) = await ModPluginSource.FetchAsync(source);
                if (error is not null) errors.Add($"{source}：{error}");

                // 多源按配置顺序优先：同 id 只保留第一个出现的条目
                foreach (var entry in entries)
                {
                    if (entry.Id.Length > 0 && all.Any(e => string.Equals(e.Id, entry.Id, StringComparison.OrdinalIgnoreCase)))
                    {
                        skipped.Add($"{entry.Name}（{entry.Id}）来自 {Path.GetFileName(source)}");
                        continue;
                    }

                    all.Add(entry);
                }
            }

            _sourceItems = all;
            ComboSourceItems.Items.Clear();
            foreach (var entry in all)
                ComboSourceItems.Items.Add(new MyComboBoxItem
                {
                    Content = $"{entry.Name} {entry.Version}（{entry.Id}）"
                });
            if (all.Count > 0) ComboSourceItems.SelectedIndex = 0;

            var builder = new StringBuilder();
            builder.AppendLine($"共 {sources.Count} 个源，读到 {all.Count} 个可安装条目。");
            foreach (var entry in all.Take(10))
                builder.AppendLine($"  · {entry.Name} {entry.Version}　{entry.Description}");
            if (all.Count > 10) builder.AppendLine($"  ……另有 {all.Count - 10} 个");
            if (skipped.Count > 0)
                builder.AppendLine($"  被高优先级源覆盖的条目：{skipped.Count} 个（{string.Join("、", skipped.Take(3))}）");
            foreach (var error in errors) builder.AppendLine("  ✗ " + error);
            LabSource.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 读取插件源失败", ModBase.LogLevel.Debug);
            LabSource.Text = "读取失败：" + ex.Message;
        }
        finally
        {
            BtnSourceRefresh.IsEnabled = true;
        }
    }

    private async void BtnSourceInstall_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var index = ComboSourceItems.SelectedIndex;
        if (index < 0 || index >= _sourceItems.Count)
        {
            HintService.Hint("请先刷新并选择一个条目。", HintType.Error);
            return;
        }

        var entry = _sourceItems[index];
        if (!_ConfirmThirdPartyPlugin($"将从插件源安装：\n{entry.Name} {entry.Version}\n{entry.Url}"))
            return;

        BtnSourceInstall.IsEnabled = false;
        try
        {
            var (ok, message) = await ModPluginSource.InstallAsync(entry);
            LabSource.Text = message;
            HintService.Hint(message, ok ? HintType.Success : HintType.Error);
            if (ok) _Refresh();
        }
        finally
        {
            BtnSourceInstall.IsEnabled = true;
        }
    }

    private async void BtnSourceUpdate_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_sourceItems.Count == 0)
        {
            await _RefreshSourceAsync();
            if (_sourceItems.Count == 0) return;
        }

        var installed = ModPlugin.LoadAll().Plugins
            .GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Version, StringComparer.OrdinalIgnoreCase);

        var updates = new List<PluginIndexEntry>();
        foreach (var entry in _sourceItems)
            if (installed.TryGetValue(entry.Id, out var current) && _IsNewer(entry.Version, current))
                updates.Add(entry);

        if (updates.Count == 0)
        {
            LabSource.Text = "所有条目均为最新，或未安装。";
            return;
        }

        var list = string.Join("\n", updates.Select(u => $"  {u.Name}：{installed[u.Id]} → {u.Version}"));
        if (!_ConfirmThirdPartyPlugin($"发现 {updates.Count} 个可更新插件：\n\n{list}"))
            return;

        var ok = 0;
        var failed = new List<string>();
        foreach (var entry in updates)
        {
            var (success, message) = await ModPluginSource.InstallAsync(entry);
            if (success) ok++;
            else failed.Add(entry.Name + "：" + message);
        }

        _Refresh();
        var summary = new System.Text.StringBuilder();
        summary.AppendLine($"更新完成：成功 {ok} / {updates.Count}。");
        foreach (var item in failed.Take(5)) summary.AppendLine("  ✗ " + item);
        LabSource.Text = summary.ToString();
    }

    /// <summary>比较版本号：优先按数字段比较，无法解析时退化为字符串比较。</summary>
    private static bool _IsNewer(string candidate, string current)
    {
        static int[] Parse(string v) => v.Split(new[] { '.', '-', '+' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => int.TryParse(new string(p.TakeWhile(char.IsDigit).ToArray()), out var n) ? n : -1)
            .ToArray();

        var a = Parse(candidate);
        var b = Parse(current);
        if (a.Length == 0 || b.Length == 0) return !string.Equals(candidate, current, StringComparison.OrdinalIgnoreCase);

        for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            var left = i < a.Length ? a[i] : 0;
            var right = i < b.Length ? b[i] : 0;
            if (left != right) return left > right;
        }

        return false;
    }

    private async void BtnSourceHealth_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_sourceItems.Count == 0)
        {
            await _RefreshSourceAsync();
            if (_sourceItems.Count == 0) return;
        }

        BtnSourceHealth.IsEnabled = false;
        LabSource.Text = "正在检查源可用性……";
        try
        {
            var builder = new System.Text.StringBuilder();
            var reachable = 0;
            foreach (var entry in _sourceItems)
            {
                var (ok, ms, detail) = await ModPluginSource.ProbeAsync(entry);
                if (ok) reachable++;
                builder.AppendLine($"  {(ok ? "✓" : "✗")} {entry.Name}  {ms} ms  {detail}");
            }

            LabSource.Text = $"共 {_sourceItems.Count} 个条目，可用 {reachable} 个：\n{builder}";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 检查源可用性失败", ModBase.LogLevel.Debug);
            LabSource.Text = "检查失败：" + ex.Message;
        }
        finally
        {
            BtnSourceHealth.IsEnabled = true;
        }
    }

    private void _Install(string path)
    {
        if (!_ConfirmThirdPartyPlugin(Path.GetFileName(path)))
        {
            LabInstall.Text = "已取消导入第三方插件。";
            return;
        }

        var (ok, message) = ModPlugin.Install(path);
        LabInstall.Text = message;
        if (ok)
        {
            HintService.Hint(message, HintType.Success);
            _Refresh();
        }
        else
        {
            HintService.Hint(message, HintType.Error);
        }
    }

    private void Page_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Page_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        var installed = 0;
        var failed = new List<string>();
        foreach (var file in files)
        {
            if (!ModPlugin.IsPluginFile(file))
            {
                failed.Add($"{Path.GetFileName(file)}（扩展名不支持）");
                continue;
            }

            if (!_ConfirmThirdPartyPlugin(Path.GetFileName(file)))
            {
                failed.Add($"{Path.GetFileName(file)}（已取消）");
                continue;
            }

            var (ok, message) = ModPlugin.Install(file);
            if (ok) installed++;
            else failed.Add($"{Path.GetFileName(file)}：{message}");
        }

        _Refresh();
        var summary = new StringBuilder();
        summary.AppendLine($"拖入 {files.Length} 个文件，安装成功 {installed} 个。");
        foreach (var item in failed.Take(5)) summary.AppendLine("  ✗ " + item);
        LabInstall.Text = summary.ToString();
        HintService.Hint(installed > 0 ? $"已安装 {installed} 个插件。" : "没有可安装的插件文件。",
            installed > 0 ? HintType.Success : HintType.Error);
    }

    private void _RefreshIcon()
    {
        try
        {
            var plugin = _Selected();
            var icon = plugin?.ExtractIcon();
            if (icon is null)
            {
                ImgPluginIcon.Source = null;
                ImgPluginIcon.Visibility = Visibility.Collapsed;
                return;
            }

            var image = new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(icon);
            image.DecodePixelWidth = 48;
            image.EndInit();
            image.Freeze();
            ImgPluginIcon.Source = image;
            ImgPluginIcon.Visibility = Visibility.Visible;
        }
        catch (Exception)
        {
            ImgPluginIcon.Visibility = Visibility.Collapsed;
        }
    }

    private void BtnPluginImportFolder_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "选择包含插件文件的文件夹（含子文件夹）" };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var files = Directory.EnumerateFiles(dialog.FolderName, "*", SearchOption.AllDirectories)
                .Where(ModPlugin.IsPluginFile)
                .Where(f => !Path.GetFileName(f).StartsWith('.'))
                .ToList();
            if (files.Count == 0)
            {
                LabInstall.Text = "该文件夹里没有插件文件。";
                return;
            }

            var preview = string.Join("\n", files.Take(5).Select(Path.GetFileName));
            if (files.Count > 5) preview += $"\n……另有 {files.Count - 5} 个文件";
            if (!_ConfirmThirdPartyPlugin($"即将批量导入 {files.Count} 个插件文件（同名文件会被覆盖）：\n{preview}"))
                return;

            var installed = 0;
            var failed = new List<string>();
            foreach (var file in files)
            {
                var (ok, message) = ModPlugin.Install(file);
                if (ok) installed++;
                else failed.Add(Path.GetFileName(file) + "：" + message);
            }

            _Refresh();
            var summary = new System.Text.StringBuilder();
            summary.AppendLine($"批量导入完成：成功 {installed} / {files.Count}。");
            foreach (var item in failed.Take(5)) summary.AppendLine("  ✗ " + item);
            LabInstall.Text = summary.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 批量导入失败", ModBase.LogLevel.Msgbox, userSummary: "批量导入失败");
        }
    }

    private void BtnPluginExport_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_plugins.Count == 0)
        {
            HintService.Hint("当前没有已安装的插件。", HintType.Error);
            return;
        }

        try
        {
            var folder = ModBase.exePath + @"PCL\Backups\PluginExport\";
            Directory.CreateDirectory(folder);
            var output = folder + "plugins-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip";
            var sources = _plugins.Select(p => p.SourceFile).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            using (var archive = System.IO.Compression.ZipFile.Open(output,
                       System.IO.Compression.ZipArchiveMode.Create))
            {
                foreach (var source in sources)
                    if (File.Exists(source))
                        archive.CreateEntryFromFile(source, Path.GetFileName(source));

                var entry = archive.CreateEntry("README.md");
                using var writer = new StreamWriter(entry.Open());
                writer.WriteLine("# PCL+ 插件分享包");
                writer.WriteLine();
                writer.WriteLine($"导出时间：{DateTime.Now:yyyy-MM-dd HH:mm}");
                writer.WriteLine($"包含 {sources.Count} 个插件文件：");
                writer.WriteLine();
                foreach (var source in sources)
                    writer.WriteLine($"- {Path.GetFileName(source)}");
                writer.WriteLine();
                writer.WriteLine("安装方式：把本压缩包内的插件文件解压到 `PCL\\Plugins`，或在「工具 → 插件」页面拖入。");
            }

            LabInstall.Text = $"已导出分享包（{sources.Count} 个文件）：\n{output}";
            if (ModMain.MyMsgBox($"已导出：\n{output}\n\n是否打开所在文件夹？", "导出完成", "打开", "关闭") == 1)
                ModBase.OpenExplorer(folder);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 导出分享包失败", ModBase.LogLevel.Msgbox, userSummary: "导出分享包失败");
        }
    }

    private void BtnIndexBuild_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var (plugins, _) = ModPlugin.LoadAll();
        if (plugins.Count == 0)
        {
            HintService.Hint("插件目录为空，没有可写入索引的内容。", HintType.Error);
            return;
        }

        try
        {
            var folder = ModBase.exePath + @"PCL\Backups\PluginIndex\";
            Directory.CreateDirectory(folder);
            var output = folder + "index-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json";

            var entries = new System.Text.Json.Nodes.JsonArray();
            foreach (var group in plugins.GroupBy(p => p.SourceFile))
            {
                var first = group.First();
                string hash;
                using (var stream = File.OpenRead(group.Key))
                    hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));

                entries.Add(new System.Text.Json.Nodes.JsonObject
                {
                    ["id"] = first.Id,
                    ["name"] = group.Count() > 1 ? Path.GetFileNameWithoutExtension(group.Key) : first.Name,
                    ["version"] = first.Version,
                    ["author"] = first.Author,
                    ["description"] = group.Count() > 1
                        ? $"插件包，包含 {group.Count()} 个插件"
                        : first.Description,
                    ["url"] = Path.GetFileName(group.Key),
                    ["sha256"] = hash
                });
            }

            var index = new System.Text.Json.Nodes.JsonObject
            {
                ["name"] = "PCL+ 插件索引",
                ["generatedAt"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["plugins"] = entries
            };

            File.WriteAllText(output, index.ToJsonString(
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), new System.Text.UTF8Encoding(true));

            LabInstall.Text = $"已生成索引（{entries.Count} 个条目）：\n{output}\n把该文件与插件文件放在一起，即可作为插件源发布。";
            if (ModMain.MyMsgBox($"索引已生成：\n{output}\n\n是否打开所在文件夹？", "生成完成", "打开", "关闭") == 1)
                ModBase.OpenExplorer(folder);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 生成索引失败", ModBase.LogLevel.Msgbox, userSummary: "生成插件索引失败");
        }
    }

    private ModPlugin? _Selected()
    {
        var index = ComboPlugins.SelectedIndex;
        return index >= 0 && index < _plugins.Count ? _plugins[index] : null;
    }
}
