using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Net.Http;
using System.Net.Sockets;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PCL.Core.IO.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PCL.Core.App;
using PCL.Core.Utils.OS;

namespace PCL;

/// <summary>
///     实例工具：实例备份与还原、世界存档备份、截图统计与导出。
///     所有操作均为只读或生成新文件，不会删除、覆盖已有实例与存档。
/// </summary>
public partial class PageToolsInstance
{
    private static string BackupRoot => ModBase.exePath + @"PCL\Backups\";
    private static string ShotExportRoot => ModBase.exePath + @"PCL\Backups\Screenshots\";

    public PageToolsInstance()
    {
        InitializeComponent();
        Loaded += (_, _) => Reload();
        Unloaded += (_, _) =>
        {
            _tailTimer?.Stop();
            _tailTimer = null;
        };
        _InitPerfPreset();
        _InitFileKinds();
    }

    private void Reload()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        LabInstanceDetail.Text = instance is null
            ? "当前未选择游戏实例。"
            : $"当前实例：{instance.Name}\n目录：{instance.PathInstance}";
        _RefreshWorlds();
        _RefreshShots();
        _RefreshCompareList();
        _RenderMotd();
        _suppressThemeWrite = true;
        SliderOpacityQuick.Value = Config.Preference.Theme.WindowOpacity;
        _RefreshConfigList();
        _InitOptionsEditor();
        _RefreshJavaProcesses();
        _ReloadProperties();
        _LoadRules();
        _RefreshRulesText();
        _suppressThemeWrite = false;
    }

    private static string? _InstanceRoot()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先在启动页选择一个游戏实例。", HintType.Error);
            return null;
        }

        if (!Directory.Exists(instance.PathInstance))
        {
            HintService.Hint("实例目录不存在，无法执行该操作。", HintType.Error);
            return null;
        }

        return instance.PathInstance;
    }

    #region 实例备份与还原

    private void BtnBackupInstance_Click(object sender, MouseButtonEventArgs e)
    {
        var root = _InstanceRoot();
        if (root is null) return;
        var instance = ModInstanceList.McMcInstanceSelected!;

        try
        {
            Directory.CreateDirectory(BackupRoot);
            var file = BackupRoot + instance.Name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip";
            ZipFile.CreateFromDirectory(root, file, CompressionLevel.Optimal, false);
            ModBase.Log($"[Instance] 已备份实例到 {file}");
            if (ModMain.MyMsgBox($"实例已备份：\n{file}", "备份完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(BackupRoot);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 备份实例失败", ModBase.LogLevel.Msgbox, userSummary: "备份实例失败（若游戏正在运行，请先关闭游戏再备份）");
        }
    }

    private void BtnRestoreInstance_Click(object sender, MouseButtonEventArgs e)
    {
        Directory.CreateDirectory(BackupRoot);
        var path = PCL.Core.UI.SystemDialogs.SelectFile("实例备份|*.zip", "选择要还原的实例备份");
        if (string.IsNullOrWhiteSpace(path)) return;
        if (!File.Exists(path)) return;

        try
        {
            var instance = ModInstanceList.McMcInstanceSelected;
            var versionsFolder = instance?.PathInstance is not null
                ? Path.GetDirectoryName(instance.PathInstance.TrimEnd('\\'))!
                : ModFolder.mcFolderSelected + @"versions\";
            var name = Path.GetFileNameWithoutExtension(path) + "-restored-" + DateTime.Now.ToString("HHmmss");
            var target = Path.Combine(versionsFolder, name);
            Directory.CreateDirectory(target);
            ZipFile.ExtractToDirectory(path, target, true);

            ModBase.Log($"[Instance] 已将备份还原为 {target}");
            if (ModMain.MyMsgBox(
                    $"备份已解压为新的实例目录：\n{target}\n\n请回到启动页刷新实例列表后再使用。",
                    "还原完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(target);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 还原实例失败", ModBase.LogLevel.Msgbox, userSummary: "还原实例失败");
        }
    }

    private void BtnOpenInstanceFolder_Click(object sender, MouseButtonEventArgs e)
    {
        var root = _InstanceRoot();
        if (root is not null) ModBase.OpenExplorer(root);
    }

    /// <summary>
    ///     打开实例常用子目录；目录不存在时先创建，避免打开失败。
    /// </summary>
    private void BtnOpenCommonFolder_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag }) return;
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var path = tag switch
        {
            "instance" => instance.PathInstance,
            "mods" => instance.PathIndie + @"mods\",
            "config" => instance.PathIndie + @"config\",
            "logs" => instance.PathIndie + @"logs\",
            "resourcepacks" => instance.PathIndie + @"resourcepacks\",
            _ => instance.PathIndie
        };

        try
        {
            Directory.CreateDirectory(path);
            ModBase.OpenExplorer(path);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 打开目录失败", ModBase.LogLevel.Msgbox, userSummary: "打开目录失败");
        }
    }

    private void BtnOpenBackupFolder_Click(object sender, MouseButtonEventArgs e)
    {
        Directory.CreateDirectory(BackupRoot);
        ModBase.OpenExplorer(BackupRoot);
    }

    #endregion

    #region 实例体积分析

    private void BtnAnalyzeSize_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        BtnAnalyzeSize.IsEnabled = false;
        LabSizeResult.Text = "正在分析，请稍候……";

        var root = instance.PathIndie;
        var versionRoot = instance.PathInstance;
        Task.Run(() =>
        {
            try
            {
                var folders = new List<(string Name, long Size)>();
                var files = new List<(string Path, long Size)>();

                if (Directory.Exists(root))
                    foreach (var dir in Directory.GetDirectories(root))
                    {
                        var name = Path.GetFileName(dir);
                        if (name is "versions" or "libraries" or "assets") continue;
                        var size = _GetDirectorySize(new DirectoryInfo(dir), files);
                        if (size > 0) folders.Add((name, size));
                    }

                var isolated = string.Equals(
                    Path.GetFullPath(root).TrimEnd('\\'),
                    Path.GetFullPath(versionRoot).TrimEnd('\\'),
                    StringComparison.OrdinalIgnoreCase);
                if (!isolated && Directory.Exists(versionRoot))
                {
                    var size = _GetDirectorySize(new DirectoryInfo(versionRoot), files);
                    folders.Add((Path.GetFileName(versionRoot.TrimEnd('\\')) + "（版本文件）", size));
                }

                folders.Sort((a, b) => b.Size.CompareTo(a.Size));
                var total = folders.Sum(f => f.Size);
                var top = files.OrderByDescending(f => f.Size).Take(10).ToList();

                var builder = new StringBuilder();
                builder.AppendLine($"以上目录合计：{_FormatSize(total)}");
                builder.AppendLine();
                foreach (var (name, size) in folders.Take(12))
                {
                    var share = total <= 0 ? 0 : (int)Math.Round(size / (double)total * 18);
                    builder.AppendLine($"{new string('█', share)}{new string(' ', 18 - share)}  {_FormatSize(size),9}  {name}");
                }

                builder.AppendLine();
                builder.AppendLine("体积最大的文件：");
                foreach (var (path, size) in top)
                    builder.AppendLine($"  {_FormatSize(size),9}  {Path.GetFileName(path)}  ({Path.GetDirectoryName(path)})");

                ModBase.RunInUi(() => LabSizeResult.Text = builder.ToString());
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 分析实例体积失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabSizeResult.Text = "分析失败，请查看日志。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnAnalyzeSize.IsEnabled = true);
            }
        });
    }

    private static long _GetDirectorySize(DirectoryInfo dir, List<(string Path, long Size)> files)
    {
        long total = 0;
        try
        {
            foreach (var file in dir.EnumerateFiles("*", SearchOption.AllDirectories))
            {
                total += file.Length;
                files.Add((file.FullName, file.Length));
            }
        }
        catch (Exception)
        {
            // 访问受限的目录直接跳过
        }

        return total;
    }

    private void BtnOpenSizeTarget_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        if (!Directory.Exists(instance.PathIndie))
        {
            HintService.Hint("实例目录不存在。", HintType.Error);
            return;
        }

        ModBase.OpenExplorer(instance.PathIndie);
    }

    #endregion

    #region 模组清单

    private void BtnScanMods_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var modsFolder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(modsFolder))
        {
            HintService.Hint("该实例没有 mods 目录。", HintType.Warning);
            return;
        }

        var jars = Directory.GetFiles(modsFolder, "*.jar");
        if (jars.Length == 0)
        {
            HintService.Hint("mods 目录里没有 jar 文件。", HintType.Warning);
            return;
        }

        BtnScanMods.IsEnabled = false;
        LabModResult.Text = "正在读取模组信息……";
        Task.Run(() =>
        {
            var rows = new List<string> { "文件名,ModID,名称,版本,加载器" };
            var loaderCount = new Dictionary<string, int>();
            foreach (var jar in jars)
            {
                var info = _ReadModInfo(jar);
                rows.Add($"{Path.GetFileName(jar)},\"{info.Id}\",\"{info.Name}\",\"{info.Version}\",{info.Loader}");
                loaderCount[info.Loader] = loaderCount.GetValueOrDefault(info.Loader) + 1;
            }

            try
            {
                Directory.CreateDirectory(BackupRoot);
                var csv = BackupRoot + "mods-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv";
                File.WriteAllLines(csv, rows, new UTF8Encoding(true));
                var summary = string.Join("，", loaderCount.Select(kv => $"{kv.Key} {kv.Value} 个"));
                ModBase.RunInUi(() =>
                {
                    LabModResult.Text =
                        $"共 {jars.Length} 个模组（{summary}）。\n清单已导出：{csv}";
                });
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 导出模组清单失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabModResult.Text = $"扫描完成（{jars.Length} 个模组），但导出 CSV 失败，请查看日志。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnScanMods.IsEnabled = true);
            }
        });
    }

    private static (string Id, string Name, string Version, string Loader) _ReadModInfo(string jar)
    {
        try
        {
            using var archive = ZipFile.OpenRead(jar);
            var fabric = archive.GetEntry("fabric.mod.json");
            if (fabric is not null)
                return _ParseFabric(fabric);
            var quilt = archive.GetEntry("quilt.mod.json");
            if (quilt is not null)
                return _ParseQuilt(quilt);
            foreach (var name in new[] { "META-INF/neoforge.mods.toml", "META-INF/mods.toml" })
            {
                var toml = archive.GetEntry(name);
                if (toml is not null)
                    return _ParseToml(toml);
            }

            var legacy = archive.GetEntry("mcmod.info");
            if (legacy is not null)
                return _ParseLegacy(legacy);
        }
        catch (Exception)
        {
            // 损坏或加密的 jar 直接跳过，保留文件名
        }

        return ("", Path.GetFileNameWithoutExtension(jar), "", "未知");
    }

    private static (string, string, string, string) _ParseFabric(ZipArchiveEntry entry)
    {
        using var reader = new StreamReader(entry.Open());
        using var document = JsonDocument.Parse(reader.ReadToEnd());
        var root = document.RootElement;
        var id = root.TryGetProperty("id", out var idElement) ? idElement.GetString() ?? "" : "";
        var version = root.TryGetProperty("version", out var versionElement) ? versionElement.GetString() ?? "" : "";
        var name = root.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? id : id;
        return (id, name, version, "Fabric");
    }

    private static (string, string, string, string) _ParseQuilt(ZipArchiveEntry entry)
    {
        using var reader = new StreamReader(entry.Open());
        using var document = JsonDocument.Parse(reader.ReadToEnd());
        var root = document.RootElement;
        var id = "";
        var version = "";
        if (root.TryGetProperty("quilt_loader", out var loader))
        {
            if (loader.TryGetProperty("id", out var idElement)) id = idElement.GetString() ?? "";
            if (loader.TryGetProperty("version", out var versionElement)) version = versionElement.GetString() ?? "";
        }

        var name = id;
        if (root.TryGetProperty("quilt_loader", out var loader2) &&
            loader2.TryGetProperty("metadata", out var metadata) &&
            metadata.TryGetProperty("name", out var nameElement))
            name = nameElement.GetString() ?? id;
        return (id, name, version, "Quilt");
    }

    private static (string, string, string, string) _ParseToml(ZipArchiveEntry entry)
    {
        using var reader = new StreamReader(entry.Open());
        var text = reader.ReadToEnd();
        var id = Regex.Match(text, "^\\s*modId\\s*=\\s*\"([^\"]+)\"", RegexOptions.Multiline);
        var name = Regex.Match(text, "^\\s*displayName\\s*=\\s*\"([^\"]+)\"", RegexOptions.Multiline);
        var version = Regex.Match(text, "^\\s*version\\s*=\\s*\"([^\"]+)\"", RegexOptions.Multiline);
        var loader = entry.FullName.Contains("neoforge", StringComparison.OrdinalIgnoreCase) ? "NeoForge" : "Forge";
        return (id.Success ? id.Groups[1].Value : "", name.Success ? name.Groups[1].Value : (id.Success ? id.Groups[1].Value : ""),
            version.Success ? version.Groups[1].Value : "", loader);
    }

    private static (string, string, string, string) _ParseLegacy(ZipArchiveEntry entry)
    {
        using var reader = new StreamReader(entry.Open());
        var text = reader.ReadToEnd();
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement.ValueKind == JsonValueKind.Array ? document.RootElement[0] : document.RootElement;
            var id = root.TryGetProperty("modid", out var idElement) ? idElement.GetString() ?? "" : "";
            var name = root.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? id : id;
            var version = root.TryGetProperty("version", out var versionElement) ? versionElement.GetString() ?? "" : "";
            return (id, name, version, "旧版");
        }
        catch (JsonException)
        {
            return ("", Path.GetFileNameWithoutExtension(entry.FullName), "", "旧版");
        }
    }

    private void BtnOpenModsFolder_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            HintService.Hint("该实例没有 mods 目录。", HintType.Warning);
            return;
        }

        ModBase.OpenExplorer(folder);
    }

    #endregion

    #region 性能参数预设

    private static readonly (string Name, string Args, string Description)[] PerfPresets =
    [
        ("均衡（G1，推荐）",
            "-XX:+UseG1GC -XX:MaxGCPauseMillis=50 -XX:+ParallelRefProcEnabled -XX:-UseAdaptiveSizePolicy -XX:-OmitStackTraceInFastThrow -Dlog4j2.formatMsgNoLookups=true",
            "适合大多数整合包。\n· UseG1GC：启用 G1 垃圾回收器，暂停时间可控。\n· MaxGCPauseMillis=50：单次 GC 停顿的目标上限，越小越平滑但更耗 CPU。\n· ParallelRefProcEnabled：并行处理引用，缩短 GC 停顿。\n· OmitStackTraceInFastThrow：抑制重复异常的栈展开，减少卡顿。\n· log4j2.formatMsgNoLookups：缓解 Log4Shell 相关问题。"),
        ("低延迟（ZGC，需 Java 17+）",
            "-XX:+UseZGC -XX:+AlwaysPreTouch -XX:-OmitStackTraceInFastThrow -Dlog4j2.formatMsgNoLookups=true",
            "适合大型整合包、内存 8G 以上、Java 17 及以上。\n· UseZGC：启用 ZGC，停顿通常在毫秒级。\n· AlwaysPreTouch：启动时预触碰堆内存，减少运行期缺页抖动，代价是启动变慢。\n· 注意：Java 16 及以下不支持 ZGC；32 位 Java 不可用。"),
        ("Aikar 模板（大型服务器/重度整合包）",
            "-XX:+UseG1GC -XX:+ParallelRefProcEnabled -XX:MaxGCPauseMillis=200 -XX:+UnlockExperimentalVMOptions -XX:+DisableExplicitGC -XX:+AlwaysPreTouch -XX:G1NewSizePercent=30 -XX:G1MaxNewSizePercent=40 -XX:G1HeapRegionSize=8M -XX:G1ReservePercent=20 -XX:G1HeapWastePercent=5 -XX:G1MixedGCCountTarget=4 -XX:InitiatingHeapOccupancyPercent=15 -XX:G1MixedGCLiveThresholdPercent=90 -XX:G1RSetUpdatingPauseTimePercent=5 -XX:SurvivorRatio=32 -XX:+PerfDisableSharedMem -XX:MaxTenuringThreshold=1",
            "Aikar 的服务器向参数，客户端在重度整合包下同样受益。\n· G1NewSizePercent / G1MaxNewSizePercent：固定新生代占比区间，减少动态调整带来的抖动。\n· InitiatingHeapOccupancyPercent=15：更早触发并发标记，降低 Full GC 概率。\n· DisableExplicitGC：忽略代码里的 System.gc() 调用。\n· PerfDisableSharedMem：关闭 perf 共享内存，避免磁盘 IO 卡顿。"),
        ("仅设置内存，不改参数",
            "",
            "保留实例现有的 JVM 参数，只调整内存上限。适合已经手动调过参数的实例。"),
    ];

    private string[] _presetNames = [];

    private void _InitPerfPreset()
    {
        if (_presetNames.Length > 0) return;
        _presetNames = PerfPresets.Select(p => p.Name).ToArray();
        foreach (var name in _presetNames)
            ComboPerfPreset.Items.Add(new MyComboBoxItem { Content = name });
        ComboPerfScope.Items.Add(new MyComboBoxItem { Content = "当前实例" });
        ComboPerfScope.Items.Add(new MyComboBoxItem { Content = "全局（所有未单独设置的实例）" });
        ComboPerfScope.SelectedIndex = 0;
        ComboPerfPreset.SelectedIndex = 0;
        ComboPerfPreset.SelectionChanged += (_, _) => _RefreshPerfUi();
        SliderPerfRam.Value = 8;
        SliderPerfRam.Change += (_, _) => _RefreshPerfUi();
        _RefreshPerfUi();
    }

    private void _RefreshPerfUi()
    {
        var index = Math.Clamp(ComboPerfPreset.SelectedIndex, 0, PerfPresets.Length - 1);
        LabPerfDesc.Text = PerfPresets[index].Description;
        var ram = Math.Clamp(SliderPerfRam.Value, 1, 32);
        LabPerfRamHint.Text = $"当前上限：{ram} GB（建议 4–8 GB，超大整合包可到 12 GB；不要超过物理内存的一半）";
    }

    private void BtnPerfApply_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var index = Math.Clamp(ComboPerfPreset.SelectedIndex, 0, PerfPresets.Length - 1);
        var preset = PerfPresets[index];
        var ram = Math.Clamp(SliderPerfRam.Value, 1, 32);
        var tick = _RamToTick(ram);

        var isGlobal = ComboPerfScope.SelectedIndex == 1;
        var scopeText = isGlobal ? "全局设置（所有未单独设置的实例）" : $"实例：{instance.Name}";
        var summary = $"作用范围：{scopeText}\n内存上限：{ram} GB\n参数模板：{preset.Name}\n\n修改后需要重新启动游戏才会生效。是否继续？";
        if (ModMain.MyMsgBox(summary, "应用性能参数", "应用", "取消") != 1)
            return;

        try
        {
            if (isGlobal)
            {
                Config.Launch.MemoryAllocationMode = 2;
                Config.Launch.CustomMemorySize = tick;
                if (!string.IsNullOrEmpty(preset.Args))
                    Config.Launch.JvmArgs = preset.Args;
            }
            else
            {
                var path = instance.PathInstance;
                Config.Instance.MemorySolution[path] = 2;
                Config.Instance.CustomMemorySize[path] = tick;
                if (!string.IsNullOrEmpty(preset.Args))
                    Config.Instance.JvmArgs[path] = preset.Args;
            }

            LabPerfInfo.Text = $"已应用「{preset.Name}」到{scopeText}，内存上限 {ram} GB。重新启动游戏后生效。";
            ModBase.Log($"[Instance] 应用性能参数（{(isGlobal ? "全局" : "实例")}）：{preset.Name}，{ram} GB，args={(string.IsNullOrEmpty(preset.Args) ? "(未修改)" : preset.Args)}");
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 应用性能参数失败", ModBase.LogLevel.Msgbox, userSummary: "应用性能参数失败");
        }
    }

    private void BtnPerfReset_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var isGlobal = ComboPerfScope.SelectedIndex == 1;
        var confirmText = isGlobal
            ? "将把全局 JVM 参数与内存设置恢复为默认值（G1 参数、自动分配内存）。是否继续？"
            : "将清空该实例的独立 JVM 参数与内存设置，改为跟随全局配置。是否继续？";
        if (ModMain.MyMsgBox(confirmText, "还原性能参数", "还原", "取消") != 1)
            return;

        try
        {
            if (isGlobal)
            {
                Config.Launch.JvmArgs =
                    "-XX:+UseG1GC -XX:-UseAdaptiveSizePolicy -XX:-OmitStackTraceInFastThrow -Djdk.lang.Process.allowAmbiguousCommands=true -Dfml.ignoreInvalidMinecraftCertificates=True -Dfml.ignorePatchDiscrepancies=True -Dlog4j2.formatMsgNoLookups=true";
                Config.Launch.MemoryAllocationMode = 0;
                LabPerfInfo.Text = "全局性能参数已恢复为默认值。";
                ModBase.Log("[Instance] 全局性能参数已恢复默认");
            }
            else
            {
                var path = instance.PathInstance;
                Config.Instance.JvmArgs[path] = "";
                Config.Instance.MemorySolution[path] = 0;
                LabPerfInfo.Text = "已还原为跟随全局配置。";
                ModBase.Log("[Instance] 性能参数已还原为跟随全局");
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 还原性能参数失败", ModBase.LogLevel.Msgbox, userSummary: "还原性能参数失败");
        }
    }

    /// <summary>
    ///     把以 GB 为单位的内存值换算为启动器的滑块刻度。
    /// </summary>
    private static int _RamToTick(int gb)
    {
        return gb switch
        {
            <= 1 => 7,
            <= 8 => 12 + (int)Math.Round((gb - 1.5) / 0.5),
            <= 16 => 25 + (gb - 8),
            _ => 33 + (gb - 16) / 2
        };
    }

    #endregion

    #region 自检

    private void BtnCheckMods_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            LabSelfCheck.Text = "该实例没有 mods 目录。";
            return;
        }

        BtnCheckMods.IsEnabled = false;
        LabSelfCheck.Text = "正在检查模组冲突……";
        Task.Run(() =>
        {
            try
            {
                var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                var unreadable = 0;
                foreach (var jar in Directory.GetFiles(folder, "*.jar"))
                {
                    var info = _ReadModInfo(jar);
                    if (string.IsNullOrWhiteSpace(info.Id))
                    {
                        unreadable++;
                        continue;
                    }

                    if (!groups.TryGetValue(info.Id, out var list))
                        groups[info.Id] = list = [];
                    list.Add(Path.GetFileName(jar));
                }

                var duplicates = groups.Where(kv => kv.Value.Count > 1).ToList();
                var builder = new StringBuilder();
                builder.AppendLine($"共 {Directory.GetFiles(folder, "*.jar").Length} 个 jar，识别到 {groups.Count} 个 ModID。");
                if (duplicates.Count == 0)
                {
                    builder.AppendLine("未发现重复 ModID。");
                }
                else
                {
                    builder.AppendLine($"发现 {duplicates.Count} 组重复 ModID（多版本共存是启动崩溃的常见原因）：");
                    foreach (var (id, files) in duplicates.Take(12))
                    {
                        builder.AppendLine($"  {id}：");
                        foreach (var file in files) builder.AppendLine($"    · {file}");
                    }
                }

                if (unreadable > 0)
                    builder.AppendLine($"另有 {unreadable} 个 jar 无法读取元数据（可能是库文件或非模组 jar）。");

                ModBase.RunInUi(() => LabSelfCheck.Text = builder.ToString());
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 检查模组冲突失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabSelfCheck.Text = "检查失败，请查看日志。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnCheckMods.IsEnabled = true);
            }
        });
    }

    private void BtnCheckPacks_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"resourcepacks\";
        if (!Directory.Exists(folder))
        {
            LabSelfCheck.Text = "该实例没有 resourcepacks 目录。";
            return;
        }

        BtnCheckPacks.IsEnabled = false;
        LabSelfCheck.Text = "正在检查资源包……";
        Task.Run(() =>
        {
            try
            {
                var builder = new StringBuilder();
                var count = 0;
                var missing = 0;

                foreach (var dir in Directory.GetDirectories(folder))
                {
                    count++;
                    var meta = Path.Combine(dir, "pack.mcmeta");
                    if (!File.Exists(meta))
                    {
                        missing++;
                        builder.AppendLine($"  · {Path.GetFileName(dir)}：缺少 pack.mcmeta（文件夹形式）");
                        continue;
                    }

                    builder.AppendLine($"  · {Path.GetFileName(dir)}：{_DescribePackMeta(File.ReadAllText(meta))}");
                }

                foreach (var zip in Directory.GetFiles(folder, "*.zip"))
                {
                    count++;
                    try
                    {
                        using var archive = ZipFile.OpenRead(zip);
                        var entry = archive.GetEntry("pack.mcmeta");
                        if (entry is null)
                        {
                            missing++;
                            builder.AppendLine($"  · {Path.GetFileName(zip)}：缺少 pack.mcmeta");
                            continue;
                        }

                        using var reader = new StreamReader(entry.Open());
                        builder.AppendLine($"  · {Path.GetFileName(zip)}：{_DescribePackMeta(reader.ReadToEnd())}");
                    }
                    catch (Exception)
                    {
                        builder.AppendLine($"  · {Path.GetFileName(zip)}：无法读取（文件损坏或被占用）");
                    }
                }

                var header = new StringBuilder();
                header.AppendLine($"共 {count} 个资源包，{missing} 个缺少 pack.mcmeta。");
                header.AppendLine("（pack_format 需与游戏版本匹配，不匹配时游戏会提示该资源包不兼容）");
                ModBase.RunInUi(() => LabSelfCheck.Text = header + builder.ToString());
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 检查资源包失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabSelfCheck.Text = "检查失败，请查看日志。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnCheckPacks.IsEnabled = true);
            }
        });
    }

    private static string _DescribePackMeta(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.TryGetProperty("pack", out var pack) &&
                pack.TryGetProperty("pack_format", out var format))
                return $"pack_format = {format.GetInt32()}";
            return "pack.mcmeta 缺少 pack_format 字段";
        }
        catch (JsonException)
        {
            return "pack.mcmeta 格式无法解析";
        }
    }

    private void BtnCheckLog_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"logs\";
        if (!Directory.Exists(folder))
        {
            LabSelfCheck.Text = "该实例没有 logs 目录。";
            return;
        }

        BtnCheckLog.IsEnabled = false;
        LabSelfCheck.Text = "正在读取日志……";
        Task.Run(() =>
        {
            try
            {
                var file = Path.Combine(folder, "latest.log");
                if (!File.Exists(file))
                {
                    var newest = new DirectoryInfo(folder).GetFiles("*.log").OrderByDescending(f => f.LastWriteTime)
                        .FirstOrDefault();
                    if (newest is null)
                    {
                        ModBase.RunInUi(() => LabSelfCheck.Text = "没有找到日志文件。");
                        return;
                    }

                    file = newest.FullName;
                }

                var total = 0;
                var error = 0;
                var warn = 0;
                var errorLines = new List<string>();
                var keywords = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Missing"] = 0, ["Duplicate"] = 0, ["Incompatible"] = 0, ["Failed"] = 0, ["Exception"] = 0
                };
                var levelRegex = new Regex(@"\[(?:[^\]]*/)?(ERROR|WARN|FATAL|INFO)\]", RegexOptions.Compiled);

                foreach (var line in File.ReadLines(file))
                {
                    total++;
                    var match = levelRegex.Match(line);
                    if (match.Success)
                    {
                        var level = match.Groups[1].Value;
                        if (level is "ERROR" or "FATAL")
                        {
                            error++;
                            if (errorLines.Count < 60) errorLines.Add(line);
                        }
                        else if (level == "WARN") warn++;
                    }

                    foreach (var key in keywords.Keys.ToList())
                        if (line.Contains(key, StringComparison.OrdinalIgnoreCase))
                            keywords[key]++;
                }

                var builder = new StringBuilder();
                builder.AppendLine($"日志：{Path.GetFileName(file)}，共 {total} 行，ERROR {error} 条，WARN {warn} 条。");
                if (errorLines.Count > 0)
                {
                    builder.AppendLine();
                    builder.AppendLine("错误摘要（去重后前 8 条）：");
                    foreach (var line in errorLines.Distinct().Take(8))
                    {
                        var message = line.Length > 140 ? line[..140] + "…" : line;
                        builder.AppendLine("  " + message);
                    }
                }

                var hits = keywords.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ToList();
                if (hits.Count > 0)
                    builder.AppendLine("\n关键词命中：" +
                                       string.Join("，", hits.Select(kv => $"{kv.Key} {kv.Value} 次")));

                ModBase.RunInUi(() => LabSelfCheck.Text = builder.ToString());
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 读取日志失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabSelfCheck.Text = "读取日志失败，请查看日志文件本身。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnCheckLog.IsEnabled = true);
            }
        });
    }

    #endregion

    #region 依赖检查

    private static readonly HashSet<string> BuiltinModIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "minecraft", "java", "fabricloader", "fabric", "quilt_loader", "quilt_base", "forge", "neoforge"
    };

    private void BtnCheckDeps_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            LabSelfCheck.Text = "该实例没有 mods 目录。";
            return;
        }

        BtnCheckDeps.IsEnabled = false;
        LabSelfCheck.Text = "正在检查依赖……";
        Task.Run(() =>
        {
            try
            {
                var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var missing = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                var jars = Directory.GetFiles(folder, "*.jar");

                foreach (var jar in jars)
                {
                    var info = _ReadModInfo(jar);
                    if (!string.IsNullOrWhiteSpace(info.Id)) installed.Add(info.Id);
                }

                foreach (var jar in jars)
                {
                    var info = _ReadModInfo(jar);
                    if (string.IsNullOrWhiteSpace(info.Id)) continue;
                    foreach (var dependency in _ReadModDependencies(jar))
                    {
                        if (BuiltinModIds.Contains(dependency) || installed.Contains(dependency)) continue;
                        if (!missing.TryGetValue(dependency, out var owners))
                            missing[dependency] = owners = [];
                        if (!owners.Contains(info.Id)) owners.Add(info.Id);
                    }
                }

                var builder = new StringBuilder();
                builder.AppendLine($"已安装 {installed.Count} 个模组，检查了 {jars.Length} 个 jar。");
                if (missing.Count == 0)
                {
                    builder.AppendLine("未发现缺失的前置模组。");
                }
                else
                {
                    builder.AppendLine($"发现 {missing.Count} 个疑似缺失的前置：");
                    foreach (var (dependency, owners) in missing.Take(15))
                        builder.AppendLine($"  · {dependency}  被 {string.Join("、", owners.Take(3))} 依赖");
                    builder.AppendLine("（仅依据元数据判断，个别模组的前置可能已内置或由其他方式提供）");
                }

                ModBase.RunInUi(() => LabSelfCheck.Text = builder.ToString());
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 检查依赖失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabSelfCheck.Text = "检查失败，请查看日志。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnCheckDeps.IsEnabled = true);
            }
        });
    }

    /// <summary>
    ///     读取模组声明的必需前置 ID（Fabric / Quilt / Forge / NeoForge）。
    /// </summary>
    private static List<string> _ReadModDependencies(string jar)
    {
        var result = new List<string>();
        try
        {
            using var archive = ZipFile.OpenRead(jar);
            var fabric = archive.GetEntry("fabric.mod.json");
            var quilt = archive.GetEntry("quilt.mod.json");
            ZipArchiveEntry? toml = null;
            foreach (var name in new[] { "META-INF/neoforge.mods.toml", "META-INF/mods.toml" })
            {
                toml = archive.GetEntry(name);
                if (toml is not null) break;
            }

            if (fabric is not null)
            {
                using var reader = new StreamReader(fabric.Open());
                using var document = JsonDocument.Parse(reader.ReadToEnd());
                if (document.RootElement.TryGetProperty("depends", out var depends) &&
                    depends.ValueKind == JsonValueKind.Object)
                    foreach (var property in depends.EnumerateObject())
                        result.Add(property.Name);
            }
            else if (quilt is not null)
            {
                using var reader = new StreamReader(quilt.Open());
                using var document = JsonDocument.Parse(reader.ReadToEnd());
                if (document.RootElement.TryGetProperty("quilt_loader", out var loader) &&
                    loader.TryGetProperty("depends", out var depends) &&
                    depends.ValueKind == JsonValueKind.Array)
                    foreach (var item in depends.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String) result.Add(item.GetString() ?? "");
                        else if (item.ValueKind == JsonValueKind.Object &&
                                 item.TryGetProperty("id", out var id)) result.Add(id.GetString() ?? "");
                    }
            }
            else if (toml is not null)
            {
                using var reader = new StreamReader(toml.Open());
                var text = reader.ReadToEnd();
                foreach (Match block in Regex.Matches(text, @"\[\[dependencies[^\]]*\]\]([\s\S]*?)(?=\[\[|\z)"))
                {
                    var body = block.Groups[1].Value;
                    var idMatch = Regex.Match(body, "modId\\s*=\\s*\"([^\"]+)\"");
                    if (!idMatch.Success) continue;
                    var mandatory = Regex.Match(body, "mandatory\\s*=\\s*true", RegexOptions.IgnoreCase);
                    if (mandatory.Success || !body.Contains("mandatory", StringComparison.OrdinalIgnoreCase))
                        result.Add(idMatch.Groups[1].Value);
                }
            }
        }
        catch (Exception)
        {
            // 解析失败时视为无依赖声明
        }

        return result.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    #endregion

    #region 崩溃报告

    private void BtnReadCrash_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"crash-reports\";
        if (!Directory.Exists(folder))
        {
            LabCrashReport.Text = "该实例没有 crash-reports 目录。";
            return;
        }

        var newest = new DirectoryInfo(folder).GetFiles("*.txt").OrderByDescending(f => f.LastWriteTime)
            .FirstOrDefault();
        if (newest is null)
        {
            LabCrashReport.Text = "crash-reports 目录里没有报告。";
            return;
        }

        BtnReadCrash.IsEnabled = false;
        LabCrashReport.Text = "正在读取……";
        Task.Run(() =>
        {
            try
            {
                var builder = new StringBuilder();
                builder.AppendLine($"文件：{newest.Name}（{_FormatSize(newest.Length)}，{newest.LastWriteTime:yyyy-MM-dd HH:mm}）");

                var lines = File.ReadLines(newest.FullName).Take(4000).ToList();
                var description = _FindAfter(lines, "Description:");
                var version = _FindAfter(lines, "Minecraft Version:");
                if (!string.IsNullOrWhiteSpace(description)) builder.AppendLine($"描述：{description}");
                if (!string.IsNullOrWhiteSpace(version)) builder.AppendLine($"游戏版本：{version}");

                var exception = lines.FirstOrDefault(line =>
                    line.Contains("Exception", StringComparison.Ordinal) ||
                    line.Contains("Error", StringComparison.Ordinal));
                if (exception is not null)
                    builder.AppendLine($"首个异常：{(exception.Length > 160 ? exception[..160] + "…" : exception)}");

                var modSection = lines.SkipWhile(line => !line.TrimEnd().Equals("Mods:", StringComparison.Ordinal))
                    .Skip(1).TakeWhile(line => line.StartsWith('\t') || line.StartsWith("    "))
                    .Where(line => line.Trim().Length > 0).Take(8).ToList();
                if (modSection.Count > 0)
                {
                    builder.AppendLine();
                    builder.AppendLine("报告中列出的模组（前 8 项）：");
                    foreach (var line in modSection) builder.AppendLine("  " + line.Trim());
                }

                var diagnosis = _DiagnoseCrash(string.Join("\n", lines));
                if (diagnosis.Count > 0)
                {
                    builder.AppendLine();
                    builder.AppendLine("可能的成因：");
                    foreach (var item in diagnosis) builder.AppendLine("  · " + item);
                }

                ModBase.RunInUi(() => LabCrashReport.Text = builder.ToString());
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 读取崩溃报告失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabCrashReport.Text = "读取失败，请直接打开报告文件查看。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnReadCrash.IsEnabled = true);
            }
        });
    }

    private static string? _FindAfter(List<string> lines, string prefix)
    {
        var index = lines.FindIndex(line => line.TrimStart().StartsWith(prefix, StringComparison.Ordinal));
        if (index < 0) return null;
        var inline = lines[index].TrimStart()[prefix.Length..].Trim();
        if (inline.Length > 0) return inline;
        return index + 1 < lines.Count ? lines[index + 1].Trim() : null;
    }

    private void BtnOpenCrashFolder_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"crash-reports\";
        if (!Directory.Exists(folder))
        {
            HintService.Hint("该实例没有 crash-reports 目录。", HintType.Warning);
            return;
        }

        ModBase.OpenExplorer(folder);
    }

    #endregion

    #region 实例克隆

    private void BtnCloneInstance_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var source = instance.PathInstance;
        if (!Directory.Exists(source))
        {
            HintService.Hint("实例目录不存在。", HintType.Error);
            return;
        }

        var parent = Directory.GetParent(source.TrimEnd('\\'))?.FullName;
        if (parent is null)
        {
            HintService.Hint("无法确定实例的上级目录。", HintType.Error);
            return;
        }

        var oldName = instance.Name;
        var newName = oldName + "-clone-" + DateTime.Now.ToString("MMdd-HHmmss");
        var target = Path.Combine(parent, newName);
        var includeSaves = CheckCloneSaves.Checked == true;

        BtnCloneInstance.IsEnabled = false;
        LabCloneInfo.Text = "正在复制，请稍候……";
        Task.Run(() =>
        {
            try
            {
                if (Directory.Exists(target))
                {
                    ModBase.RunInUi(() => LabCloneInfo.Text = "目标目录已存在，请稍后重试。");
                    return;
                }

                _CopyInstance(source, target, includeSaves);

                // 修正 jar / json 文件名与 json 内的 id，使其成为可用的新实例
                // 注意：目录名与文件名不一定一致（用户手动改过名、或从别处拷来的实例），这里按实际情况解析
                var json = Path.Combine(target, oldName + ".json");
                if (!File.Exists(json))
                {
                    // 目录里只有一个 json 时才敢猜（多份时无法判断哪份属于该实例）
                    var candidates = Directory.GetFiles(target, "*.json");
                    if (candidates.Length == 1) json = candidates[0];
                }

                var jsonName = Path.GetFileNameWithoutExtension(json);
                if (File.Exists(json))
                {
                    // 用 JSON 树改写 id，避免依赖原文的空白与引号格式
                    var node = JsonNode.Parse(File.ReadAllText(json));
                    if (node is JsonObject obj) obj["id"] = newName;
                    File.WriteAllText(json,
                        node?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? "{}");

                    // jar 名应与 json 同名；找不到时退化为目录下唯一的 jar
                    var sourceJar = Path.Combine(target, jsonName + ".jar");
                    if (!File.Exists(sourceJar))
                    {
                        var jars = Directory.GetFiles(target, "*.jar");
                        if (jars.Length == 1) sourceJar = jars[0];
                    }

                    var targetJson = Path.Combine(target, newName + ".json");
                    if (!string.Equals(json, targetJson, StringComparison.OrdinalIgnoreCase))
                        File.Move(json, targetJson, true);

                    if (File.Exists(sourceJar))
                        File.Move(sourceJar, Path.Combine(target, newName + ".jar"), true);
                }

                ModBase.Log($"[Instance] 已克隆实例 {oldName} -> {newName}");
                ModBase.RunInUi(() =>
                {
                    LabCloneInfo.Text = $"已创建副本：{target}\n回到启动页刷新实例列表后即可选中。";
                    if (ModMain.MyMsgBox($"实例已克隆：\n{target}", "克隆完成", "打开文件夹", "关闭") == 1)
                        ModBase.OpenExplorer(target);
                });
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 克隆实例失败", ModBase.LogLevel.Msgbox, userSummary: "克隆实例失败");
                ModBase.RunInUi(() => LabCloneInfo.Text = "克隆失败，请查看日志。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnCloneInstance.IsEnabled = true);
            }
        });
    }

    private static void _CopyInstance(string source, string target, bool includeSaves)
    {
        Directory.CreateDirectory(target);
        foreach (var dir in Directory.GetDirectories(source))
        {
            var name = Path.GetFileName(dir);
            if (name is "logs" or "crash-reports" or "debug") continue;
            if (!includeSaves && name == "saves") continue;
            _CopyDirectory(dir, Path.Combine(target, name));
        }

        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
    }

    private static void _CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
        foreach (var dir in Directory.GetDirectories(source))
        {
            // 跳过符号链接/联接点，避免指向父目录时无限递归
            var attributes = File.GetAttributes(dir);
            if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
            _CopyDirectory(dir, Path.Combine(target, Path.GetFileName(dir)));
        }
    }

    #endregion

    #region 模组更新检查（Modrinth）

    private async void BtnCheckUpdates_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            LabSelfCheck.Text = "该实例没有 mods 目录。";
            return;
        }

        var jars = Directory.GetFiles(folder, "*.jar");
        if (jars.Length == 0)
        {
            LabSelfCheck.Text = "mods 目录里没有 jar 文件。";
            return;
        }

        BtnCheckUpdates.IsEnabled = false;
        LabSelfCheck.Text = $"正在向 Modrinth 查询 {jars.Length} 个模组，请稍候（需要网络）……";
        try
        {
            var report = await _QueryModrinthAsync(jars, instance);
            LabSelfCheck.Text = report;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 查询模组更新失败", ModBase.LogLevel.Debug);
            LabSelfCheck.Text = "查询失败：无法连接 Modrinth。请检查网络或代理设置后重试。\n" +
                                $"（{ex.GetType().Name}：{ex.Message}）";
        }
        finally
        {
            BtnCheckUpdates.IsEnabled = true;
        }
    }

    /// <summary>
    ///     通过本地文件的 SHA1 反查 Modrinth 上的项目，再查询与当前版本匹配的最新版本。
    /// </summary>
    private static async Task<string> _QueryModrinthAsync(string[] jars, McInstance instance)
    {
        const string userAgent = "PCL-Plus/1.3.2 (mod-update-check)";
        var gameVersion = instance.Info.vanilla.ToString();
        var loader = _DetectLoader(jars);
        var report = new StringBuilder();
        report.AppendLine($"游戏版本 {gameVersion}，加载器 {loader}，共 {jars.Length} 个 mod。");

        var installed = new List<(string File, string ProjectId, string Version, string VersionId)>();
        var unknown = 0;
        var errors = 0;
        using var gate = new SemaphoreSlim(4);

        var tasks = jars.Select(async jar =>
        {
            await gate.WaitAsync();
            try
            {
                string sha1;
                await using (var stream = File.OpenRead(jar))
                    sha1 = Convert.ToHexString(SHA1.HashData(stream)).ToLowerInvariant();

                using var response = await HttpRequest
                    .Create($"https://api.modrinth.com/v2/version_file/{sha1}?algorithm=sha1")
                    .WithHeader("User-Agent", userAgent)
                    .SendAsync();
                if (!response.IsSuccessStatusCode)
                {
                    Interlocked.Increment(ref unknown);
                    return;
                }

                var json = await response.AsJsonAsync<JsonObject>();
                if (json is null)
                {
                    Interlocked.Increment(ref unknown);
                    return;
                }

                var projectId = json["project_id"]?.ToString() ?? "";
                var versionNumber = json["version_number"]?.ToString() ?? "";
                var versionId = json["id"]?.ToString() ?? "";
                if (string.IsNullOrEmpty(projectId)) return;
                lock (installed) installed.Add((Path.GetFileName(jar), projectId, versionNumber, versionId));
            }
            catch (Exception)
            {
                Interlocked.Increment(ref errors);
            }
            finally
            {
                gate.Release();
            }
        });
        await Task.WhenAll(tasks);

        report.AppendLine($"识别到 {installed.Count} 个可在 Modrinth 查到的模组，另有 {unknown} 个未收录，{errors} 个查询失败。");

        var projects = installed.GroupBy(i => i.ProjectId).Select(g => g.First()).Take(60).ToList();
        var titles = new Dictionary<string, string>();
        try
        {
            var ids = Uri.EscapeDataString("[" + string.Join(",", projects.Select(p => $"\"{p.ProjectId}\"")) + "]");
            using var response = await HttpRequest
                .Create($"https://api.modrinth.com/v2/projects?ids={ids}")
                .WithHeader("User-Agent", userAgent)
                .SendAsync();
            var array = await response.AsJsonAsync<JsonArray>();
            if (array is not null)
                foreach (var node in array)
                {
                    var id = node?["id"]?.ToString();
                    var title = node?["title"]?.ToString();
                    if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(title)) titles[id] = title;
                }
        }
        catch (Exception)
        {
            // 标题获取失败时退回使用项目 ID
        }

        var updatable = new List<string>();
        var latest = new List<string>();
        var queryFailed = 0;
        foreach (var project in projects)
        {
            try
            {
                var gv = Uri.EscapeDataString($"[\"{gameVersion}\"]");
                var ld = Uri.EscapeDataString($"[\"{loader}\"]");
                using var response = await HttpRequest
                    .Create($"https://api.modrinth.com/v2/project/{project.ProjectId}/version?game_versions={gv}&loaders={ld}")
                    .WithHeader("User-Agent", userAgent)
                    .SendAsync();
                if (!response.IsSuccessStatusCode)
                {
                    queryFailed++;
                    continue;
                }

                var array = await response.AsJsonAsync<JsonArray>();
                if (array is null || array.Count == 0)
                {
                    queryFailed++;
                    continue;
                }

                var newest = array
                    .OrderByDescending(n => n?["date_published"]?.ToString() ?? "", StringComparer.Ordinal)
                    .First();
                var newestVersion = newest?["version_number"]?.ToString() ?? "";
                var name = titles.GetValueOrDefault(project.ProjectId, project.ProjectId);
                if (string.Equals(newestVersion, project.Version, StringComparison.OrdinalIgnoreCase))
                    latest.Add($"{name}：{project.Version}");
                else
                    updatable.Add($"{name}：{project.Version} → {newestVersion}");
            }
            catch (Exception)
            {
                queryFailed++;
            }
        }

        report.AppendLine();
        if (updatable.Count == 0)
        {
            report.AppendLine("没有发现可更新的模组。");
        }
        else
        {
            report.AppendLine($"可更新 {updatable.Count} 个：");
            foreach (var line in updatable.Take(20)) report.AppendLine("  · " + line);
        }

        if (latest.Count > 0)
            report.AppendLine($"已是最新：{latest.Count} 个");

        if (queryFailed > 0)
            report.AppendLine($"另有 {queryFailed} 个项目未能查询到与当前版本匹配的版本（可能尚未适配 {gameVersion}）。");

        return report.ToString();
    }

    private static string _DetectLoader(string[] jars)
    {
        var fabric = false;
        var neoforge = false;
        var forge = false;
        foreach (var jar in jars.Take(40))
        {
            try
            {
                using var archive = ZipFile.OpenRead(jar);
                if (archive.GetEntry("fabric.mod.json") is not null) fabric = true;
                else if (archive.GetEntry("quilt.mod.json") is not null) return "quilt";
                if (archive.GetEntry("META-INF/neoforge.mods.toml") is not null) neoforge = true;
                else if (archive.GetEntry("META-INF/mods.toml") is not null) forge = true;
            }
            catch (Exception)
            {
                // 忽略无法读取的 jar
            }
        }

        if (fabric) return "fabric";
        if (neoforge) return "neoforge";
        if (forge) return "forge";
        return "fabric";
    }

    #endregion

    #region 资源包格式修正

    // 资源包格式表（依据 Minecraft Wiki 的 Resource pack format history）：
    // 1.21.9 起改为「主版本.次版本」记法，并改用 min_format / max_format 字段。
    private static readonly (string Version, int Major, int Minor)[] PackFormatTable =
    [
        ("26.3", 97, 1), ("26.2", 88, 0), ("26.1", 84, 0),
        ("1.21.11", 75, 0), ("1.21.9", 69, 0),
        ("1.21.7", 64, 0), ("1.21.6", 63, 0), ("1.21.5", 55, 0), ("1.21.4", 46, 0),
        ("1.21.2", 42, 0), ("1.21", 34, 0), ("1.20.5", 32, 0), ("1.20.3", 22, 0),
        ("1.20.2", 18, 0), ("1.20", 15, 0), ("1.19.4", 13, 0), ("1.19.3", 12, 0),
        ("1.19", 9, 0), ("1.18", 8, 0), ("1.17", 7, 0), ("1.16.2", 6, 0),
        ("1.15", 5, 0), ("1.13", 4, 0), ("1.11", 3, 0), ("1.9", 2, 0), ("1.6.1", 1, 0)
    ];

    private const int NewStyleThreshold = 65; // 1.21.9 = 69，旧体系止于 64

    private void BtnFixPackFormat_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"resourcepacks\";
        if (!Directory.Exists(folder))
        {
            LabSelfCheck.Text = "该实例没有 resourcepacks 目录。";
            return;
        }

        var (major, minor) = _GetPackFormat(instance.Info.vanilla);
        var newStyle = major >= NewStyleThreshold;
        var gameVersion = instance.Info.vanilla.ToString();
        var targetText = newStyle ? $"{major}.{minor}" : major.ToString();

        var pending = new List<(string Path, bool IsZip, string Current)>();
        foreach (var dir in Directory.GetDirectories(folder))
        {
            var meta = Path.Combine(dir, "pack.mcmeta");
            if (!File.Exists(meta)) continue;
            var current = _ReadPackFormat(File.ReadAllText(meta));
            if (current != targetText) pending.Add((meta, false, current));
        }

        foreach (var zip in Directory.GetFiles(folder, "*.zip"))
            try
            {
                using var archive = ZipFile.OpenRead(zip);
                var entry = archive.GetEntry("pack.mcmeta");
                if (entry is null) continue;
                using var reader = new StreamReader(entry.Open());
                var current = _ReadPackFormat(reader.ReadToEnd());
                if (current != targetText) pending.Add((zip, true, current));
            }
            catch (Exception)
            {
                // 忽略损坏的 zip
            }

        if (pending.Count == 0)
        {
            LabSelfCheck.Text = $"所有资源包的格式均已是 {targetText}（依据游戏版本 {gameVersion}），无需修改。";
            return;
        }

        var list = string.Join("\n", pending.Take(10).Select(p =>
            $"  {Path.GetFileName(Path.GetDirectoryName(p.Path) ?? p.Path)}：{p.Current} → {targetText}"));
        var fieldNote = newStyle
            ? $"将写入 min_format = [{major}, {minor}]、max_format = {major}（游戏 {gameVersion} 使用新版字段，不再使用 pack_format）"
            : $"将写入 pack_format = {major}（游戏 {gameVersion} 使用旧版字段）";
        if (Version.TryParse("26.3", out var knownLatest) && instance.Info.vanilla > knownLatest)
            fieldNote += "\n\n注意：" + gameVersion +
                         " 高于当前已知的格式表（止于 26.3），这里按 26.3 的格式写入，可能仍被游戏判定为不兼容，请进游戏确认。";
        if (ModMain.MyMsgBox(
                $"将修改以下 {pending.Count} 个资源包：\n\n{list}\n\n{fieldNote}\n\n此操作会改动资源包文件，建议先备份。是否继续？",
                "修正资源包格式", "继续修改", "取消") != 1)
            return;

        var ok = 0;
        var fail = 0;
        foreach (var (path, isZip, _) in pending)
            try
            {
                _WritePackFormat(path, isZip, major, minor, newStyle);
                ok++;
            }
            catch (Exception ex)
            {
                fail++;
                ModBase.Log(ex, $"[Instance] 修改资源包格式失败：{path}", ModBase.LogLevel.Debug);
            }

        LabSelfCheck.Text = $"已修改 {ok} 个资源包{(fail > 0 ? $"，{fail} 个失败（详见日志）" : "")}。目标格式 {targetText}。";
    }

    private static (int Major, int Minor) _GetPackFormat(Version gameVersion)
    {
        foreach (var (version, major, minor) in PackFormatTable)
            if (Version.TryParse(version, out var parsed) && gameVersion >= parsed)
                return (major, minor);
        return (1, 0);
    }

    /// <summary>
    ///     读取资源包当前的格式描述：新版返回 "主.次"，旧版返回主版本号，"未知" 表示无法解析。
    /// </summary>
    private static string _ReadPackFormat(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            if (!document.RootElement.TryGetProperty("pack", out var pack)) return "未知";
            if (pack.TryGetProperty("min_format", out var minFormat))
                return _DescribeFormatValue(minFormat);
            if (pack.TryGetProperty("pack_format", out var packFormat) && packFormat.TryGetInt32(out var legacy))
                return legacy.ToString();
            return "未知";
        }
        catch (JsonException)
        {
            return "未知";
        }
    }

    private static string _DescribeFormatValue(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array && element.GetArrayLength() >= 2)
            return $"{element[0]}.{element[1]}";
        return element.ValueKind == JsonValueKind.Number ? element.GetInt32().ToString() : element.ToString();
    }

    /// <summary>
    ///     按目标格式改写 pack.mcmeta，保留 description 与 overlays 等其余字段。
    /// </summary>
    private static void _WritePackFormat(string path, bool isZip, int major, int minor, bool newStyle)
    {
        if (!isZip)
        {
            var node = JsonNode.Parse(File.ReadAllText(path))!;
            _ApplyFormat(node, major, minor, newStyle);
            File.WriteAllText(path, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return;
        }

        using var archive = ZipFile.Open(path, ZipArchiveMode.Update);
        var entry = archive.GetEntry("pack.mcmeta") ?? throw new InvalidDataException("缺少 pack.mcmeta");
        JsonNode? meta;
        using (var reader = new StreamReader(entry.Open()))
            meta = JsonNode.Parse(reader.ReadToEnd());
        _ApplyFormat(meta!, major, minor, newStyle);

        entry.Delete();
        var newEntry = archive.CreateEntry("pack.mcmeta");
        using var writer = new StreamWriter(newEntry.Open());
        writer.Write(meta!.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void _ApplyFormat(JsonNode root, int major, int minor, bool newStyle)
    {
        if (root["pack"] is not JsonObject pack) throw new InvalidDataException("pack.mcmeta 结构无效");
        if (newStyle)
        {
            // 1.21.9+ 只读 min_format / max_format；保留原有 pack_format 以便老版本仍能识别
            pack["min_format"] = new JsonArray(major, minor);
            pack["max_format"] = major;
            if (!pack.ContainsKey("pack_format")) pack["pack_format"] = major;
        }
        else
        {
            pack["pack_format"] = major;
            pack.Remove("min_format");
            pack.Remove("max_format");
            // 旧版本不读 supported_formats 时保持原样会误导，直接移除
            pack.Remove("supported_formats");
        }
    }

    #endregion

    #region 实例诊断报告

    private string _reportText = "";

    private void BtnMakeReport_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var builder = new StringBuilder();
        builder.AppendLine("=== PCL+ 实例诊断报告 ===");
        builder.AppendLine($"生成时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        builder.AppendLine($"启动器版本：{ModBase.versionBaseName}（{ModBase.versionCode}）");
        builder.AppendLine($"实例名称：{instance.Name}");
        builder.AppendLine($"实例目录：{instance.PathInstance}");
        builder.AppendLine($"游戏版本：{instance.Info.vanilla}");

        var modsFolder = instance.PathIndie + @"mods\";
        var jars = Directory.Exists(modsFolder) ? Directory.GetFiles(modsFolder, "*.jar") : [];
        var disabled = Directory.Exists(modsFolder) ? Directory.GetFiles(modsFolder, "*.jar.disabled").Length : 0;
        builder.AppendLine($"加载器：{_DetectLoader(jars)}");

        var solution = Config.Instance.MemorySolution[instance.PathInstance];
        var ramText = solution switch
        {
            0 => "跟随全局",
            1 => "自动分配",
            _ => $"{PageSetupLaunch.GetRamFromTick(Config.Instance.CustomMemorySize[instance.PathInstance]):F1} GB（手动）"
        };
        builder.AppendLine($"内存设置：{ramText}");
        builder.AppendLine($"模组：{jars.Length} 个已启用，{disabled} 个已禁用");
        builder.AppendLine($"系统内存：{KernelInterop.GetPhysicalMemoryBytes().Total / 1024d / 1024d / 1024d:F1} GB");

        // 冲突与缺失依赖
        var groups = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var jar in jars)
        {
            var info = _ReadModInfo(jar);
            if (string.IsNullOrWhiteSpace(info.Id)) continue;
            installed.Add(info.Id);
            groups[info.Id] = groups.GetValueOrDefault(info.Id) + 1;
        }

        foreach (var jar in jars)
        {
            var info = _ReadModInfo(jar);
            if (string.IsNullOrWhiteSpace(info.Id)) continue;
            foreach (var dependency in _ReadModDependencies(jar))
                if (!BuiltinModIds.Contains(dependency) && !installed.Contains(dependency))
                    missing.Add(dependency);
        }

        builder.AppendLine($"重复 ModID：{groups.Count(kv => kv.Value > 1)} 组");
        if (missing.Count > 0)
            builder.AppendLine($"疑似缺失前置：{string.Join("、", missing.Take(8))}");

        // 最近日志与崩溃
        var logsFolder = instance.PathIndie + @"logs\";
        var latestLog = Path.Combine(logsFolder, "latest.log");
        if (File.Exists(latestLog))
        {
            var error = 0;
            var warn = 0;
            var levelRegex = new Regex(@"\[(?:[^\]]*/)?(ERROR|WARN)\]", RegexOptions.Compiled);
            foreach (var line in File.ReadLines(latestLog))
            {
                var match = levelRegex.Match(line);
                if (!match.Success) continue;
                if (match.Groups[1].Value == "ERROR") error++;
                else warn++;
            }

            builder.AppendLine($"最近日志：ERROR {error} 条，WARN {warn} 条");
        }

        var crashFolder = instance.PathIndie + @"crash-reports\";
        if (Directory.Exists(crashFolder))
        {
            var newest = new DirectoryInfo(crashFolder).GetFiles("*.txt").OrderByDescending(f => f.LastWriteTime)
                .FirstOrDefault();
            if (newest is not null)
            {
                var lines = File.ReadLines(newest.FullName).Take(400).ToList();
                var description = _FindAfter(lines, "Description:");
                builder.AppendLine($"最近崩溃：{newest.Name}（{newest.LastWriteTime:MM-dd HH:mm}）" +
                                   (string.IsNullOrWhiteSpace(description) ? "" : "｜" + description));
            }
        }

        builder.AppendLine("=== 报告结束 ===");
        _reportText = builder.ToString();
        LabReport.Text = _reportText;
        HintService.Hint("报告已生成，可直接复制。", HintType.Success);
    }

    private void BtnCopyReport_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_reportText))
        {
            HintService.Hint("请先生成报告。", HintType.Error);
            return;
        }

        Clipboard.SetText(_reportText);
        HintService.Hint("报告已复制到剪贴板。", HintType.Success);
    }

    private void BtnSaveReport_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_reportText))
        {
            HintService.Hint("请先生成报告。", HintType.Error);
            return;
        }

        try
        {
            Directory.CreateDirectory(BackupRoot);
            var file = BackupRoot + "report-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt";
            File.WriteAllText(file, _reportText, new UTF8Encoding(true));
            if (ModMain.MyMsgBox($"报告已保存：\n{file}", "保存完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(BackupRoot);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 保存诊断报告失败", ModBase.LogLevel.Msgbox, userSummary: "保存诊断报告失败");
        }
    }

    #endregion

    #region 快捷操作

    private void BtnDisableMods_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            HintService.Hint("该实例没有 mods 目录。", HintType.Warning);
            return;
        }

        var jars = Directory.GetFiles(folder, "*.jar");
        if (jars.Length == 0)
        {
            LabQuickInfo.Text = "没有可禁用的模组。";
            return;
        }

        if (ModMain.MyMsgBox($"将把 {jars.Length} 个模组重命名为 *.jar.disabled 以禁用，游戏将不再加载它们。\n随时可以用「启用全部模组」恢复。是否继续？",
                "禁用全部模组", "禁用", "取消") != 1)
            return;

        var ok = 0;
        var fail = 0;
        foreach (var jar in jars)
        {
            try
            {
                File.Move(jar, jar + ".disabled", false);
                ok++;
            }
            catch (Exception ex)
            {
                fail++;
                ModBase.Log(ex, $"[Instance] 禁用模组失败：{jar}", ModBase.LogLevel.Debug);
            }
        }

        LabQuickInfo.Text = $"已禁用 {ok} 个模组{(fail > 0 ? $"，{fail} 个失败（详见日志）" : "")}。";
    }

    private void BtnEnableMods_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            HintService.Hint("该实例没有 mods 目录。", HintType.Warning);
            return;
        }

        var files = Directory.GetFiles(folder, "*.jar.disabled");
        if (files.Length == 0)
        {
            LabQuickInfo.Text = "没有被禁用的模组。";
            return;
        }

        var ok = 0;
        var fail = 0;
        foreach (var file in files)
        {
            try
            {
                File.Move(file, file[..^".disabled".Length], false);
                ok++;
            }
            catch (Exception ex)
            {
                fail++;
                ModBase.Log(ex, $"[Instance] 启用模组失败：{file}", ModBase.LogLevel.Debug);
            }
        }

        LabQuickInfo.Text = $"已启用 {ok} 个模组{(fail > 0 ? $"，{fail} 个失败（详见日志）" : "")}。";
    }

    private async void BtnPing_Click(object sender, MouseButtonEventArgs e)
    {
        var input = TextServerHost.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(input))
        {
            HintService.Hint("请先填写服务器地址。", HintType.Error);
            return;
        }

        var host = input;
        var port = 25565;
        var colon = input.LastIndexOf(':');
        if (colon > 0 && int.TryParse(input[(colon + 1)..], out var parsedPort))
        {
            host = input[..colon];
            port = parsedPort;
        }

        BtnPing.IsEnabled = false;
        LabQuickInfo.Text = $"正在连接 {host}:{port} ……";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var client = new TcpClient();
            var connect = client.ConnectAsync(host, port);
            var completed = await Task.WhenAny(connect, Task.Delay(4000));
            watch.Stop();
            if (completed != connect)
            {
                LabQuickInfo.Text = $"连接超时（4 秒）：{host}:{port}\n服务器可能离线、端口不对，或需要 SRV 记录。";
            }
            else
            {
                await connect;
                LabQuickInfo.Text = $"连接成功：{host}:{port}，耗时 {watch.ElapsedMilliseconds} ms。\n（仅测试 TCP 连通性，不代表一定能进服）";
            }
        }
        catch (Exception ex)
        {
            watch.Stop();
            LabQuickInfo.Text = $"连接失败：{host}:{port}\n{ex.GetType().Name}：{ex.Message}\n" +
                                "常见原因：域名拼写错误、端口被防火墙拦截、服务器未开启。";
        }
        finally
        {
            BtnPing.IsEnabled = true;
        }
    }

    #endregion

    #region 日志监视

    private DispatcherTimer? _tailTimer;
    private string? _tailFile;
    private long _tailPosition;
    private string _tailPartial = "";
    private readonly System.Collections.Generic.Queue<string> _tailLines = new();

    private void BtnTailStart_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var path = instance.PathIndie + @"logs\latest.log";
        if (!File.Exists(path))
        {
            TailView.Text = "还没有 latest.log。启动一次游戏后日志会自动创建，再点「开始监视」即可。";
            return;
        }

        _tailFile = path;
        _tailPosition = 0;
        _tailPartial = "";
        _tailLines.Clear();
        TailView.Text = "";

        _tailTimer?.Stop();
        _tailTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(700)
        };
        _tailTimer.Tick += (_, _) => _PollTail();
        _tailTimer.Start();
        _PollTail();
        HintService.Hint("已开始监视日志，游戏输出会实时显示在下方。", HintType.Success);
    }

    private void BtnTailStop_Click(object sender, MouseButtonEventArgs e)
    {
        _tailTimer?.Stop();
        _tailTimer = null;
        HintService.Hint("已停止监视日志。", HintType.Info);
    }

    private void _PollTail()
    {
        if (_tailFile is null || !File.Exists(_tailFile)) return;
        try
        {
            using var stream = new FileStream(_tailFile, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < _tailPosition) _tailPosition = 0; // 日志被重建
            if (stream.Length == _tailPosition) return;
            stream.Seek(_tailPosition, SeekOrigin.Begin);
            using var reader = new StreamReader(stream);
            var chunk = _tailPartial + reader.ReadToEnd();
            _tailPosition = stream.Position;
            if (string.IsNullOrEmpty(chunk)) return;

            // 只处理以换行结尾的完整行，避免半行被拆成两条
            var endsWithNewLine = chunk.EndsWith("\n", StringComparison.Ordinal);
            var parts = chunk.Split('\n');
            var complete = parts.Length - 1; // 无论是否以换行结尾，最后一段都不算完整行
            _tailPartial = endsWithNewLine ? "" : parts[^1];
            for (var i = 0; i < complete; i++)
            {
                var trimmed = parts[i].TrimEnd('\r');
                if (trimmed.Length == 0) continue;
                _tailLines.Enqueue(trimmed);
                while (_tailLines.Count > 250) _tailLines.Dequeue();
            }

            TailView.Text = string.Join("\n", _tailLines);
            TailView.ScrollToEnd();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 读取日志尾失败", ModBase.LogLevel.Debug);
        }
    }

    private void BtnTailOpenLogs_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"logs\";
        if (!Directory.Exists(folder))
        {
            HintService.Hint("该实例没有 logs 目录。", HintType.Warning);
            return;
        }

        ModBase.OpenExplorer(folder);
    }

    #endregion

    #region 资源包贴图冲突

    private void BtnPackConflict_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"resourcepacks\";
        if (!Directory.Exists(folder))
        {
            LabSelfCheck.Text = "该实例没有 resourcepacks 目录。";
            return;
        }

        BtnPackConflict.IsEnabled = false;
        LabSelfCheck.Text = "正在扫描资源包内容……";
        Task.Run(() =>
        {
            try
            {
                var packs = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var dir in Directory.GetDirectories(folder))
                {
                    var name = Path.GetFileName(dir);
                    var assets = Path.Combine(dir, "assets");
                    if (!Directory.Exists(assets)) continue;
                    var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var file in Directory.EnumerateFiles(assets, "*", SearchOption.AllDirectories).Take(20000))
                        set.Add(Path.GetRelativePath(dir, file).Replace('\\', '/'));
                    packs[name] = set;
                }

                foreach (var zip in Directory.GetFiles(folder, "*.zip"))
                {
                    var name = Path.GetFileName(zip);
                    try
                    {
                        using var archive = ZipFile.OpenRead(zip);
                        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (var entry in archive.Entries.Take(20000))
                            if (!string.IsNullOrEmpty(entry.Name) &&
                                entry.FullName.StartsWith("assets/", StringComparison.OrdinalIgnoreCase))
                                set.Add(entry.FullName);
                        if (set.Count > 0) packs[name] = set;
                    }
                    catch (Exception)
                    {
                        // 忽略损坏的 zip
                    }
                }

                if (packs.Count == 0)
                {
                    ModBase.RunInUi(() => LabSelfCheck.Text = "没有找到带 assets 目录的资源包。");
                    return;
                }

                var owners = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var (name, files) in packs)
                    foreach (var file in files)
                    {
                        if (!owners.TryGetValue(file, out var list)) owners[file] = list = [];
                        list.Add(name);
                    }

                var conflicts = owners.Where(kv => kv.Value.Count > 1)
                    .OrderByDescending(kv => kv.Value.Count).Take(15).ToList();

                var builder = new StringBuilder();
                builder.AppendLine($"扫描了 {packs.Count} 个资源包，共 {owners.Count} 个资源路径。");
                if (conflicts.Count == 0)
                {
                    builder.AppendLine("没有发现被多个资源包同时覆盖的贴图或文件。");
                }
                else
                {
                    builder.AppendLine($"发现 {conflicts.Count} 个被重复覆盖的路径（前 15 条）：");
                    foreach (var (path, list) in conflicts)
                    {
                        builder.AppendLine($"  {path}");
                        builder.AppendLine($"    被 {list.Count} 个包覆盖：{string.Join("、", list.Take(4))}");
                    }

                    builder.AppendLine("提示：这些路径同时存在时，只有资源包列表中位置靠上的包会生效。");
                }

                ModBase.RunInUi(() => LabSelfCheck.Text = builder.ToString());
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 扫描资源包冲突失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabSelfCheck.Text = "扫描失败，请查看日志。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnPackConflict.IsEnabled = true);
            }
        });
    }

    #endregion

    #region Markdown 模组清单

    private void BtnModManifest_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var modsFolder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(modsFolder))
        {
            HintService.Hint("该实例没有 mods 目录。", HintType.Warning);
            return;
        }

        var jars = Directory.GetFiles(modsFolder, "*.jar");
        if (jars.Length == 0)
        {
            HintService.Hint("mods 目录里没有 jar 文件。", HintType.Warning);
            return;
        }

        BtnModManifest.IsEnabled = false;
        LabModResult.Text = "正在生成 Markdown 清单……";
        Task.Run(() =>
        {
            try
            {
                var rows = new List<(string Name, string Version, string Id, string Loader, string File)>();
                foreach (var jar in jars)
                {
                    var info = _ReadModInfo(jar);
                    rows.Add((info.Name, info.Version, info.Id, info.Loader, Path.GetFileName(jar)));
                }

                var builder = new StringBuilder();
                builder.AppendLine($"# 模组清单：{instance.Name}");
                builder.AppendLine();
                builder.AppendLine($"- 游戏版本：{instance.Info.vanilla}");
                builder.AppendLine($"- 加载器：{_DetectLoader(jars)}");
                builder.AppendLine($"- 模组数量：{rows.Count}");
                builder.AppendLine($"- 导出时间：{DateTime.Now:yyyy-MM-dd HH:mm}");
                builder.AppendLine();
                builder.AppendLine("| # | 模组 | 版本 | ModID | 加载器 | 文件 |");
                builder.AppendLine("|---|------|------|-------|--------|------|");
                var index = 0;
                foreach (var row in rows.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
                {
                    index++;
                    builder.AppendLine($"| {index} | {row.Name} | {row.Version} | {row.Id} | {row.Loader} | {row.File} |");
                }

                Directory.CreateDirectory(BackupRoot);
                var file = BackupRoot + "mods-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".md";
                File.WriteAllText(file, builder.ToString(), new UTF8Encoding(true));
                ModBase.RunInUi(() =>
                {
                    LabModResult.Text = $"已生成 Markdown 清单（{rows.Count} 个模组）：\n{file}";
                    if (ModMain.MyMsgBox($"清单已保存：\n{file}", "导出完成", "打开文件夹", "关闭") == 1)
                        ModBase.OpenExplorer(BackupRoot);
                });
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 导出 Markdown 清单失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabModResult.Text = "生成失败，请查看日志。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnModManifest.IsEnabled = true);
            }
        });
    }

    #endregion

    #region 下载源测速

    private List<(string Name, long Ms, string Note)> _lastSpeedResults = [];

    private static readonly (string Name, string Url)[] SpeedTargets =
    [
        ("BMCLAPI（镜像）", "https://bmclapi2.bangbang93.com/mc/game/version_manifest.json"),
        ("Mojang（官方）", "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"),
        ("Modrinth API", "https://api.modrinth.com/v2/tag/loader"),
        ("CurseForge API", "https://api.curseforge.com/v1/games"),
    ];

    private async void BtnSpeedTest_Click(object sender, MouseButtonEventArgs e)
    {
        BtnSpeedTest.IsEnabled = false;
        LabSpeed.Text = "正在测试，请稍候……";

        var results = new List<(string Name, long Ms, string Note)>();
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Plus/speedtest");

        foreach (var (name, url) in SpeedTargets)
        {
            var best = long.MaxValue;
            var note = "";
            for (var attempt = 0; attempt < 2; attempt++)
                try
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                    watch.Stop();
                    best = Math.Min(best, watch.ElapsedMilliseconds);
                    note = $"HTTP {(int)response.StatusCode}";
                }
                catch (Exception ex)
                {
                    note = ex is TaskCanceledException ? "超时" : ex.GetType().Name;
                }

            results.Add((name, best == long.MaxValue ? -1 : best, note));
        }

        _lastSpeedResults = results;
        var ordered = results.OrderBy(r => r.Ms < 0 ? long.MaxValue : r.Ms).ToList();
        var builder = new StringBuilder();
        builder.AppendLine("接口响应延迟（取两次较优值）：");
        foreach (var (name, ms, note) in ordered)
            builder.AppendLine($"  {(ms < 0 ? "失败" : $"{ms} ms"),-10} {name}{(string.IsNullOrEmpty(note) ? "" : $"（{note}）")}");
        builder.AppendLine();
        builder.AppendLine("注意：这里测的是接口响应延迟，不等于下载速度；镜像源的资源下载通常比官方快。");

        LabSpeed.Text = builder.ToString();
        BtnSpeedTest.IsEnabled = true;
    }

    #endregion

    #region 实例配置对比

    private List<McInstance> _compareInstances = [];

    private void _RefreshCompareList()
    {
        var currentA = ComboCompareA.SelectedIndex;
        var currentB = ComboCompareB.SelectedIndex;
        _compareInstances = ModInstanceList.mcInstanceList
            .SelectMany(kv => kv.Value)
            .Where(i => i is not null)
            .DistinctBy(i => i.PathInstance)
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        ComboCompareA.Items.Clear();
        ComboCompareB.Items.Clear();
        foreach (var instance in _compareInstances)
        {
            ComboCompareA.Items.Add(new MyComboBoxItem { Content = instance.Name });
            ComboCompareB.Items.Add(new MyComboBoxItem { Content = instance.Name });
        }

        if (_compareInstances.Count > 0)
        {
            ComboCompareA.SelectedIndex = Math.Clamp(currentA, 0, _compareInstances.Count - 1);
            ComboCompareB.SelectedIndex = Math.Clamp(currentB < 0 ? 0 : currentB, 0, _compareInstances.Count - 1);
        }

        if (_compareInstances.Count < 2)
            LabCompare.Text = "至少需要两个实例才能对比。";
    }

    private void BtnCompareRefresh_Click(object sender, MouseButtonEventArgs e) => _RefreshCompareList();

    private void BtnCompare_Click(object sender, MouseButtonEventArgs e)
    {
        var indexA = ComboCompareA.SelectedIndex;
        var indexB = ComboCompareB.SelectedIndex;
        if (indexA < 0 || indexB < 0 || indexA >= _compareInstances.Count || indexB >= _compareInstances.Count)
        {
            HintService.Hint("请先选择两个实例。", HintType.Error);
            return;
        }

        var a = _compareInstances[indexA];
        var b = _compareInstances[indexB];
        if (ReferenceEquals(a, b) || a.PathInstance == b.PathInstance)
        {
            LabCompare.Text = "两个实例相同，没有可对比的内容。";
            return;
        }

        try
        {
            var jarsA = _ListMods(a);
            var jarsB = _ListMods(b);
            var onlyA = jarsA.Keys.Except(jarsB.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(k => k).ToList();
            var onlyB = jarsB.Keys.Except(jarsA.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(k => k).ToList();
            var shared = jarsA.Keys.Intersect(jarsB.Keys, StringComparer.OrdinalIgnoreCase).Count();

            var builder = new StringBuilder();
            builder.AppendLine($"A：{a.Name}（{a.Info.vanilla}，{_DetectLoader(jarsA.Values.ToArray())}）{jarsA.Count} 个模组");
            builder.AppendLine($"B：{b.Name}（{b.Info.vanilla}，{_DetectLoader(jarsB.Values.ToArray())}）{jarsB.Count} 个模组");
            builder.AppendLine($"共有 {shared} 个同名模组。");

            if (onlyA.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine($"仅在 A 中（{onlyA.Count} 个）：");
                foreach (var name in onlyA.Take(25)) builder.AppendLine("  · " + name);
                if (onlyA.Count > 25) builder.AppendLine($"  ……另有 {onlyA.Count - 25} 个");
            }

            if (onlyB.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine($"仅在 B 中（{onlyB.Count} 个）：");
                foreach (var name in onlyB.Take(25)) builder.AppendLine("  · " + name);
                if (onlyB.Count > 25) builder.AppendLine($"  ……另有 {onlyB.Count - 25} 个");
            }

            if (onlyA.Count == 0 && onlyB.Count == 0)
                builder.AppendLine("两个实例的模组文件名完全一致。");

            LabCompare.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 对比实例失败", ModBase.LogLevel.Debug);
            LabCompare.Text = "对比失败，请查看日志。";
        }
    }

    private static Dictionary<string, string> _ListMods(McInstance instance)
    {
        var folder = instance.PathIndie + @"mods\";
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(folder)) return result;
        foreach (var jar in Directory.GetFiles(folder, "*.jar"))
            result[Path.GetFileName(jar)] = jar;
        return result;
    }

    #endregion

    #region 配置快照

    private static string SnapshotRoot => BackupRoot + @"Snapshots\";

    private void BtnSnapshot_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        try
        {
            var files = _CollectConfigFiles(instance);
            Directory.CreateDirectory(SnapshotRoot);
            var data = new JsonObject
            {
                ["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["instance"] = instance.Name,
                ["files"] = new JsonObject(files.Select(kv =>
                    KeyValuePair.Create<string, JsonNode?>(kv.Key, kv.Value)).ToArray())
            };
            var path = SnapshotRoot + "config-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json";
            File.WriteAllText(path, data.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            LabSnapshot.Text = $"快照已保存：{Path.GetFileName(path)}\n共 {files.Count} 个配置文件。修改配置后再点「与最近快照对比」。";
            ModBase.Log($"[Instance] 配置快照已保存：{path}（{files.Count} 项）");
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 保存配置快照失败", ModBase.LogLevel.Msgbox, userSummary: "保存配置快照失败");
        }
    }

    private static Dictionary<string, string> _CollectConfigFiles(McInstance instance)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var configDir = instance.PathIndie + @"config\";
        if (Directory.Exists(configDir))
            foreach (var file in Directory.EnumerateFiles(configDir, "*", SearchOption.AllDirectories).Take(8000))
            {
                var relative = Path.GetRelativePath(instance.PathIndie, file).Replace('\\', '/');
                result[relative] = _HashFile(file);
            }

        foreach (var name in new[] { "options.txt", "servers.dat" })
        {
            var path = instance.PathIndie + name;
            if (File.Exists(path)) result[name] = _HashFile(path);
        }

        return result;
    }

    private static string _HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream))[..16];
    }

    private void BtnCompareSnapshot_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        if (!Directory.Exists(SnapshotRoot))
        {
            LabSnapshot.Text = "还没有任何快照，请先点「拍摄当前快照」。";
            return;
        }

        var newest = new DirectoryInfo(SnapshotRoot).GetFiles("config-*.json")
            .OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
        if (newest is null)
        {
            LabSnapshot.Text = "还没有任何快照，请先点「拍摄当前快照」。";
            return;
        }

        try
        {
            var previous = JsonNode.Parse(File.ReadAllText(newest.FullName))?["files"] as JsonObject;
            if (previous is null)
            {
                LabSnapshot.Text = "快照文件内容无法解析。";
                return;
            }

            var current = _CollectConfigFiles(instance);
            var added = new List<string>();
            var removed = new List<string>();
            var changed = new List<string>();

            foreach (var (key, hash) in current)
                if (!previous.ContainsKey(key)) added.Add(key);
                else if (previous[key]?.ToString() != hash) changed.Add(key);

            foreach (var key in previous.Select(p => p.Key))
                if (!current.ContainsKey(key)) removed.Add(key);

            var builder = new StringBuilder();
            builder.AppendLine($"对比快照：{Path.GetFileName(newest.FullName)}（{previous.Count} 项）");
            builder.AppendLine($"新增 {added.Count} 个，修改 {changed.Count} 个，删除 {removed.Count} 个。");
            AppendList(builder, "新增", added);
            AppendList(builder, "修改", changed);
            AppendList(builder, "删除", removed);
            if (added.Count == 0 && changed.Count == 0 && removed.Count == 0)
                builder.AppendLine("配置与快照完全一致。");

            LabSnapshot.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 对比配置快照失败", ModBase.LogLevel.Debug);
            LabSnapshot.Text = "对比失败，请查看日志。";
        }
    }

    private static void AppendList(StringBuilder builder, string title, List<string> items)
    {
        if (items.Count == 0) return;
        builder.AppendLine();
        builder.AppendLine($"{title}（{items.Count}）：");
        foreach (var item in items.OrderBy(i => i).Take(20)) builder.AppendLine("  " + item);
        if (items.Count > 20) builder.AppendLine($"  ……另有 {items.Count - 20} 个");
    }

    private void BtnOpenSnapshot_Click(object sender, MouseButtonEventArgs e)
    {
        Directory.CreateDirectory(SnapshotRoot);
        ModBase.OpenExplorer(SnapshotRoot);
    }

    #endregion

    #region 服务器列表

    private void BtnExportServers_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var path = instance.PathIndie + "servers.dat";
        if (!File.Exists(path))
        {
            LabServers.Text = "没有找到 servers.dat（该实例还没添加过服务器）。";
            return;
        }

        try
        {
            var servers = _ReadServersDat(path);
            if (servers.Count == 0)
            {
                LabServers.Text = "servers.dat 中没有可解析的服务器条目。";
                return;
            }

            var builder = new StringBuilder();
            builder.AppendLine($"共 {servers.Count} 个服务器：");
            foreach (var (name, ip) in servers) builder.AppendLine($"  {name} —— {ip}");

            Directory.CreateDirectory(BackupRoot);
            var file = BackupRoot + "servers-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".md";
            var md = new StringBuilder();
            md.AppendLine($"# 服务器列表：{instance.Name}");
            md.AppendLine();
            md.AppendLine("| # | 名称 | 地址 |");
            md.AppendLine("|---|------|------|");
            var index = 0;
            foreach (var (name, ip) in servers)
            {
                index++;
                md.AppendLine($"| {index} | {name} | {ip} |");
            }

            File.WriteAllText(file, md.ToString(), new UTF8Encoding(true));
            LabServers.Text = builder + $"\n已导出：{file}";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 解析 servers.dat 失败", ModBase.LogLevel.Debug);
            LabServers.Text = "解析失败：文件可能损坏或格式不受支持。";
        }
    }

    /// <summary>
    ///     读取 servers.dat（NBT）中的服务器名称与地址。
    /// </summary>
    private static List<(string Name, string Ip)> _ReadServersDat(string path)
    {
        var result = new List<(string, string)>();
        var root = ModNbt.ReadFile(path);
        if (root?.GetValueOrDefault("servers") is not List<object?> servers) return result;

        foreach (var item in servers)
            if (item is Dictionary<string, object?> server)
            {
                var name = server.GetString("name") ?? "";
                var ip = server.GetString("ip") ?? "";
                if (ip.Length > 0) result.Add((name.Length > 0 ? name : ip, ip));
            }

        return result;
    }

    private void BtnOpenServerFile_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        ModBase.OpenExplorer(instance.PathIndie);
    }

    #endregion

    #region 实例完整性检查

    private void BtnCheckIntegrity_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        BtnCheckIntegrity.IsEnabled = false;
        LabIntegrity.Text = "正在检查……";
        Task.Run(() =>
        {
            try
            {
                var builder = new StringBuilder();
                var instancePath = instance.PathInstance;
                var jsonPath = instancePath + instance.Name + ".json";
                builder.AppendLine($"实例：{instance.Name}");

                if (!File.Exists(jsonPath))
                {
                    builder.AppendLine($"✗ 缺少版本 JSON：{Path.GetFileName(jsonPath)}");
                    ModBase.RunInUi(() => LabIntegrity.Text = builder.ToString());
                    return;
                }

                JsonObject? json;
                try
                {
                    json = JsonNode.Parse(File.ReadAllText(jsonPath)) as JsonObject;
                }
                catch (JsonException ex)
                {
                    builder.AppendLine($"✗ JSON 解析失败：{ex.Message}");
                    ModBase.RunInUi(() => LabIntegrity.Text = builder.ToString());
                    return;
                }

                if (json is null)
                {
                    builder.AppendLine("✗ JSON 不是有效的对象结构。");
                    ModBase.RunInUi(() => LabIntegrity.Text = builder.ToString());
                    return;
                }

                var id = json["id"]?.ToString() ?? "";
                builder.AppendLine(id == instance.Name
                    ? $"✓ 版本 ID 与目录名一致（{id}）"
                    : $"✗ 版本 ID（{id}）与目录名（{instance.Name}）不一致，启动器可能拒绝加载");

                var jarPath = instancePath + instance.Name + ".jar";
                builder.AppendLine(File.Exists(jarPath) ? "✓ 游戏本体 jar 存在" : "✗ 缺少游戏本体 jar");

                var librariesRoot = ModFolder.mcFolderSelected + @"libraries\";
                var missingLibraries = new List<string>();
                if (json["libraries"] is JsonArray libraries)
                {
                    foreach (var library in libraries)
                    {
                        var name = library?["name"]?.ToString();
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (library?["downloads"]?["artifact"]?["path"]?.ToString() is { Length: > 0 } relative)
                        {
                            if (!File.Exists(Path.Combine(librariesRoot, relative.Replace('/', '\\'))))
                                missingLibraries.Add(relative);
                            continue;
                        }

                        var parts = name.Split(':');
                        if (parts.Length < 3) continue;
                        var group = parts[0].Replace('.', '\\');
                        var artifact = parts[1];
                        var version = parts[2];
                        var guess = Path.Combine(librariesRoot, group, artifact, version,
                            $"{artifact}-{version}.jar");
                        if (!File.Exists(guess)) missingLibraries.Add($"{group}\\{artifact}\\{version}\\{artifact}-{version}.jar");
                    }

                    builder.AppendLine(missingLibraries.Count == 0
                        ? $"✓ libraries 齐全（共 {libraries.Count} 项）"
                        : $"✗ 缺少 {missingLibraries.Count} 个 libraries（共 {libraries.Count} 项）");
                    foreach (var item in missingLibraries.Take(8)) builder.AppendLine("    · " + item);
                    if (missingLibraries.Count > 8) builder.AppendLine($"    ……另有 {missingLibraries.Count - 8} 个");
                }
                else
                {
                    builder.AppendLine("· 未声明 libraries（可能是极简版本 JSON）");
                }

                if (json["assetIndex"]?["id"]?.ToString() is { Length: > 0 } assetId)
                {
                    var indexPath = ModFolder.mcFolderSelected + @"assets\indexes\" + assetId + ".json";
                    builder.AppendLine(File.Exists(indexPath)
                        ? $"✓ 资源索引存在（{assetId}）"
                        : $"✗ 缺少资源索引 {assetId}.json（可在版本设置里重新补全资源）");
                }

                ModBase.RunInUi(() => LabIntegrity.Text = builder.ToString());
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 完整性检查失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabIntegrity.Text = "检查失败，请查看日志。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnCheckIntegrity.IsEnabled = true);
            }
        });
    }

    #endregion

    #region 日志清理

    private void BtnCleanLogs_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folders = new[] { instance.PathIndie + @"logs\", instance.PathIndie + @"crash-reports\" }
            .Where(Directory.Exists).ToList();
        if (folders.Count == 0)
        {
            LabClean.Text = "该实例没有 logs 或 crash-reports 目录。";
            return;
        }

        var files = folders.SelectMany(f => Directory.GetFiles(f, "*", SearchOption.AllDirectories)).ToList();
        if (files.Count == 0)
        {
            LabClean.Text = "没有需要清理的日志文件。";
            return;
        }

        var size = files.Sum(f => new FileInfo(f).Length);
        if (ModMain.MyMsgBox($"将把 {files.Count} 个文件（{_FormatSize(size)}）打包到 PCL\\Backups 后删除原文件。\n\n打包文件可随时解压找回，是否继续？",
                "打包并清理日志", "打包并清理", "取消") != 1)
            return;

        try
        {
            Directory.CreateDirectory(BackupRoot);
            var archivePath = BackupRoot + "logs-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip";
            using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
            {
                foreach (var file in files)
                {
                    var root = folders.First(f => file.StartsWith(f, StringComparison.OrdinalIgnoreCase));
                    var prefix = Path.GetFileName(root.TrimEnd('\\'));
                    var relative = Path.Combine(prefix, Path.GetRelativePath(root, file));
                    archive.CreateEntryFromFile(file, relative.Replace('\\', '/'));
                }
            }

            var deleted = 0;
            var failed = 0;
            foreach (var file in files)
                try
                {
                    File.Delete(file);
                    deleted++;
                }
                catch (Exception)
                {
                    failed++;
                }

            LabClean.Text = $"已打包 {files.Count} 个文件到 {Path.GetFileName(archivePath)}，删除 {deleted} 个" +
                            (failed > 0 ? $"，{failed} 个被占用未删除（游戏可能正在运行）" : "。");
            ModBase.Log($"[Instance] 日志清理：打包 {files.Count}，删除 {deleted}，失败 {failed}");
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 清理日志失败", ModBase.LogLevel.Msgbox, userSummary: "清理日志失败");
        }
    }

    #endregion

    #region 存档元数据

    private void BtnWorldMeta_Click(object sender, MouseButtonEventArgs e)
    {
        var index = ComboWorld.SelectedIndex;
        if (index < 0 || index >= _worldPaths.Count)
        {
            HintService.Hint("请先选择一个存档。", HintType.Error);
            return;
        }

        try
        {
            var levelPath = Path.Combine(_worldPaths[index], "level.dat");
            if (!File.Exists(levelPath))
            {
                LabWorldInfo.Text = "该存档缺少 level.dat。";
                return;
            }

            var root = ModNbt.ReadFile(levelPath);
            var data = root?.GetCompound("Data");
            if (data is null)
            {
                LabWorldInfo.Text = "level.dat 解析失败（可能不是标准 NBT 格式）。";
                return;
            }

            var builder = new StringBuilder();
            var name = data.GetString("LevelName") ?? Path.GetFileName(_worldPaths[index]);
            builder.AppendLine($"存档：{name}");

            var version = data.GetCompound("Version")?.GetString("Name");
            if (!string.IsNullOrWhiteSpace(version)) builder.AppendLine($"创建版本：{version}");

            var lastPlayed = data.GetLong("LastPlayed");
            if (lastPlayed > 0)
            {
                var time = DateTimeOffset.FromUnixTimeMilliseconds(lastPlayed).ToLocalTime();
                builder.AppendLine($"最后游玩：{time:yyyy-MM-dd HH:mm}");
            }

            var gameType = data.GetInt("GameType");
            builder.AppendLine(gameType switch
            {
                0 => "游戏模式：生存",
                1 => "游戏模式：创造",
                2 => "游戏模式：冒险",
                3 => "游戏模式：旁观",
                _ => $"游戏模式：{gameType}"
            });

            builder.AppendLine($"作弊（允许命令）：{(data.GetByte("allowCommands") == 1 ? "是" : "否")}");
            builder.AppendLine($"困难度：{data.GetByte("Difficulty") switch { 0 => "和平", 1 => "简单", 2 => "普通", 3 => "困难", _ => "未知" }}");
            if (data.GetByte("hardcore") == 1) builder.AppendLine("极限模式：是");

            var dayTime = data.GetLong("DayTime");
            if (dayTime > 0) builder.AppendLine($"游戏内时间：第 {dayTime / 24000 + 1} 天");

            LabWorldInfo.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 读取存档元数据失败", ModBase.LogLevel.Debug);
            LabWorldInfo.Text = "读取存档元数据失败，可能被占用或格式异常。";
        }
    }

    #endregion

    #region Java 环境体检

    private void BtnJavaCheck_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var javas = ModJava.Javas.GetSortedJavaList();
            var builder = new StringBuilder();

            var instance = ModInstanceList.McMcInstanceSelected;
            var recommended = instance is null ? 0 : _RecommendJavaMajor(instance.Info.vanilla);
            if (recommended > 0)
                builder.AppendLine($"实例 {instance!.Name}（{instance.Info.vanilla}）建议 Java {recommended} 及以上。");
            builder.AppendLine($"共扫描到 {javas.Count} 个 Java：");

            var usable = javas.Count(j => j.Installation.IsStillAvailable);
            foreach (var entry in javas)
            {
                var info = entry.Installation;
                var flags = new List<string>();
                if (!info.IsStillAvailable) flags.Add("文件缺失");
                if (!entry.IsEnabled) flags.Add("已禁用");
                if (!info.Is64Bit) flags.Add("32 位");
                if (recommended > 0 && info.MajorVersion < recommended) flags.Add($"低于建议的 {recommended}");

                builder.AppendLine($"  Java {info.MajorVersion}（{info.Version}）{(info.Is64Bit ? "64 位" : "32 位")}" +
                                   (flags.Count > 0 ? $"  ⚠ {string.Join("，", flags)}" : "  ✓"));
                builder.AppendLine($"    {info.JavaFolder}");
            }

            if (javas.Count == 0)
                builder.AppendLine("  没有找到任何 Java，请先在「设置 → Java」中手动添加或重新扫描。");
            else if (usable == 0)
                builder.AppendLine("所有 Java 文件都不存在，建议重新扫描。");

            LabJava.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] Java 体检失败", ModBase.LogLevel.Debug);
            LabJava.Text = "体检失败，请查看日志。";
        }
    }

    /// <summary>
    ///     按游戏版本给出建议的 Java 主版本号。
    /// </summary>
    private static int _RecommendJavaMajor(Version gameVersion)
    {
        if (gameVersion >= new Version(1, 20, 5)) return 21;
        if (gameVersion >= new Version(1, 18)) return 17;
        if (gameVersion >= new Version(1, 17)) return 16;
        if (gameVersion >= new Version(1, 12)) return 8;
        return 8;
    }

    #endregion

    #region 补齐缺失前置

    private async void BtnFixDeps_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            LabSelfCheck.Text = "该实例没有 mods 目录。";
            return;
        }

        BtnFixDeps.IsEnabled = false;
        LabSelfCheck.Text = "正在扫描缺失前置并查询 Modrinth……";
        try
        {
            var jars = Directory.GetFiles(folder, "*.jar");
            var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var jar in jars)
            {
                var info = _ReadModInfo(jar);
                if (!string.IsNullOrWhiteSpace(info.Id)) installed.Add(info.Id);
            }

            var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var jar in jars)
            {
                var info = _ReadModInfo(jar);
                if (string.IsNullOrWhiteSpace(info.Id)) continue;
                foreach (var dependency in _ReadModDependencies(jar))
                    if (!BuiltinModIds.Contains(dependency) && !installed.Contains(dependency))
                        missing.Add(dependency);
            }

            if (missing.Count == 0)
            {
                LabSelfCheck.Text = "没有发现缺失的前置，无需补齐。";
                return;
            }

            var gameVersion = instance.Info.vanilla.ToString();
            var loader = _DetectLoader(jars);
            var candidates = new List<(string Name, string Version, string FileName, long Size, string Url)>();
            var notFound = new List<string>();

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Plus/dep-resolver");

            foreach (var id in missing)
            {
                var found = await _ResolveModrinthVersionAsync(client, id, gameVersion, loader);
                if (found is null) notFound.Add(id);
                else candidates.Add(found.Value);
            }

            if (candidates.Count == 0)
            {
                LabSelfCheck.Text = $"有 {missing.Count} 个缺失前置，但都没能在 Modrinth 上找到适配 {gameVersion} / {loader} 的版本。\n" +
                                    $"未找到：{string.Join("、", notFound.Take(10))}";
                return;
            }

            var list = string.Join("\n", candidates.Select(c =>
                $"  {c.Name} {c.Version}（{c.FileName}，{_FormatSize(c.Size)}）"));
            var extra = notFound.Count > 0 ? $"\n\n另有 {notFound.Count} 个未找到：{string.Join("、", notFound.Take(6))}" : "";
            if (ModMain.MyMsgBox(
                    $"将把以下 {candidates.Count} 个前置模组下载到 mods 目录：\n\n{list}{extra}\n\n来源为 Modrinth 官方接口，是否继续？",
                    "补齐缺失前置", "开始下载", "取消") != 1)
            {
                LabSelfCheck.Text = "已取消下载。";
                return;
            }

            var ok = 0;
            var fail = 0;
            var builder = new StringBuilder();
            foreach (var candidate in candidates)
            {
                try
                {
                    var target = Path.Combine(folder, candidate.FileName);
                    if (File.Exists(target))
                    {
                        builder.AppendLine($"  · 已存在，跳过：{candidate.FileName}");
                        continue;
                    }

                    var bytes = await client.GetByteArrayAsync(candidate.Url);
                    await File.WriteAllBytesAsync(target, bytes);
                    ok++;
                    builder.AppendLine($"  ✓ {candidate.Name} {candidate.Version}");
                }
                catch (Exception ex)
                {
                    fail++;
                    builder.AppendLine($"  ✗ {candidate.Name}：{ex.GetType().Name}");
                    ModBase.Log(ex, $"[Instance] 下载前置失败：{candidate.Name}", ModBase.LogLevel.Debug);
                }
            }

            LabSelfCheck.Text = $"补齐完成：成功 {ok} 个，失败 {fail} 个。\n{builder}";
            ModBase.Log($"[Instance] 前置补齐：成功 {ok}，失败 {fail}");
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 补齐前置失败", ModBase.LogLevel.Debug);
            LabSelfCheck.Text = "补齐失败：无法连接 Modrinth 或网络异常。\n" + ex.Message;
        }
        finally
        {
            BtnFixDeps.IsEnabled = true;
        }
    }

    /// <summary>
    ///     按最近一次测速结果切换下载源：BMCLAPI 更快则用镜像，否则用官方源。
    /// </summary>
    private void BtnApplyBestSource_Click(object sender, MouseButtonEventArgs e)
    {
        if (_lastSpeedResults.Count == 0)
        {
            HintService.Hint("请先点「开始测速」。", HintType.Error);
            return;
        }

        var mirror = _lastSpeedResults.FirstOrDefault(r => r.Name.StartsWith("BMCLAPI", StringComparison.Ordinal));
        var official = _lastSpeedResults.FirstOrDefault(r => r.Name.StartsWith("Mojang", StringComparison.Ordinal));
        if (mirror.Name is null || official.Name is null || mirror.Ms < 0 && official.Ms < 0)
        {
            HintService.Hint("测速结果不足，无法判断。", HintType.Warning);
            return;
        }

        // 配置取值：0 = 使用镜像，1 = 优先官方（失败回退镜像），2 = 使用官方
        var useMirror = mirror.Ms >= 0 && (official.Ms < 0 || mirror.Ms <= official.Ms);
        var target = useMirror ? 0 : 2;
        var targetName = useMirror ? "镜像（BMCLAPI）" : "官方（Mojang）";
        var now = Config.Download.FileSource;
        if (now == target)
        {
            LabSpeed.Text = $"当前下载源已经是{targetName}，无需修改。";
            return;
        }

        if (ModMain.MyMsgBox($"根据测速结果建议使用{targetName}：\n· 镜像 {Describe( mirror.Ms )}\n· 官方 {Describe( official.Ms )}\n\n将修改「设置 → 启动器 → 下载」中的下载源，是否继续？",
                "应用最优下载源", "应用", "取消") != 1)
            return;

        Config.Download.FileSource = target;
        LabSpeed.Text = $"已切换下载源为{targetName}，新的下载任务将使用该源。";

        static string Describe(long ms) => ms < 0 ? "失败" : $"{ms} ms";
    }

    /// <summary>
    ///     在 Modrinth 上按 ModID（slug）查询适配当前版本与加载器的最新文件。
    /// </summary>
    private static async Task<(string Name, string Version, string FileName, long Size, string Url)?> _ResolveModrinthVersionAsync(
        HttpClient client, string modId, string gameVersion, string loader)
    {
        try
        {
            var gv = Uri.EscapeDataString($"[\"{gameVersion}\"]");
            var ld = Uri.EscapeDataString($"[\"{loader}\"]");
            var url = $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(modId)}/version?game_versions={gv}&loaders={ld}";
            var json = await _GetJsonAsync(client, url);

            // ModID 与项目 slug 不一定相同（例如 architectury → architectury-api），失败时用搜索兜底
            if (json is not System.Text.Json.Nodes.JsonArray { Count: > 0 })
            {
                var resolved = await _SearchProjectIdAsync(client, modId, loader);
                if (resolved is null) return null;
                url = $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(resolved)}/version?game_versions={gv}&loaders={ld}";
                json = await _GetJsonAsync(client, url);
            }

            if (json is not System.Text.Json.Nodes.JsonArray versions || versions.Count == 0)
                return null;

            var newest = versions
                .OrderByDescending(v => v?["date_published"]?.ToString() ?? "", StringComparer.Ordinal)
                .First();
            var files = newest?["files"] as System.Text.Json.Nodes.JsonArray;
            var file = files?.FirstOrDefault(f => f?["primary"]?.GetValue<bool>() == true) ?? files?.FirstOrDefault();
            if (file?["url"]?.ToString() is not { Length: > 0 } downloadUrl) return null;

            return (newest?["name"]?.ToString() ?? modId,
                newest?["version_number"]?.ToString() ?? "",
                file["filename"]?.ToString() ?? Path.GetFileName(downloadUrl),
                file["size"]?.GetValue<long>() ?? 0,
                downloadUrl);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    ///     按关键字搜索 Modrinth 项目，优先返回 slug 与 ModID 完全一致的条目。
    /// </summary>
    private static async Task<string?> _SearchProjectIdAsync(HttpClient client, string modId, string loader)
    {
        try
        {
            var query = Uri.EscapeDataString(modId);
            var facets = Uri.EscapeDataString($"[['project_type:mod'],['categories:{loader}']]".Replace('\'', '"'));
            var json = await _GetJsonAsync(client, $"https://api.modrinth.com/v2/search?query={query}&limit=8&facets={facets}");
            if (json?["hits"] is not System.Text.Json.Nodes.JsonArray hits || hits.Count == 0) return null;

            var exact = hits.FirstOrDefault(h =>
                string.Equals(h?["slug"]?.ToString(), modId, StringComparison.OrdinalIgnoreCase));
            var chosen = exact ?? hits[0];
            return chosen?["project_id"]?.ToString();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static async Task<System.Text.Json.Nodes.JsonNode?> _GetJsonAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        return System.Text.Json.Nodes.JsonNode.Parse(text);
    }

    #endregion

    #region 批量更新模组

    private async void BtnBatchUpdate_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            LabSelfCheck.Text = "该实例没有 mods 目录。";
            return;
        }

        var jars = Directory.GetFiles(folder, "*.jar");
        if (jars.Length == 0)
        {
            LabSelfCheck.Text = "mods 目录里没有 jar 文件。";
            return;
        }

        BtnBatchUpdate.IsEnabled = false;
        LabSelfCheck.Text = "正在向 Modrinth 查询可更新的模组……";
        try
        {
            var updates = await _FindUpdatesAsync(jars, instance);
            if (updates.Count == 0)
            {
                LabSelfCheck.Text = "没有发现可更新的模组。";
                return;
            }

            var list = string.Join("\n", updates.Take(12).Select(u =>
                $"  {u.Name}：{u.Current} → {u.Newest}（{u.FileName}，{_FormatSize(u.Size)}）"));
            var more = updates.Count > 12 ? $"\n  ……另有 {updates.Count - 12} 个" : "";
            if (ModMain.MyMsgBox(
                    $"将更新以下 {updates.Count} 个模组：\n\n{list}{more}\n\n旧版本会被移动到 PCL\\Backups\\ModsOld 而不是删除，可随时回滚。是否继续？",
                    "批量更新模组", "开始更新", "取消") != 1)
            {
                LabSelfCheck.Text = "已取消更新。";
                return;
            }

            var oldFolder = BackupRoot + @"ModsOld\" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + @"\";
            Directory.CreateDirectory(oldFolder);
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Plus/mod-updater");

            var ok = 0;
            var fail = 0;
            var builder = new StringBuilder();
            foreach (var update in updates)
            {
                try
                {
                    var target = Path.Combine(folder, update.FileName);
                    var oldPath = Path.Combine(folder, update.OldFile);

                    // 目标文件被别的模组占用时直接跳过，避免覆盖他人文件
                    if (File.Exists(target) &&
                        !string.Equals(target, oldPath, StringComparison.OrdinalIgnoreCase))
                    {
                        builder.AppendLine($"  · 目标同名文件已存在，跳过：{update.FileName}");
                        continue;
                    }

                    // 先下载到临时文件，成功后再替换，避免下载失败导致模组消失
                    var temp = target + ".pcltmp";
                    var bytes = await client.GetByteArrayAsync(update.Url);
                    await File.WriteAllBytesAsync(temp, bytes);

                    if (File.Exists(oldPath))
                    {
                        Directory.CreateDirectory(oldFolder);
                        File.Move(oldPath, Path.Combine(oldFolder, update.OldFile), true);
                    }

                    if (File.Exists(target)) File.Delete(target);
                    File.Move(temp, target);

                    ok++;
                    builder.AppendLine($"  ✓ {update.Name} → {update.Newest}");
                }
                catch (Exception ex)
                {
                    fail++;
                    builder.AppendLine($"  ✗ {update.Name}：{ex.GetType().Name}");
                    ModBase.Log(ex, $"[Instance] 更新模组失败：{update.Name}", ModBase.LogLevel.Debug);
                }
            }

            LabSelfCheck.Text = $"更新完成：成功 {ok} 个，失败 {fail} 个。旧版本已备份到 {oldFolder}\n{builder}";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 批量更新模组失败", ModBase.LogLevel.Debug);
            LabSelfCheck.Text = "更新失败：无法连接 Modrinth 或网络异常。\n" + ex.Message;
        }
        finally
        {
            BtnBatchUpdate.IsEnabled = true;
        }
    }

    private class ModUpdateEntry
    {
        public string Name { get; init; } = "";
        public string Current { get; init; } = "";
        public string Newest { get; init; } = "";
        public string OldFile { get; init; } = "";
        public string FileName { get; init; } = "";
        public long Size { get; init; }
        public string Url { get; init; } = "";
    }

    /// <summary>
    ///     查询所有可在 Modrinth 查到、且存在更新版本的模组。
    /// </summary>
    private static async Task<List<ModUpdateEntry>> _FindUpdatesAsync(string[] jars, McInstance instance)
    {
        var result = new List<ModUpdateEntry>();
        var gameVersion = instance.Info.vanilla.ToString();
        var loader = _DetectLoader(jars);

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Plus/mod-updater");

        using var gate = new SemaphoreSlim(4);
        var current = new List<(string File, string Version, string ProjectId)>();
        await Task.WhenAll(jars.Select(async jar =>
        {
            await gate.WaitAsync();
            try
            {
                string sha1;
                await using (var stream = File.OpenRead(jar))
                    sha1 = Convert.ToHexString(SHA1.HashData(stream)).ToLowerInvariant();
                var json = await _GetJsonAsync(client,
                    $"https://api.modrinth.com/v2/version_file/{sha1}?algorithm=sha1");
                if (json is null) return;
                var projectId = json["project_id"]?.ToString() ?? "";
                var version = json["version_number"]?.ToString() ?? "";
                if (projectId.Length == 0) return;
                lock (current) current.Add((Path.GetFileName(jar), version, projectId));
            }
            catch (Exception)
            {
                // 单个文件失败忽略
            }
            finally
            {
                gate.Release();
            }
        }));

        foreach (var (file, version, projectId) in current.Take(60))
        {
            try
            {
                var gv = Uri.EscapeDataString($"[\"{gameVersion}\"]");
                var ld = Uri.EscapeDataString($"[\"{loader}\"]");
                var json = await _GetJsonAsync(client,
                    $"https://api.modrinth.com/v2/project/{projectId}/version?game_versions={gv}&loaders={ld}");
                if (json is not System.Text.Json.Nodes.JsonArray { Count: > 0 } versions) continue;

                var newest = versions
                    .OrderByDescending(v => v?["date_published"]?.ToString() ?? "", StringComparer.Ordinal)
                    .First();
                var newestVersion = newest?["version_number"]?.ToString() ?? "";
                if (string.Equals(newestVersion, version, StringComparison.OrdinalIgnoreCase)) continue;

                var files = newest?["files"] as System.Text.Json.Nodes.JsonArray;
                var primary = files?.FirstOrDefault(f => f?["primary"]?.GetValue<bool>() == true) ?? files?.FirstOrDefault();
                if (primary?["url"]?.ToString() is not { Length: > 0 } url) continue;

                result.Add(new ModUpdateEntry
                {
                    Name = newest?["name"]?.ToString() ?? projectId,
                    Current = version,
                    Newest = newestVersion,
                    OldFile = file,
                    FileName = primary["filename"]?.ToString() ?? Path.GetFileName(url),
                    Size = primary["size"]?.GetValue<long>() ?? 0,
                    Url = url
                });
            }
            catch (Exception)
            {
                // 单个项目查询失败忽略
            }
        }

        return result;
    }

    #endregion

    #region 启动耗时

    private void BtnLaunchTime_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"logs\";
        if (!Directory.Exists(folder))
        {
            LabLaunchTime.Text = "该实例没有 logs 目录。";
            return;
        }

        try
        {
            var files = new DirectoryInfo(folder).GetFiles("*.log*")
                .Where(f => f.Length > 0)
                .OrderByDescending(f => f.LastWriteTime)
                .Take(12).ToList();
            if (files.Count == 0)
            {
                LabLaunchTime.Text = "没有可分析的日志文件。";
                return;
            }

            var timeRegex = new Regex(@"^\[(\d{2}):(\d{2}):(\d{2})\]");
            var builder = new StringBuilder();
            builder.AppendLine("估算启动耗时（日志首行 → Sound engine started）：");
            var counted = 0;

            foreach (var file in files)
            {
                try
                {
                    var lines = _ReadLogLines(file.FullName, 6000);
                    var start = -1;
                    var end = -1;
                    var startTime = 0;
                    var endTime = 0;

                    for (var i = 0; i < lines.Count; i++)
                    {
                        var match = timeRegex.Match(lines[i]);
                        if (!match.Success) continue;
                        var seconds = int.Parse(match.Groups[1].Value) * 3600 +
                                      int.Parse(match.Groups[2].Value) * 60 +
                                      int.Parse(match.Groups[3].Value);
                        if (start < 0)
                        {
                            start = i;
                            startTime = seconds;
                        }

                        if (!lines[i].Contains("Sound engine started", StringComparison.OrdinalIgnoreCase)) continue;
                        end = i;
                        endTime = seconds;
                        break;
                    }

                    if (start < 0 || end < 0) continue;
                    var duration = endTime - startTime;
                    if (duration < 0) duration += 86400; // 跨零点
                    counted++;
                    builder.AppendLine($"  {file.LastWriteTime:MM-dd HH:mm}  {duration,4} 秒  （{file.Name}）");
                }
                catch (Exception)
                {
                    // 日志被占用时跳过
                }
            }

            LabLaunchTime.Text = counted == 0
                ? "这些日志里没有找到「Sound engine started」标记，无法估算（可能启动未完成或日志被清理）。"
                : builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 统计启动耗时失败", ModBase.LogLevel.Debug);
            LabLaunchTime.Text = "统计失败，请查看日志。";
        }
    }

    #endregion

    /// <summary>
    ///     读取日志文本，自动处理 .gz 归档。
    /// </summary>
    private static List<string> _ReadLogLines(string path, int limit)
    {
        if (path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip);
            var lines = new List<string>();
            while (lines.Count < limit && reader.ReadLine() is { } line) lines.Add(line);
            return lines;
        }

        return File.ReadLines(path).Take(limit).ToList();
    }

    #region 模组图标墙

    private void BtnModIcons_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            LabModIcons.Text = "该实例没有 mods 目录。";
            return;
        }

        var jars = Directory.GetFiles(folder, "*.jar").OrderBy(f => f).Take(120).ToArray();
        if (jars.Length == 0)
        {
            LabModIcons.Text = "mods 目录里没有 jar 文件。";
            return;
        }

        PanModIcons.Children.Clear();
        LabModIcons.Text = "正在读取模组图标……";

        Task.Run(() =>
        {
            var icons = new List<(string Name, byte[]? Data)>();
            foreach (var jar in jars)
            {
                var name = Path.GetFileNameWithoutExtension(jar);
                byte[]? data = null;
                try
                {
                    using var archive = ZipFile.OpenRead(jar);
                    foreach (var candidate in new[] { "icon.png", "logo.png", "logo.jpg", "pack.png" })
                    {
                        var entry = archive.GetEntry(candidate);
                        if (entry is null) continue;
                        using var stream = entry.Open();
                        using var memory = new MemoryStream();
                        stream.CopyTo(memory);
                        data = memory.ToArray();
                        break;
                    }
                }
                catch (Exception)
                {
                    // 忽略无法读取的 jar
                }

                icons.Add((name, data));
            }

            ModBase.RunInUi(() =>
            {
                var withIcon = icons.Count(i => i.Data is not null);
                LabModIcons.Text = $"共 {icons.Count} 个模组，其中 {withIcon} 个带图标（无图标的显示名称首字）。";
                foreach (var (name, rawData) in icons.Take(60))
                {
                    var data = rawData;
                    var panel = new StackPanel { Width = 78, Margin = new Thickness(0, 0, 8, 12) };
                    if (data is not null)
                        try
                        {
                            var image = new BitmapImage();
                            image.BeginInit();
                            image.CacheOption = BitmapCacheOption.OnLoad;
                            image.StreamSource = new MemoryStream(data);
                            image.DecodePixelWidth = 48;
                            image.EndInit();
                            image.Freeze();
                            panel.Children.Add(new System.Windows.Controls.Image
                            {
                                Source = image,
                                Width = 48,
                                Height = 48,
                                Stretch = System.Windows.Media.Stretch.Uniform,
                                ToolTip = name
                            });
                        }
                        catch (Exception)
                        {
                            data = null;
                        }

                    if (data is null)
                        panel.Children.Add(new TextBlock
                        {
                            Text = name.Length > 0 ? name[..1] : "?",
                            Width = 48,
                            Height = 48,
                            FontSize = 22,
                            TextAlignment = TextAlignment.Center,
                            Opacity = 0.4,
                            ToolTip = name
                        });

                    panel.Children.Add(new TextBlock
                    {
                        Text = name,
                        FontSize = 10,
                        Opacity = 0.65,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        ToolTip = name
                    });
                    PanModIcons.Children.Add(panel);
                }
            });
        });
    }

    #endregion

    #region 模组依赖树

    private void BtnDepTree_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            LabSelfCheck.Text = "该实例没有 mods 目录。";
            return;
        }

        BtnDepTree.IsEnabled = false;
        LabSelfCheck.Text = "正在整理依赖关系……";
        Task.Run(() =>
        {
            try
            {
                var maps = new Dictionary<string, (List<string> Depends, string File)>(StringComparer.OrdinalIgnoreCase);
                foreach (var jar in Directory.GetFiles(folder, "*.jar"))
                {
                    var info = _ReadModInfo(jar);
                    if (string.IsNullOrWhiteSpace(info.Id)) continue;
                    maps[info.Id] = (_ReadModDependencies(jar), Path.GetFileName(jar));
                }

                var depended = new HashSet<string>(
                    maps.Values.SelectMany(v => v.Depends).Where(d => maps.ContainsKey(d)),
                    StringComparer.OrdinalIgnoreCase);
                var roots = maps.Keys.Where(k => !depended.Contains(k)).OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();

                var builder = new StringBuilder();
                builder.AppendLine($"共 {maps.Count} 个模组，{roots.Count} 个没有被其他模组依赖（作为根节点展示）：");

                var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                void Render(string id, int depth)
                {
                    if (depth > 4) return;
                    var prefix = new string(' ', depth * 2) + (depth == 0 ? "" : "└ ");
                    var marker = visited.Add(id) ? "" : "（已展开）";
                    builder.AppendLine($"{prefix}{id}{marker}");
                    if (marker.Length > 0) return;
                    if (!maps.TryGetValue(id, out var entry)) return;
                    foreach (var dep in entry.Depends.Where(d => maps.ContainsKey(d)).Distinct(StringComparer.OrdinalIgnoreCase))
                        Render(dep, depth + 1);
                }

                foreach (var root in roots.Take(20)) Render(root, 0);

                var missing = maps.Values.SelectMany(v => v.Depends)
                    .Where(d => !maps.ContainsKey(d) && !BuiltinModIds.Contains(d))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (missing.Count > 0)
                    builder.AppendLine($"\n未安装的前置：{string.Join("、", missing.Take(10))}");

                ModBase.RunInUi(() => LabSelfCheck.Text = builder.ToString());
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 生成依赖树失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() => LabSelfCheck.Text = "生成失败，请查看日志。");
            }
            finally
            {
                ModBase.RunInUi(() => BtnDepTree.IsEnabled = true);
            }
        });
    }

    #endregion

    #region 模组文件管理

    private static readonly (string Name, string Slug, string Folder, string Extension, string Hint)[] FileKinds =
    [
        ("Litematica 投影（.litematic）", "litematica", "schematics", ".litematic", "投影模组保存的建造图纸"),
        ("WorldEdit 结构（.schem）", "worldedit", "schematics", ".schem", "WorldEdit 导出的结构文件"),
        ("Figura 玩家模型", "figura", "figura/avatars", ".nbt", "玩家自定义模型与脚本"),
        ("CPM 玩家模型（.cpmmodel）", "custom-player-models", "custom/player_models", ".cpmmodel", "Customizable Player Models 模型"),
    ];

    private void _InitFileKinds()
    {
        if (ComboFileKind.Items.Count > 0) return;
        foreach (var kind in FileKinds)
            ComboFileKind.Items.Add(new MyComboBoxItem { Content = kind.Name });
        ComboFileKind.SelectedIndex = 0;
        ComboFileKind.SelectionChanged += (_, _) => _ScanKindFiles();
    }

    private (string Name, string Slug, string Folder, string Extension, string Hint) _CurrentKind =>
        FileKinds[Math.Clamp(ComboFileKind.SelectedIndex, 0, FileKinds.Length - 1)];

    private void BtnFileScan_Click(object sender, MouseButtonEventArgs e) => _ScanKindFiles();

    private void _ScanKindFiles()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            LabFileInfo.Text = "当前未选择实例。";
            return;
        }

        var kind = _CurrentKind;
        var folder = Path.Combine(instance.PathIndie, kind.Folder.Replace('/', '\\'));
        if (!Directory.Exists(folder))
        {
            LabFileInfo.Text = $"还没有 {kind.Name} 的目录（{kind.Folder}）。\n{kind.Hint}";
            return;
        }

        try
        {
            var all = Directory.GetFileSystemEntries(folder);
            var files = all.Where(x => x.EndsWith(kind.Extension, StringComparison.OrdinalIgnoreCase)).ToList();
            var size = files.Sum(f => new FileInfo(f).Length);
            var builder = new StringBuilder();
            builder.AppendLine($"{kind.Name}：{files.Count} 个，合计 {_FormatSize(size)}");
            builder.AppendLine($"目录：{folder}");
            foreach (var file in files.Take(12))
                builder.AppendLine($"  {Path.GetFileName(file)}  ({_FormatSize(new FileInfo(file).Length)})");
            if (files.Count > 12) builder.AppendLine($"  ……另有 {files.Count - 12} 个");

            var modsFolder = instance.PathIndie + @"mods\";
            var installed = Directory.Exists(modsFolder) &&
                            Directory.GetFiles(modsFolder, "*.jar")
                                .Any(jar => Path.GetFileName(jar)
                                    .Contains(kind.Slug.Split('-')[0], StringComparison.OrdinalIgnoreCase));
            builder.AppendLine(installed ? "对应模组：已安装" : "对应模组：未检测到（可点「安装对应模组」从 Modrinth 获取）");

            LabFileInfo.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 扫描模组文件失败", ModBase.LogLevel.Debug);
            LabFileInfo.Text = "扫描失败，请查看日志。";
        }
    }

    private void BtnFileOpen_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = Path.Combine(instance.PathIndie, _CurrentKind.Folder.Replace('/', '\\'));
        try
        {
            Directory.CreateDirectory(folder);
            ModBase.OpenExplorer(folder);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 打开模组文件目录失败", ModBase.LogLevel.Msgbox, userSummary: "打开目录失败");
        }
    }

    private async void BtnFileInstallMod_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var kind = _CurrentKind;
        var modsFolder = instance.PathIndie + @"mods\";
        Directory.CreateDirectory(modsFolder);
        BtnFileInstallMod.IsEnabled = false;
        LabFileInfo.Text = $"正在向 Modrinth 查询 {kind.Name} 对应的模组……";
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Plus/mod-files");
            var loader = _DetectLoader(Directory.GetFiles(modsFolder, "*.jar"));
            var found = await _ResolveModrinthVersionAsync(client, kind.Slug, instance.Info.vanilla.ToString(), loader);
            if (found is null)
            {
                LabFileInfo.Text = $"没有找到适配 {instance.Info.vanilla} / {loader} 的 {kind.Name} 版本。\n可到 Modrinth 项目页手动确认支持的版本。";
                return;
            }

            var (name, version, fileName, size, url) = found.Value;
            if (ModMain.MyMsgBox($"找到 {name} {version}\n文件：{fileName}（{_FormatSize(size)}）\n\n将下载到 mods 目录，是否继续？",
                    "安装对应模组", "下载安装", "取消") != 1)
            {
                LabFileInfo.Text = "已取消安装。";
                return;
            }

            var target = Path.Combine(modsFolder, fileName);
            if (!File.Exists(target))
            {
                var bytes = await client.GetByteArrayAsync(url);
                await File.WriteAllBytesAsync(target, bytes);
            }

            LabFileInfo.Text = $"已安装 {name} {version} → {fileName}\n重新启动游戏后生效。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 安装对应模组失败", ModBase.LogLevel.Debug);
            LabFileInfo.Text = "安装失败：无法连接 Modrinth 或网络异常。\n" + ex.Message;
        }
        finally
        {
            BtnFileInstallMod.IsEnabled = true;
        }
    }

    #endregion

    #region 投影与模型文件详情

    private void BtnFileDetail_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile(
            "投影与模型文件|*.litematic;*.schem;*.nbt;*.cpmmodel|全部文件|*.*",
            "选择要查看的文件");
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

        try
        {
            var info = new FileInfo(path);
            var builder = new StringBuilder();
            builder.AppendLine($"文件：{info.Name}");
            builder.AppendLine($"大小：{_FormatSize(info.Length)}　修改：{info.LastWriteTime:yyyy-MM-dd HH:mm}");

            var extension = Path.GetExtension(path).ToLowerInvariant();
            switch (extension)
            {
                case ".litematic":
                    _DescribeLitematic(path, builder);
                    break;
                case ".schem":
                    _DescribeSchematic(path, builder);
                    break;
                default:
                    _DescribeNbtModel(path, builder);
                    break;
            }

            LabFileInfo.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 读取文件详情失败", ModBase.LogLevel.Debug);
            LabFileInfo.Text = "读取失败：文件可能损坏、被占用，或不是标准 NBT 格式。";
        }
    }

    private static void _DescribeLitematic(string path, StringBuilder builder)
    {
        var root = ModNbt.ReadGzip(path) ?? ModNbt.ReadFile(path);
        if (root is null)
        {
            builder.AppendLine("无法解析：不是有效的 litematic（gzip NBT）。");
            return;
        }

        var meta = root.GetCompound("Metadata");
        var name = meta.GetString("Name");
        var author = meta.GetString("Author");
        if (!string.IsNullOrWhiteSpace(name)) builder.AppendLine($"投影名称：{name}");
        if (!string.IsNullOrWhiteSpace(author)) builder.AppendLine($"作者：{author}");

        var size = meta.GetCompound("EnclosingSize");
        if (size is not null)
            builder.AppendLine($"范围尺寸：X {size.GetInt("x")} × Y {size.GetInt("y")} × Z {size.GetInt("z")}（方块）");

        var totalBlocks = meta.GetLong("TotalBlocks");
        if (totalBlocks > 0) builder.AppendLine($"总方块数：{totalBlocks:N0}");
        var totalVolume = meta.GetLong("TotalVolume");
        if (totalVolume > 0) builder.AppendLine($"包围体积：{totalVolume:N0}");

        if (root.GetValueOrDefault("Regions") is Dictionary<string, object?> regions)
            builder.AppendLine($"区域数：{regions.Count}（{string.Join("、", regions.Keys.Take(6))}）");
    }

    private static void _DescribeSchematic(string path, StringBuilder builder)
    {
        var root = ModNbt.ReadFile(path);
        if (root is null)
        {
            builder.AppendLine("无法解析：不是有效的结构文件（NBT）。");
            return;
        }

        var schematic = root.GetCompound("Schematic") ?? root;
        var width = schematic.GetInt("Width", schematic.GetInt("WIDTH"));
        var height = schematic.GetInt("Height", schematic.GetInt("HEIGHT"));
        var length = schematic.GetInt("Length", schematic.GetInt("LENGTH"));
        if (width > 0 || height > 0 || length > 0)
            builder.AppendLine($"结构尺寸：{width} × {height} × {length}（方块）");
        else
            builder.AppendLine("未读到尺寸字段，可能是较新的 Sponge 结构格式。");

        if (schematic.GetString("Materials") is { } materials) builder.AppendLine($"材料表：{materials}");
        if (schematic.GetInt("DataVersion") is > 0 and var dataVersion)
            builder.AppendLine($"数据版本：{dataVersion}");
    }

    private static void _DescribeNbtModel(string path, StringBuilder builder)
    {
        var root = ModNbt.ReadFile(path);
        if (root is null)
        {
            builder.AppendLine("无法解析为 NBT（部分模型文件为其他格式，仅显示文件信息）。");
            return;
        }

        var keys = root.Keys.Take(12).ToList();
        builder.AppendLine($"顶层键：{string.Join("、", keys)}");
        foreach (var key in new[] { "name", "Name", "author", "Author", "version", "Version" })
        {
            var value = root.GetString(key);
            if (!string.IsNullOrWhiteSpace(value)) builder.AppendLine($"{key}：{value}");
        }
    }

    #endregion

    #region 从下载目录导入

    private void BtnFileImport_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

        var candidates = new List<string>();
        foreach (var folder in new[] { downloads, desktop }.Where(Directory.Exists))
            try
            {
                candidates.AddRange(Directory.EnumerateFiles(folder, "*.*", SearchOption.TopDirectoryOnly)
                    .Where(f => _FileKindOf(f) is not null)
                    .OrderByDescending(File.GetLastWriteTime));
            }
            catch (Exception)
            {
                // 目录无权限时跳过
            }

        if (candidates.Count == 0)
        {
            LabFileInfo.Text = "下载目录与桌面里没有找到 .litematic / .schem / .cpmmodel / .nbt 文件。";
            return;
        }

        var preview = string.Join("\n", candidates.Take(10).Select(f =>
            $"  {Path.GetFileName(f)} → {_FileKindOf(f)!.Value.Folder}"));
        if (ModMain.MyMsgBox(
                $"找到 {candidates.Count} 个可导入的文件：\n\n{preview}\n\n将把它们移动到当前实例的对应目录（不会删除原文件以外的内容）。是否继续？",
                "从下载目录导入", "导入", "取消") != 1)
            return;

        var ok = 0;
        var fail = 0;
        var builder = new StringBuilder();
        foreach (var file in candidates)
        {
            var kind = _FileKindOf(file);
            if (kind is null) continue;
            try
            {
                var targetFolder = Path.Combine(instance.PathIndie, kind.Value.Folder.Replace('/', '\\'));
                Directory.CreateDirectory(targetFolder);
                var target = Path.Combine(targetFolder, Path.GetFileName(file));
                if (File.Exists(target))
                {
                    builder.AppendLine($"  · 已存在，跳过：{Path.GetFileName(file)}");
                    continue;
                }

                File.Move(file, target);
                ok++;
                builder.AppendLine($"  ✓ {Path.GetFileName(file)} → {kind.Value.Folder}");
            }
            catch (Exception ex)
            {
                fail++;
                ModBase.Log(ex, $"[Instance] 导入文件失败：{file}", ModBase.LogLevel.Debug);
            }
        }

        LabFileInfo.Text = $"导入完成：成功 {ok} 个，失败 {fail} 个。\n{builder}";
    }

    /// <summary>
    ///     按扩展名判断文件应归入的目录。
    /// </summary>
    private static (string Name, string Folder)? _FileKindOf(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension switch
        {
            ".litematic" => ("Litematica 投影", "schematics"),
            ".schem" => ("WorldEdit 结构", "schematics"),
            ".cpmmodel" => ("CPM 模型", "custom/player_models"),
            ".nbt" => ("Figura 模型", "figura/avatars"),
            _ => null
        };
    }

    #endregion

    #region 投影方块统计

    private void BtnPaletteStats_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile("投影文件|*.litematic", "选择要统计的投影");
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            var root = ModNbt.ReadGzip(path) ?? ModNbt.ReadFile(path);
            if (root?.GetCompound("Regions") is not { } regions || regions.Count == 0)
            {
                LabFileInfo.Text = "无法解析该投影的 Regions 段。";
                return;
            }

            var counts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (var (regionName, value) in regions)
            {
                if (value is not Dictionary<string, object?> region) continue;
                if (region.GetValueOrDefault("BlockStatePalette") is not List<object?> palette) continue;
                if (region.GetValueOrDefault("BlockStates") is not long[] states) continue;

                var bits = Math.Max(2, (int)Math.Ceiling(Math.Log2(Math.Max(2, palette.Count))));
                var volume = (long)states.Length * 64 / bits;
                for (long i = 0; i < volume; i++)
                {
                    var index = (int)((states[(int)(i * bits >> 6)] >> (int)(i * bits & 63)) & ((1L << bits) - 1));
                    if (index >= palette.Count) continue;
                    if (palette[index] is not Dictionary<string, object?> entry) continue;
                    var name = entry.GetString("Name") ?? "unknown";
                    if (name is "minecraft:air" or "minecraft:cave_air" or "minecraft:void_air") continue;
                    counts[name] = counts.GetValueOrDefault(name) + 1;
                    total++;
                }
            }

            if (total == 0)
            {
                LabFileInfo.Text = "统计结果为空（可能全为空气或格式不受支持）。";
                return;
            }

            var top = counts.OrderByDescending(kv => kv.Value).Take(15).ToList();
            var builder = new StringBuilder();
            builder.AppendLine($"{Path.GetFileName(path)}：非空气方块 {total:N0} 个，共 {counts.Count} 种。");
            foreach (var (name, count) in top)
            {
                var share = count / (double)total;
                var bars = new string('█', Math.Max(1, (int)Math.Round(share * 20)));
                builder.AppendLine($"  {name,-34} {count,9:N0}  {share,6:P1} {bars}");
            }

            LabFileInfo.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 统计投影方块失败", ModBase.LogLevel.Debug);
            LabFileInfo.Text = "统计失败：文件可能损坏或格式不兼容。";
        }
    }

    #endregion

    #region 按日期归档

    private void BtnArchiveModels_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var kind = _CurrentKind;
        var folder = Path.Combine(instance.PathIndie, kind.Folder.Replace('/', '\\'));
        if (!Directory.Exists(folder))
        {
            LabFileInfo.Text = $"没有 {kind.Name} 的目录。";
            return;
        }

        var files = Directory.GetFiles(folder, "*" + kind.Extension, SearchOption.TopDirectoryOnly);
        if (files.Length == 0)
        {
            LabFileInfo.Text = "该目录下没有可归档的文件。";
            return;
        }

        if (ModMain.MyMsgBox($"将把 {files.Length} 个文件按修改时间移入「年-月」子目录，便于整理。\n是否继续？",
                "按日期归档", "开始归档", "取消") != 1)
            return;

        var moved = 0;
        foreach (var file in files)
            try
            {
                var sub = Directory.GetLastWriteTime(file).ToString("yyyy-MM");
                var targetDir = Path.Combine(folder, sub);
                Directory.CreateDirectory(targetDir);
                var target = Path.Combine(targetDir, Path.GetFileName(file));
                if (File.Exists(target)) continue;
                File.Move(file, target);
                moved++;
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, $"[Instance] 归档文件失败：{file}", ModBase.LogLevel.Debug);
            }

        LabFileInfo.Text = $"已归档 {moved} 个文件到「年-月」子目录。";
        _ScanKindFiles();
    }

    #endregion

    #region 结构转投影（实验性）

    private void BtnConvertSchem_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile("结构文件|*.schem", "选择要转换的 .schem 结构");
        if (string.IsNullOrWhiteSpace(path)) return;

        if (ModMain.MyMsgBox(
                "该功能会把 Sponge 结构（.schem）转换为 Litematica 投影（.litematic）。\n\n" +
                "· 仅搬运方块状态，不含实体与方块实体数据；\n" +
                "· 单边尺寸上限 128 格；\n" +
                "· 转换结果请在游戏内实际加载确认后再使用。\n\n是否继续？",
                "结构转投影（实验）", "继续转换", "取消") != 1)
            return;

        try
        {
            var root = ModNbt.ReadFile(path);
            var schematic = root?.GetCompound("Schematic") ?? root;
            if (schematic is null)
            {
                LabFileInfo.Text = "无法解析该结构文件。";
                return;
            }

            var width = schematic.GetInt("Width", schematic.GetInt("WIDTH"));
            var height = schematic.GetInt("Height", schematic.GetInt("HEIGHT"));
            var length = schematic.GetInt("Length", schematic.GetInt("LENGTH"));
            if (width <= 0 || height <= 0 || length <= 0)
            {
                LabFileInfo.Text = "未能读取结构尺寸，可能是暂不支持的格式版本。";
                return;
            }

            if (width > 128 || height > 128 || length > 128)
            {
                LabFileInfo.Text = $"尺寸 {width}×{height}×{length} 超过 128 的单边上限，已中止。";
                return;
            }

            if (schematic.GetValueOrDefault("BlockData") is not byte[] blockData)
            {
                LabFileInfo.Text = "该结构缺少 BlockData 字段，无法转换。";
                return;
            }

            // 解析调色板：索引 → 方块状态字符串
            var paletteMap = new Dictionary<int, string>();
            if (schematic.GetCompound("Palette") is { } palette)
                foreach (var (state, value) in palette)
                    if (value is int index) paletteMap[index] = state;
            if (paletteMap.Count == 0)
            {
                LabFileInfo.Text = "调色板为空，无法转换。";
                return;
            }

            // 解码可变长整数序列
            var volume = width * height * length;
            var indices = new int[volume];
            var cursor = 0;
            var reader = new System.IO.MemoryStream(blockData);
            for (var i = 0; i < volume; i++)
            {
                var value = 0;
                var shift = 0;
                while (true)
                {
                    var b = reader.ReadByte();
                    if (b < 0) throw new InvalidDataException("BlockData 长度不足");
                    value |= (b & 0x7F) << shift;
                    if ((b & 0x80) == 0) break;
                    shift += 7;
                    if (shift > 35) throw new InvalidDataException("BlockData 编码异常");
                }

                indices[i] = value;
                cursor++;
            }

            // 统计实际用到的方块状态，生成新调色板
            var used = indices.Distinct().OrderBy(i => i).ToList();
            var stateList = new List<string>();
            var remap = new Dictionary<int, int>();
            foreach (var index in used)
            {
                remap[index] = stateList.Count;
                stateList.Add(paletteMap.GetValueOrDefault(index, "minecraft:air"));
            }

            var bits = _BitsForPalette(stateList.Count);
            var words = new long[(volume * (long)bits + 63) / 64];
            for (var i = 0; i < volume; i++)
            {
                var value = (long)remap[indices[i]];
                var bitIndex = (long)i * bits;
                var word = (int)(bitIndex >> 6);
                var offset = (int)(bitIndex & 63);
                words[word] |= value << offset;
                if (offset + bits > 64)
                    words[word + 1] |= value >> (64 - offset); // 跨字时把高位写入下一个字
            }

            // 输出 litematic
            var output = Path.ChangeExtension(path, ".litematic");
            if (File.Exists(output)) output = Path.ChangeExtension(path, $"-{DateTime.Now:HHmmss}.litematic");
            _WriteLitematic(output, Path.GetFileNameWithoutExtension(path), width, height, length, stateList, words,
                volume);

            // 回读校验
            var check = ModNbt.ReadGzip(output);
            var region = check?.GetCompound("Regions")?.GetCompound("Main");
            var ok = region?.GetValueOrDefault("BlockStatePalette") is List<object?> p && p.Count == stateList.Count &&
                     region?.GetValueOrDefault("BlockStates") is long[] w && w.Length == words.Length;
            LabFileInfo.Text = ok
                ? $"已生成：{output}\n方块状态 {stateList.Count} 种，BlockStates 长度 {words.Length}，回读校验通过。"
                : $"已生成 {output}，但回读校验未通过，请勿直接依赖该文件。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 结构转投影失败", ModBase.LogLevel.Debug);
            LabFileInfo.Text = "转换失败：" + ex.Message;
        }
    }

    /// <summary>
    ///     与 Litematica 一致的位宽计算：2 起步，按调色板大小向上取整的 log2。
    ///     跨字的值由写入端拆分到相邻两个 long，读取端按同一公式重组。
    /// </summary>
    private static int _BitsForPalette(int count)
    {
        return Math.Max(2, (int)Math.Ceiling(Math.Log2(Math.Max(2, count))));
    }

    private static void _WriteLitematic(string output, string name, int width, int height, int length,
        List<string> states, long[] words, int volume)
    {
        using var file = File.Create(output);
        using var gzip = new GZipStream(file, CompressionLevel.Optimal);
        using var writer = new BinaryWriter(gzip);

        void WriteTagHeader(byte type, string tagName)
        {
            writer.Write(type);
            var bytes = Encoding.UTF8.GetBytes(tagName);
            writer.Write((byte)(bytes.Length >> 8));
            writer.Write((byte)(bytes.Length & 0xFF));
            writer.Write(bytes);
        }

        void WriteInt(string tagName, int value)
        {
            WriteTagHeader(3, tagName);
            WriteBigEndianInt(value);
        }

        void WriteBigEndianInt(int value)
        {
            writer.Write((byte)(value >> 24));
            writer.Write((byte)((value >> 16) & 0xFF));
            writer.Write((byte)((value >> 8) & 0xFF));
            writer.Write((byte)(value & 0xFF));
        }

        void WriteString(string tagName, string value)
        {
            WriteTagHeader(8, tagName);
            var bytes = Encoding.UTF8.GetBytes(value);
            writer.Write((byte)(bytes.Length >> 8));
            writer.Write((byte)(bytes.Length & 0xFF));
            writer.Write(bytes);
        }

        // 根标签
        writer.Write((byte)10);
        writer.Write((byte)0);
        writer.Write((byte)0);

        WriteInt("MinecraftDataVersion", 3465);
        WriteInt("Version", 6);

        // Metadata
        WriteTagHeader(10, "Metadata");
        WriteString("Name", name);
        WriteString("Author", "PCL+");
        WriteString("Description", "由 PCL+ 从 .schem 转换");
        WriteTagHeader(10, "EnclosingSize");
        WriteInt("x", width);
        WriteInt("y", height);
        WriteInt("z", length);
        writer.Write((byte)0);
        WriteInt("TotalBlocks", volume);
        WriteInt("TotalVolume", volume);
        WriteInt("RegionCount", 1);
        writer.Write((byte)0);

        // Regions
        WriteTagHeader(10, "Regions");
        WriteTagHeader(10, "Main");
        WriteTagHeader(10, "Position");
        WriteInt("x", 0);
        WriteInt("y", 0);
        WriteInt("z", 0);
        writer.Write((byte)0);
        WriteTagHeader(10, "Size");
        WriteInt("x", width);
        WriteInt("y", height);
        WriteInt("z", length);
        writer.Write((byte)0);

        // BlockStatePalette：列表，元素为 compound
        WriteTagHeader(9, "BlockStatePalette");
        writer.Write((byte)10);
        WriteBigEndianInt(states.Count);
        foreach (var state in states)
        {
            var bracket = state.IndexOf('[');
            var blockName = bracket > 0 ? state[..bracket] : state;
            WriteString("Name", blockName);
            WriteTagHeader(10, "Properties");
            if (bracket > 0)
            {
                var inner = state[(bracket + 1)..].TrimEnd(']');
                foreach (var pair in inner.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    var kv = pair.Split('=', 2);
                    if (kv.Length == 2) WriteString(kv[0].Trim(), kv[1].Trim());
                }
            }

            writer.Write((byte)0);
            writer.Write((byte)0);
        }

        // BlockStates：长整型数组
        WriteTagHeader(12, "BlockStates");
        WriteBigEndianInt(words.Length);
        foreach (var word in words)
        {
            writer.Write((byte)(word >> 56));
            writer.Write((byte)((word >> 48) & 0xFF));
            writer.Write((byte)((word >> 40) & 0xFF));
            writer.Write((byte)((word >> 32) & 0xFF));
            writer.Write((byte)((word >> 24) & 0xFF));
            writer.Write((byte)((word >> 16) & 0xFF));
            writer.Write((byte)((word >> 8) & 0xFF));
            writer.Write((byte)(word & 0xFF));
        }

        writer.Write((byte)0); // Regions 结束
        writer.Write((byte)0); // 根结束
    }

    #endregion

    #region 截图墙

    private void BtnShotWall_Click(object sender, MouseButtonEventArgs e)
    {
        if (_shotFolder is null || _shotFiles.Length == 0)
        {
            _RefreshShots();
            if (_shotFolder is null || _shotFiles.Length == 0)
            {
                HintService.Hint("没有可显示的截图。", HintType.Warning);
                return;
            }
        }

        PanShots.Children.Clear();
        foreach (var shot in _shotFiles.OrderByDescending(File.GetLastWriteTime).Take(60))
        {
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 120;
                image.UriSource = new Uri(shot);
                image.EndInit();
                image.Freeze();

                var panel = new StackPanel { Width = 124, Margin = new Thickness(0, 0, 8, 10) };
                var thumb = new System.Windows.Controls.Image
                {
                    Source = image,
                    Width = 120,
                    Height = 68,
                    Stretch = System.Windows.Media.Stretch.UniformToFill,
                    ToolTip = Path.GetFileName(shot)
                };
                thumb.MouseLeftButtonUp += (_, _) =>
                {
                    Clipboard.SetText(shot);
                    HintService.Hint("已复制截图路径，可直接粘贴到资源管理器。", HintType.Success);
                };
                panel.Children.Add(thumb);
                panel.Children.Add(new TextBlock
                {
                    Text = Path.GetFileName(shot),
                    FontSize = 10,
                    Opacity = 0.6,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                PanShots.Children.Add(panel);
            }
            catch (Exception)
            {
                // 单张损坏跳过
            }
        }

        HintService.Hint("点击任意缩略图可复制该截图的完整路径。", HintType.Info);
    }

    #endregion

    #region JVM 参数解释

    private static readonly (string Key, string Description)[] JvmDictionary =
    [
        ("-Xmx", "最大堆内存，例如 -Xmx4G 表示最多用 4GB"),
        ("-Xms", "初始堆内存，建议与 -Xmx 相同以避免运行期扩容"),
        ("-Xmn", "新生代大小，G1 下不建议手动指定"),
        ("-XX:+UseG1GC", "使用 G1 垃圾回收器（Java 9+ 默认）"),
        ("-XX:+UseZGC", "使用 ZGC，需要 Java 17+，暂停极短但占用内存偏高"),
        ("-XX:+UseParallelGC", "使用并行回收器，适合低配机器"),
        ("-XX:+UseSerialGC", "串行回收器，仅建议极小内存或单核环境"),
        ("-XX:MaxGCPauseMillis", "G1 目标停顿时间（毫秒），越小越平滑但更耗 CPU"),
        ("-XX:+ParallelRefProcEnabled", "并行处理引用，缩短 GC 停顿"),
        ("-XX:+AlwaysPreTouch", "启动时预触碰堆内存，减少运行期缺页，代价是启动变慢"),
        ("-XX:+DisableExplicitGC", "忽略代码中的 System.gc() 调用"),
        ("-XX:-OmitStackTraceInFastThrow", "不省略重复异常的堆栈，便于排查"),
        ("-XX:+UseAdaptiveSizePolicy", "允许 JVM 动态调整堆各代比例"),
        ("-XX:G1NewSizePercent", "新生代占堆的最小百分比"),
        ("-XX:G1MaxNewSizePercent", "新生代占堆的最大百分比"),
        ("-XX:InitiatingHeapOccupancyPercent", "堆占用达到该比例时启动并发标记"),
        ("-XX:G1HeapRegionSize", "G1 区域大小，通常 8M 或 16M"),
        ("-XX:+PerfDisableSharedMem", "关闭 perf 共享内存，避免磁盘 IO 卡顿"),
        ("-XX:MaxTenuringThreshold", "对象晋升老年代的年龄阈值"),
        ("-XX:SurvivorRatio", "Eden 与 Survivor 的比例"),
        ("-XX:+UnlockExperimentalVMOptions", "解锁实验性参数，部分参数需要它才能生效"),
        ("-Dlog4j2.formatMsgNoLookups=true", "缓解 Log4Shell 漏洞，老版本必加"),
        ("-Dfml.ignoreInvalidMinecraftCertificates", "忽略 Forge 的证书校验问题"),
        ("-Dfml.ignorePatchDiscrepancies", "忽略 Forge 的补丁版本差异"),
        ("-Djava.awt.headless=true", "无界面模式，服务端常用"),
        ("-XX:+HeapDumpOnOutOfMemoryError", "内存溢出时导出堆快照便于分析"),
    ];

    private void BtnExplainJvm_Click(object sender, MouseButtonEventArgs e)
    {
        var input = TextJvmExplain.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(input))
        {
            HintService.Hint("请先粘贴一段 JVM 参数。", HintType.Error);
            return;
        }

        var tokens = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var builder = new StringBuilder();
        var unknown = 0;
        foreach (var token in tokens)
        {
            var match = JvmDictionary.FirstOrDefault(d => token.StartsWith(d.Key, StringComparison.Ordinal));
            if (match.Key is null)
            {
                unknown++;
                builder.AppendLine($"  {token}");
                builder.AppendLine("    （词典未收录，可查 Oracle/OpenJDK 官方文档）");
                continue;
            }

            builder.AppendLine($"  {token}");
            builder.AppendLine($"    {match.Description}");
        }

        builder.AppendLine();
        builder.AppendLine($"共 {tokens.Length} 条参数，其中 {unknown} 条未收录。");
        LabJvmExplain.Text = builder.ToString();
    }

    #endregion

    #region 服务器 MOTD

    private void BtnMotdPreview_Click(object sender, MouseButtonEventArgs e) => _RenderMotd();

    private void _RenderMotd()
    {
        PanMotdPreview.Children.Clear();
        foreach (var line in new[] { TextMotd1.Text, TextMotd2.Text })
        {
            var block = new TextBlock
            {
                FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap
            };
            _AppendColoredText(block, line ?? "");
            PanMotdPreview.Children.Add(block);
        }
    }

    /// <summary>
    ///     按 § 颜色代码把文本拆成多个 Run，实现预览着色。
    /// </summary>
    private static void _AppendColoredText(TextBlock block, string text)
    {
        var color = System.Windows.Media.Color.FromRgb(255, 255, 255);
        var buffer = new StringBuilder();

        void Flush()
        {
            if (buffer.Length == 0) return;
            block.Inlines.Add(new System.Windows.Documents.Run(buffer.ToString())
            {
                Foreground = new System.Windows.Media.SolidColorBrush(color)
            });
            buffer.Clear();
        }

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '§' && i + 1 < text.Length)
            {
                var code = char.ToLowerInvariant(text[i + 1]);
                if (_MinecraftColors.TryGetValue(code, out var mapped))
                {
                    Flush();
                    color = mapped;
                    i++;
                    continue;
                }
            }

            buffer.Append(text[i]);
        }

        Flush();
        if (block.Inlines.Count == 0) block.Inlines.Add(new System.Windows.Documents.Run(" "));
    }

    private static readonly Dictionary<char, System.Windows.Media.Color> _MinecraftColors = new()
    {
        ['0'] = System.Windows.Media.Color.FromRgb(0, 0, 0),
        ['1'] = System.Windows.Media.Color.FromRgb(0, 0, 170),
        ['2'] = System.Windows.Media.Color.FromRgb(0, 170, 0),
        ['3'] = System.Windows.Media.Color.FromRgb(0, 170, 170),
        ['4'] = System.Windows.Media.Color.FromRgb(170, 0, 0),
        ['5'] = System.Windows.Media.Color.FromRgb(170, 0, 170),
        ['6'] = System.Windows.Media.Color.FromRgb(255, 170, 0),
        ['7'] = System.Windows.Media.Color.FromRgb(170, 170, 170),
        ['8'] = System.Windows.Media.Color.FromRgb(85, 85, 85),
        ['9'] = System.Windows.Media.Color.FromRgb(85, 85, 255),
        ['a'] = System.Windows.Media.Color.FromRgb(85, 255, 85),
        ['b'] = System.Windows.Media.Color.FromRgb(85, 255, 255),
        ['c'] = System.Windows.Media.Color.FromRgb(255, 85, 85),
        ['d'] = System.Windows.Media.Color.FromRgb(255, 85, 255),
        ['e'] = System.Windows.Media.Color.FromRgb(255, 255, 85),
        ['f'] = System.Windows.Media.Color.FromRgb(255, 255, 255),
    };

    private void BtnMotdCopy_Click(object sender, MouseButtonEventArgs e)
    {
        _RenderMotd();
        var first = (TextMotd1.Text ?? "").Replace("\\", "\\\\");
        var second = (TextMotd2.Text ?? "").Replace("\\", "\\\\");
        var value = $"motd={first}\\n{second}";
        Clipboard.SetText(value);
        LabMotd.Text = "已复制到剪贴板：\n" + value + "\n\n粘贴到 server.properties 的同一行即可（\\n 表示换行，§ 为颜色代码）。";
        HintService.Hint("已复制 motd 配置。", HintType.Success);
    }

    #endregion

    #region 服务器管理+

    private async void BtnServerPingAll_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var path = instance.PathIndie + "servers.dat";
        if (!File.Exists(path))
        {
            LabServerList.Text = "没有找到 servers.dat（该实例还没添加过服务器）。";
            return;
        }

        BtnServerPingAll.IsEnabled = false;
        LabServerList.Text = "正在读取服务器列表并测试延迟……";
        try
        {
            var servers = _ReadServersDat(path);
            if (servers.Count == 0)
            {
                LabServerList.Text = "servers.dat 中没有可解析的条目。";
                return;
            }

            var results = new List<(string Name, string Ip, long Ms)>();
            foreach (var (name, ip) in servers)
            {
                var host = ip;
                var port = 25565;
                var colon = ip.LastIndexOf(':');
                if (colon > 0 && int.TryParse(ip[(colon + 1)..], out var parsed)) 
                {
                    host = ip[..colon];
                    port = parsed;
                }

                var ms = await _PingTcpAsync(host, port, 2500);
                results.Add((name, ip, ms));
            }

            var builder = new StringBuilder();
            builder.AppendLine($"共 {servers.Count} 个服务器（按延迟排序）：");
            foreach (var (name, ip, ms) in results.OrderBy(r => r.Ms < 0 ? long.MaxValue : r.Ms))
                builder.AppendLine($"  {(ms < 0 ? "超时" : $"{ms} ms"),-8} {name,-24} {ip}");

            LabServerList.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 测试服务器延迟失败", ModBase.LogLevel.Debug);
            LabServerList.Text = "测试失败，请查看日志。";
        }
        finally
        {
            BtnServerPingAll.IsEnabled = true;
        }
    }

    private static async Task<long> _PingTcpAsync(string host, int port, int timeoutMs)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var client = new TcpClient();
            var connect = client.ConnectAsync(host, port);
            var completed = await Task.WhenAny(connect, Task.Delay(timeoutMs));
            if (completed != connect) return -1;
            await connect;
            watch.Stop();
            return watch.ElapsedMilliseconds;
        }
        catch (Exception)
        {
            return -1;
        }
    }

    #endregion

    #region 数据包管理+

    private void BtnDatapacks_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var saves = Path.Combine(instance.PathIndie, "saves");
        if (!Directory.Exists(saves))
        {
            LabDatapacks.Text = "该实例没有 saves 目录。";
            return;
        }

        BtnDatapacks.IsEnabled = false;
        LabDatapacks.Text = "正在扫描数据包……";
        Task.Run(() =>
        {
            string result;
            try
            {
                var builder = new StringBuilder();
                var total = 0;
                foreach (var world in Directory.GetDirectories(saves))
                {
                    var folder = Path.Combine(world, "datapacks");
                    if (!Directory.Exists(folder)) continue;
                    var packs = Directory.GetFiles(folder, "*.zip").Concat(Directory.GetDirectories(folder)).ToList();
                    if (packs.Count == 0) continue;

                    builder.AppendLine($"{Path.GetFileName(world)}：{packs.Count} 个数据包");
                    foreach (var pack in packs)
                    {
                        var name = Path.GetFileName(pack);
                        var format = _ReadPackFormatOf(pack);
                        var note = format < 0 ? "无法读取 pack.mcmeta" : $"pack_format = {format}";
                        builder.AppendLine($"  {name}（{note}）");
                        total++;
                    }
                }

                result = total == 0
                    ? "所有存档里都没有 datapacks 目录或数据包。"
                    : $"共 {total} 个数据包：\n{builder}";
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 扫描数据包失败", ModBase.LogLevel.Debug);
                result = "扫描失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                LabDatapacks.Text = result;
                BtnDatapacks.IsEnabled = true;
            });
        });
    }

    private static int _ReadPackFormatOf(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                var meta = Path.Combine(path, "pack.mcmeta");
                return File.Exists(meta) ? _ReadFormatFromText(File.ReadAllText(meta)) : -1;
            }

            using var archive = ZipFile.OpenRead(path);
            var entry = archive.GetEntry("pack.mcmeta");
            if (entry is null) return -1;
            using var reader = new StreamReader(entry.Open());
            return _ReadFormatFromText(reader.ReadToEnd());
        }
        catch (Exception)
        {
            return -1;
        }
    }

    private static int _ReadFormatFromText(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            if (!document.RootElement.TryGetProperty("pack", out var pack)) return -1;
            if (pack.TryGetProperty("pack_format", out var legacy) && legacy.TryGetInt32(out var value)) return value;
            if (pack.TryGetProperty("min_format", out var minFormat))
                return minFormat.ValueKind == JsonValueKind.Array ? minFormat[0].GetInt32() : minFormat.GetInt32();
            return -1;
        }
        catch (JsonException)
        {
            return -1;
        }
    }

    #endregion

    #region 联机辅助+

    private void BtnLanInfo_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var builder = new StringBuilder();
            builder.AppendLine("本机地址：");
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                foreach (var address in ni.GetIPProperties().UnicastAddresses)
                {
                    if (address.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                    builder.AppendLine($"  {address.Address}  （{ni.Name}）");
                }
            }

            var occupied = _IsPortInUse(25565);
            builder.AppendLine();
            builder.AppendLine(occupied
                ? "端口 25565：已被占用（可能已有游戏在开房）"
                : "端口 25565：空闲，可以开房");

            LabLan.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 检测本机网络失败", ModBase.LogLevel.Debug);
            LabLan.Text = "检测失败，请查看日志。";
        }
    }

    private static bool _IsPortInUse(int port)
    {
        try
        {
            var listeners = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties()
                .GetActiveTcpListeners();
            return listeners.Any(endpoint => endpoint.Port == port);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void BtnCopyLocal_Click(object sender, MouseButtonEventArgs e)
    {
        Clipboard.SetText("localhost:25565");
        HintService.Hint("已复制 localhost:25565", HintType.Success);
    }

    #endregion

    #region 外观快捷设置+

    private void BtnThemeLight_Click(object sender, MouseButtonEventArgs e) => _SetColorMode(ColorMode.Light);
    private void BtnThemeDark_Click(object sender, MouseButtonEventArgs e) => _SetColorMode(ColorMode.Dark);
    private void BtnThemeSystem_Click(object sender, MouseButtonEventArgs e) => _SetColorMode(ColorMode.System);

    private void _SetColorMode(ColorMode mode)
    {
        try
        {
            Config.Preference.Theme.ColorMode = mode;
            LabTheme.Text = $"已切换为：{(mode == ColorMode.Light ? "浅色" : mode == ColorMode.Dark ? "深色" : "跟随系统")}";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 切换明暗模式失败", ModBase.LogLevel.Debug);
        }
    }

    private bool _suppressThemeWrite;

    private void SliderOpacityQuick_Change(object sender, bool user)
    {
        if (_suppressThemeWrite || !user || ModAnimation.AniControlEnabled != 0) return;
        try
        {
            var value = Math.Clamp(SliderOpacityQuick.Value, 100, 600);
            Config.Preference.Theme.WindowOpacity = value;
            LabTheme.Text = $"窗口透明度：{value / 10d:F0}%";
        }
        catch (Exception)
        {
            // 忽略写入失败
        }
    }

    #endregion

    /// <summary>
    ///     依据崩溃报告文本匹配常见成因，给出中文说明与建议。
    /// </summary>
    private static List<string> _DiagnoseCrash(string text)
    {
        var rules = new (string Key, string Advice)[]
        {
            ("OutOfMemoryError", "内存不足：调大 -Xmx，或减少模组数量、视距与资源包"),
            ("Missing or unsupported mandatory dependencies", "缺少必需的前置模组：用「检查依赖缺失」定位后补齐"),
            ("Duplicate mods", "存在重复模组（同一模组多版本共存）：删除多余版本"),
            ("duplicate mod", "存在重复模组（同一模组多版本共存）：删除多余版本"),
            ("NoSuchMethodError", "模组与游戏版本不匹配（调用了不存在的 API）：核对模组支持的版本区间"),
            ("NoClassDefFoundError", "缺少类定义：通常是前置模组缺失或版本不匹配"),
            ("UnsupportedClassVersionError", "Java 版本不匹配：游戏与模组要求的 Java 版本与当前不一致"),
            ("StackOverflowError", "递归过深：常见于模组间循环调用或数据包配置错误"),
            ("java.lang.OutOfMemoryError: Metaspace", "元空间不足：调大 -XX:MaxMetaspaceSize"),
            ("OptiFine", "报告中提到 OptiFine：与部分光影/模组存在兼容问题，尝试移除后复现"),
            ("Mixin apply failed", "Mixin 注入失败：模组之间冲突，检查最近安装的模组"),
            ("GLFW error", "OpenGL/显卡驱动问题：更新显卡驱动，或检查是否缺少 OpenGL 支持"),
            ("Ticking entity", "某个实体在 tick 时崩溃：报告中的实体类型即为线索"),
            ("Ticking block entity", "某个方块实体在 tick 时崩溃：检查附近机器/容器类模组"),
            ("Ticking memory connection", "网络包处理时崩溃：常见于服务端插件或联机模组"),
            ("Exception in server tick loop", "服务端主循环崩溃：查看该段正上方的第一条异常"),
            ("ZipException", "压缩包损坏：某个 jar 或资源包下载不完整"),
            ("Invalid or corrupted", "文件损坏：校验游戏文件完整性"),
            ("Failed to download", "依赖下载失败：检查网络或用镜像源重试"),
            ("Could not find required", "缺少必需资源：重新补全资源文件"),
        };

        var hits = new List<string>();
        foreach (var (key, advice) in rules)
            if (text.Contains(key, StringComparison.OrdinalIgnoreCase) && !hits.Contains(advice))
                hits.Add(advice);
        return hits.Take(5).ToList();
    }

    #region 启动器设置备份

    private void BtnBackupConfig_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var config = ModBase.exePath + @"PCL\config.v1.yml";
            if (!File.Exists(config))
            {
                LabConfigBackup.Text = "还没有生成配置文件（修改过任意设置后才会创建）。";
                return;
            }

            Directory.CreateDirectory(BackupRoot);
            var output = BackupRoot + "launcher-config-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip";
            using (var archive = ZipFile.Open(output, ZipArchiveMode.Create))
                archive.CreateEntryFromFile(config, "config.v1.yml");

            LabConfigBackup.Text = $"已备份：{output}\n（仅含 config.v1.yml，不含账号与实例）";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 备份启动器设置失败", ModBase.LogLevel.Msgbox, userSummary: "备份启动器设置失败");
        }
    }

    private void BtnRestoreConfig_Click(object sender, MouseButtonEventArgs e)
    {
        Directory.CreateDirectory(BackupRoot);
        var path = PCL.Core.UI.SystemDialogs.SelectFile("设置备份|*.zip", "选择要还原的设置备份");
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

        if (ModMain.MyMsgBox(
                "还原会用备份中的 config.v1.yml 覆盖当前设置。\n\n" +
                "注意：还原后请立刻重启启动器，期间不要修改任何设置——" +
                "启动器内存里仍是旧配置，一旦触发保存就会把还原结果覆盖掉。\n\n" +
                "建议先点「备份启动器设置」留一份当前配置。是否继续？",
                "还原设置", "覆盖还原", "取消") != 1)
            return;

        try
        {
            var targetFolder = ModBase.exePath + @"PCL\";
            Directory.CreateDirectory(targetFolder);
            using var archive = ZipFile.OpenRead(path);
            var entry = archive.GetEntry("config.v1.yml");
            if (entry is null)
            {
                LabConfigBackup.Text = "该压缩包里没有 config.v1.yml，可能不是设置备份。";
                return;
            }

            var target = Path.Combine(targetFolder, "config.v1.yml");
            if (File.Exists(target)) File.Copy(target, target + ".bak", true);
            entry.ExtractToFile(target, true);
            LabConfigBackup.Text = "已还原设置，原配置另存为 config.v1.yml.bak。重启启动器后全部生效。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 还原启动器设置失败", ModBase.LogLevel.Msgbox, userSummary: "还原启动器设置失败");
        }
    }

    #endregion

    #region 开服文件生成

    private string _ServerFolder()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        var baseFolder = instance is not null ? instance.PathIndie : ModBase.exePath;
        return Path.Combine(baseFolder, "server");
    }

    private void BtnGenServer_Click(object sender, MouseButtonEventArgs e)
    {
        var folder = _ServerFolder();
        var portText = TextServerPort.Text?.Trim() ?? "25565";
        var ramText = TextServerRam.Text?.Trim() ?? "4";
        if (!int.TryParse(portText, out var port) || port is < 1 or > 65535)
        {
            HintService.Hint("端口需在 1–65535 之间。", HintType.Error);
            return;
        }

        if (!int.TryParse(ramText, out var ram) || ram is < 1 or > 64)
        {
            HintService.Hint("内存需在 1–64 GB 之间。", HintType.Error);
            return;
        }

        try
        {
            Directory.CreateDirectory(folder);
            var instance = ModInstanceList.McMcInstanceSelected;

            File.WriteAllText(Path.Combine(folder, "eula.txt"),
                $"# 同意 Minecraft EULA 后才能启动服务端\neula=true\n", new UTF8Encoding(true));

            var properties = new StringBuilder();
            properties.AppendLine("#Minecraft server properties");
            properties.AppendLine($"motd={instance?.Name ?? "Minecraft"} 服务器");
            properties.AppendLine($"server-port={port}");
            properties.AppendLine("online-mode=true");
            properties.AppendLine("max-players=10");
            properties.AppendLine("view-distance=10");
            properties.AppendLine("spawn-protection=16");
            properties.AppendLine("enable-command-block=true");
            properties.AppendLine("white-list=false");
            File.WriteAllText(Path.Combine(folder, "server.properties"), properties.ToString(),
                new UTF8Encoding(true));

            var bat = new StringBuilder();
            bat.AppendLine("@echo off");
            bat.AppendLine("chcp 65001 >nul");
            bat.AppendLine("title Minecraft Server");
            bat.AppendLine($"java -Xms{ram}G -Xmx{ram}G -jar server.jar nogui");
            bat.AppendLine("pause");
            File.WriteAllText(Path.Combine(folder, "start.bat"), bat.ToString(), new UTF8Encoding(true));

            LabServer.Text = $"已生成到：{folder}\n· eula.txt（已写入 eula=true）\n· server.properties（端口 {port}）\n· start.bat（内存 {ram} GB）\n\n" +
                             "还需把服务端 jar 放到该目录并命名为 server.jar。";
            if (ModMain.MyMsgBox($"开服文件已生成：\n{folder}\n\n是否打开目录？", "生成完成", "打开", "关闭") == 1)
                ModBase.OpenExplorer(folder);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 生成开服文件失败", ModBase.LogLevel.Msgbox, userSummary: "生成开服文件失败");
        }
    }

    private async void BtnDownloadServer_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例，以便确定服务端版本。", HintType.Error);
            return;
        }

        var versionId = instance.Info.vanilla.ToString();
        BtnDownloadServer.IsEnabled = false;
        LabServer.Text = $"正在查询 {versionId} 的服务端下载地址……";
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Plus/server-setup");

            var manifest = JsonNode.Parse(await client.GetStringAsync(
                "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"));
            var entry = manifest?["versions"]?.AsArray()
                .FirstOrDefault(v => string.Equals(v?["id"]?.ToString(), versionId, StringComparison.OrdinalIgnoreCase));
            if (entry?["url"]?.ToString() is not { Length: > 0 } metaUrl)
            {
                LabServer.Text = $"官方清单里没有 {versionId} 的精确条目（可能是模组整合版本名），请手动下载服务端 jar。";
                return;
            }

            var meta = JsonNode.Parse(await client.GetStringAsync(metaUrl));
            var serverUrl = meta?["downloads"]?["server"]?["url"]?.ToString();
            var size = meta?["downloads"]?["server"]?["size"]?.GetValue<long>() ?? 0;
            if (string.IsNullOrEmpty(serverUrl))
            {
                LabServer.Text = $"该版本（{versionId}）没有提供官方服务端 jar（可能只发布了客户端）。";
                return;
            }

            if (ModMain.MyMsgBox($"将下载 {versionId} 官方服务端 jar（{_FormatSize(size)}）到：\n{_ServerFolder()}\n\n继续？",
                    "下载服务端", "下载", "取消") != 1)
                return;

            var folder = _ServerFolder();
            Directory.CreateDirectory(folder);
            var target = Path.Combine(folder, "server.jar");
            var temp = target + ".pcltmp";
            var bytes = await client.GetByteArrayAsync(serverUrl);
            await File.WriteAllBytesAsync(temp, bytes);
            if (File.Exists(target)) File.Delete(target);
            File.Move(temp, target);

            LabServer.Text = $"已下载服务端：{target}（{_FormatSize(bytes.Length)}）\n双击 start.bat 即可启动。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 下载服务端失败", ModBase.LogLevel.Debug);
            LabServer.Text = "下载失败：无法连接 Mojang 或网络异常。\n" + ex.Message;
        }
        finally
        {
            BtnDownloadServer.IsEnabled = true;
        }
    }

    private void BtnOpenServerDir_Click(object sender, MouseButtonEventArgs e)
    {
        var folder = _ServerFolder();
        Directory.CreateDirectory(folder);
        ModBase.OpenExplorer(folder);
    }

    #endregion

    #region 配置文件浏览

    private string[] _configFiles = [];

    private void _RefreshConfigList()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            LabConfigList.Text = "当前未选择实例。";
            return;
        }

        var folder = instance.PathIndie + @"config\";
        if (!Directory.Exists(folder))
        {
            LabConfigList.Text = "该实例没有 config 目录。";
            ComboConfigFile.Items.Clear();
            _configFiles = [];
            return;
        }

        try
        {
            _configFiles = Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories)
                .OrderByDescending(File.GetLastWriteTime)
                .Take(200).ToArray();

            ComboConfigFile.Items.Clear();
            foreach (var file in _configFiles)
                ComboConfigFile.Items.Add(new MyComboBoxItem
                {
                    Content = Path.GetRelativePath(folder, file)
                });
            if (_configFiles.Length > 0) ComboConfigFile.SelectedIndex = 0;

            var builder = new StringBuilder();
            builder.AppendLine($"config 目录共 {_configFiles.Length} 个文件（按修改时间排序，最多显示 200 个）：");
            foreach (var file in _configFiles.Take(10))
                builder.AppendLine($"  {File.GetLastWriteTime(file):MM-dd HH:mm}  {Path.GetRelativePath(folder, file)}");
            LabConfigList.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 读取配置目录失败", ModBase.LogLevel.Debug);
            LabConfigList.Text = "读取失败，请查看日志。";
        }
    }

    private void BtnConfigRefresh_Click(object sender, MouseButtonEventArgs e) => _RefreshConfigList();

    private void BtnConfigOpen_Click(object sender, MouseButtonEventArgs e)
    {
        var index = ComboConfigFile.SelectedIndex;
        if (index < 0 || index >= _configFiles.Length)
        {
            HintService.Hint("请先选择一个配置文件。", HintType.Error);
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_configFiles[index])
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 打开配置文件失败", ModBase.LogLevel.Msgbox, userSummary: "打开配置文件失败（可能没有关联程序）");
        }
    }

    #endregion

    #region 截图按月份归档

    private void BtnShotArchive_Click(object sender, MouseButtonEventArgs e)
    {
        if (_shotFolder is null)
        {
            _RefreshShots();
            if (_shotFolder is null)
            {
                HintService.Hint("该实例没有截图目录。", HintType.Warning);
                return;
            }
        }

        var files = Directory.GetFiles(_shotFolder, "*.png");
        if (files.Length == 0)
        {
            HintService.Hint("没有可归档的截图。", HintType.Warning);
            return;
        }

        if (ModMain.MyMsgBox($"将把 {files.Length} 张截图按月份移入 yyyy-MM 子目录。是否继续？", "按月份归档", "开始", "取消") != 1)
            return;

        var moved = 0;
        foreach (var file in files)
            try
            {
                var sub = File.GetLastWriteTime(file).ToString("yyyy-MM");
                var targetDir = Path.Combine(_shotFolder, sub);
                Directory.CreateDirectory(targetDir);
                var target = Path.Combine(targetDir, Path.GetFileName(file));
                if (File.Exists(target)) continue;
                File.Move(file, target);
                moved++;
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, $"[Instance] 归档截图失败：{file}", ModBase.LogLevel.Debug);
            }

        _RefreshShots();
        LabShotInfo.Text = $"已归档 {moved} 张截图到月份子目录。";
    }

    #endregion

    #region 游戏设置快捷编辑

    private static readonly (string Code, string Name)[] LangOptions =
    [
        ("zh_cn", "简体中文"), ("zh_tw", "繁體中文"), ("en_us", "English (US)"), ("ja_jp", "日本語"),
        ("ko_kr", "한국어"), ("ru_ru", "Русский"), ("de_de", "Deutsch"), ("fr_fr", "Français"),
        ("es_es", "Español"), ("pt_br", "Português (BR)")
    ];

    private static readonly string[] FpsOptions = ["30", "60", "120", "144", "240", "260"];

    private bool _optionsInitialized;

    private void _InitOptionsEditor()
    {
        if (_optionsInitialized) return;
        _optionsInitialized = true;

        foreach (var (_, name) in LangOptions)
            ComboOptLang.Items.Add(new MyComboBoxItem { Content = name });
        foreach (var fps in FpsOptions)
            ComboOptFps.Items.Add(new MyComboBoxItem { Content = fps + " FPS" });
        ComboOptFps.Items.Add(new MyComboBoxItem { Content = "无限制" });
        _ReloadOptions();
    }

    private string? _OptionsPath()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            LabOpt.Text = "当前未选择实例。";
            return null;
        }

        return instance.PathIndie + "options.txt";
    }

    private void _ReloadOptions()
    {
        var path = _OptionsPath();
        if (path is null) return;
        if (!File.Exists(path))
        {
            LabOpt.Text = "还没有 options.txt（启动过一次游戏后才会生成）。";
            return;
        }

        try
        {
            var lines = ModOptions.ReadLines(path);
            var lang = ModOptions.Get(lines, "lang", "zh_cn");
            var langIndex = Array.FindIndex(LangOptions, x => x.Code == lang);
            ComboOptLang.SelectedIndex = langIndex >= 0 ? langIndex : 0;

            var fps = ModOptions.Get(lines, "maxFps", "120");
            var fpsIndex = Array.IndexOf(FpsOptions, fps);
            ComboOptFps.SelectedIndex = fpsIndex >= 0 ? fpsIndex : FpsOptions.Length;

            TextOptWidth.Text = ModOptions.Get(lines, "overrideWidth", "854");
            TextOptHeight.Text = ModOptions.Get(lines, "overrideHeight", "480");
            CheckOptFullscreen.Checked = ModOptions.Get(lines, "fullscreen", "false")
                .Equals("true", StringComparison.OrdinalIgnoreCase);

            LabOpt.Text = $"已读取：{path}\n共 {lines.Count} 个键（写入时只改动上面四项，其余原样保留）。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 读取 options.txt 失败", ModBase.LogLevel.Debug);
            LabOpt.Text = "读取失败，请查看日志。";
        }
    }

    private void BtnOptReload_Click(object sender, MouseButtonEventArgs e) => _ReloadOptions();

    private void BtnOptApply_Click(object sender, MouseButtonEventArgs e)
    {
        var path = _OptionsPath();
        if (path is null) return;

        var width = TextOptWidth.Text?.Trim() ?? "";
        var height = TextOptHeight.Text?.Trim() ?? "";
        if (!int.TryParse(width, out var w) || w < 320 || w > 7680 ||
            !int.TryParse(height, out var h) || h < 240 || h > 4320)
        {
            HintService.Hint("分辨率需在 320×240 到 7680×4320 之间。", HintType.Error);
            return;
        }

        if (!File.Exists(path))
        {
            HintService.Hint("还没有 options.txt，请先启动一次游戏。", HintType.Error);
            return;
        }

        try
        {
            var lines = ModOptions.ReadLines(path);
            var lang = LangOptions[Math.Clamp(ComboOptLang.SelectedIndex, 0, LangOptions.Length - 1)].Code;
            var fpsIndex = Math.Clamp(ComboOptFps.SelectedIndex, 0, FpsOptions.Length);
            var fps = fpsIndex < FpsOptions.Length ? FpsOptions[fpsIndex] : "260";

            ModOptions.Set(lines, "lang", lang);
            ModOptions.Set(lines, "maxFps", fps);
            ModOptions.Set(lines, "overrideWidth", w.ToString());
            ModOptions.Set(lines, "overrideHeight", h.ToString());
            ModOptions.Set(lines, "fullscreen", CheckOptFullscreen.Checked == true ? "true" : "false");
            ModOptions.Save(path, lines);

            LabOpt.Text = $"已写入：语言 {lang}，{w}×{h}，帧率 {fps}，全屏 {(CheckOptFullscreen.Checked == true ? "开" : "关")}。\n下次启动游戏生效。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 写入 options.txt 失败", ModBase.LogLevel.Msgbox, userSummary: "写入 options.txt 失败");
        }
    }

    #endregion

    #region 资源包加载顺序

    private void BtnPackOrder_Click(object sender, MouseButtonEventArgs e)
    {
        var path = _OptionsPath();
        if (path is null) return;
        if (!File.Exists(path))
        {
            LabPackOrder.Text = "还没有 options.txt。";
            return;
        }

        try
        {
            var lines = ModOptions.ReadLines(path);
            var raw = ModOptions.Get(lines, "resourcePacks", "[]");
            var names = raw.Trim().TrimStart('[').TrimEnd(']')
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim().Trim('"'))
                .Where(x => x.Length > 0)
                .ToList();

            if (names.Count == 0)
            {
                LabPackOrder.Text = "当前没有启用任何资源包。";
                return;
            }

            var builder = new StringBuilder();
            builder.AppendLine($"已启用 {names.Count} 个资源包（列表越靠后，优先级越高）：");
            for (var i = 0; i < names.Count; i++)
                builder.AppendLine($"  {i + 1}. {names[i]}");
            builder.AppendLine();
            builder.AppendLine("排查材质不生效时：把要生效的包移到列表末尾（游戏内用箭头调整）。");

            LabPackOrder.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 读取资源包顺序失败", ModBase.LogLevel.Debug);
            LabPackOrder.Text = "读取失败，请查看日志。";
        }
    }

    #endregion

    #region Java 进程清理

    private System.Diagnostics.Process[] _javaProcesses = [];

    private void _RefreshJavaProcesses()
    {
        ComboJavaProc.Items.Clear();
        try
        {
            _javaProcesses = System.Diagnostics.Process.GetProcesses()
                .Where(p => p.ProcessName is "java" or "javaw")
                .OrderByDescending(p => p.WorkingSet64)
                .ToArray();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 枚举 Java 进程失败", ModBase.LogLevel.Debug);
            LabJavaProc.Text = "枚举失败，请查看日志。";
            return;
        }

        if (_javaProcesses.Length == 0)
        {
            LabJavaProc.Text = "没有发现 java/javaw 进程，说明当前没有残留的游戏进程。";
            return;
        }

        var builder = new StringBuilder();
        builder.AppendLine($"发现 {_javaProcesses.Length} 个 java/javaw 进程：");
        foreach (var process in _javaProcesses)
        {
            var memory = process.WorkingSet64 / 1024d / 1024d;
            string pathText;
            try
            {
                pathText = process.MainModule?.FileName ?? "无法读取路径";
            }
            catch (Exception)
            {
                pathText = "无法读取路径（权限不足）";
            }

            ComboJavaProc.Items.Add(new MyComboBoxItem
            {
                Content = $"PID {process.Id} · {memory:F0} MB · {process.ProcessName}"
            });
            builder.AppendLine($"  PID {process.Id}  {memory,7:F0} MB  {Path.GetFileName(pathText)}");
        }

        ComboJavaProc.SelectedIndex = 0;
        LabJavaProc.Text = builder.ToString();
    }

    private void BtnJavaProcRefresh_Click(object sender, MouseButtonEventArgs e) => _RefreshJavaProcesses();

    private void BtnJavaProcKill_Click(object sender, MouseButtonEventArgs e)
    {
        var index = ComboJavaProc.SelectedIndex;
        if (index < 0 || index >= _javaProcesses.Length)
        {
            HintService.Hint("请先刷新并选择一个进程。", HintType.Error);
            return;
        }

        var target = _javaProcesses[index];
        if (ModMain.MyMsgBox(
                $"将强制结束进程：\nPID {target.Id}（{target.ProcessName}）\n\n" +
                "如果游戏正在运行，未保存的进度会丢失。是否继续？",
                "结束进程", "结束", "取消") != 1)
            return;

        try
        {
            target.Kill();
            target.WaitForExit(3000);
            LabJavaProc.Text = $"已结束 PID {target.Id}。";
            _RefreshJavaProcesses();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 结束进程失败", ModBase.LogLevel.Msgbox, userSummary: "结束进程失败（可能权限不足）");
        }
    }

    #endregion

    #region 服务端配置

    private string _PropertiesPath() => Path.Combine(_ServerFolder(), "server.properties");

    private void _ReloadProperties()
    {
        var path = _PropertiesPath();
        if (!File.Exists(path))
        {
            LabProp.Text = "还没有 server.properties，请先在「开服文件生成」里生成。";
            return;
        }

        try
        {
            var lines = ModProperties.ReadLines(path);
            TextPropPort.Text = ModProperties.Get(lines, "server-port", "25565");
            TextPropMaxPlayers.Text = ModProperties.Get(lines, "max-players", "10");
            TextPropViewDistance.Text = ModProperties.Get(lines, "view-distance", "10");
            TextPropMotd.Text = ModProperties.Get(lines, "motd", "");
            if (ComboPropOnline.Items.Count == 0)
            {
                ComboPropOnline.Items.Add(new MyComboBoxItem { Content = "开启（仅正版）" });
                ComboPropOnline.Items.Add(new MyComboBoxItem { Content = "关闭（允许离线）" });
            }

            ComboPropOnline.SelectedIndex =
                ModProperties.Get(lines, "online-mode", "true").Equals("false", StringComparison.OrdinalIgnoreCase)
                    ? 1
                    : 0;

            LabProp.Text = $"已读取：{path}\n共 {lines.Count} 行（注释与其余键会原样保留）。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 读取 server.properties 失败", ModBase.LogLevel.Debug);
            LabProp.Text = "读取失败，请查看日志。";
        }
    }

    private void BtnPropReload_Click(object sender, MouseButtonEventArgs e) => _ReloadProperties();

    private void BtnPropSave_Click(object sender, MouseButtonEventArgs e)
    {
        var path = _PropertiesPath();
        if (!File.Exists(path))
        {
            HintService.Hint("还没有 server.properties。", HintType.Error);
            return;
        }

        if (!int.TryParse(TextPropPort.Text?.Trim(), out var port) || port is < 1 or > 65535)
        {
            HintService.Hint("端口需在 1–65535 之间。", HintType.Error);
            return;
        }

        if (!int.TryParse(TextPropMaxPlayers.Text?.Trim(), out var maxPlayers) || maxPlayers is < 1 or > 500)
        {
            HintService.Hint("最大玩家数需在 1–500 之间。", HintType.Error);
            return;
        }

        if (!int.TryParse(TextPropViewDistance.Text?.Trim(), out var viewDistance) || viewDistance is < 3 or > 32)
        {
            HintService.Hint("视距需在 3–32 之间。", HintType.Error);
            return;
        }

        try
        {
            var lines = ModProperties.ReadLines(path);
            ModProperties.Set(lines, "server-port", port.ToString());
            ModProperties.Set(lines, "max-players", maxPlayers.ToString());
            ModProperties.Set(lines, "view-distance", viewDistance.ToString());
            ModProperties.Set(lines, "online-mode", ComboPropOnline.SelectedIndex == 1 ? "false" : "true");
            ModProperties.Set(lines, "motd", TextPropMotd.Text ?? "");
            ModProperties.Save(path, lines);

            LabProp.Text = $"已保存：端口 {port}，最大玩家 {maxPlayers}，视距 {viewDistance}，" +
                           $"正版验证 {(ComboPropOnline.SelectedIndex == 1 ? "关闭" : "开启")}。\n重启服务端后生效。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 保存 server.properties 失败", ModBase.LogLevel.Msgbox, userSummary: "保存服务端配置失败");
        }
    }

    #endregion

    #region 配置文件语法检查

    private void BtnJsonCheck_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"config\";
        if (!Directory.Exists(folder))
        {
            LabJsonCheck.Text = "该实例没有 config 目录。";
            return;
        }

        BtnJsonCheck.IsEnabled = false;
        LabJsonCheck.Text = "正在检查……";
        Task.Run(() =>
        {
            string result;
            try
            {
                var files = Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories)
                    .Take(800).ToList();
                var errors = new List<string>();
                foreach (var file in files)
                    try
                    {
                        using var document = JsonDocument.Parse(File.ReadAllText(file));
                    }
                    catch (JsonException ex)
                    {
                        errors.Add($"{Path.GetRelativePath(folder, file)}（第 {ex.LineNumber + 1} 行第 {ex.BytePositionInLine + 1} 列）");
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"{Path.GetRelativePath(folder, file)}（读取失败：{ex.GetType().Name}）");
                    }

                var builder = new StringBuilder();
                builder.AppendLine($"检查了 {files.Count} 个 JSON 文件，{errors.Count} 个有问题。");
                foreach (var error in errors.Take(20)) builder.AppendLine("  ✗ " + error);
                if (errors.Count > 20) builder.AppendLine($"  ……另有 {errors.Count - 20} 个");
                result = builder.ToString();
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 检查 JSON 失败", ModBase.LogLevel.Debug);
                result = "检查失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                LabJsonCheck.Text = result;
                BtnJsonCheck.IsEnabled = true;
            });
        });
    }

    #endregion

    #region 重复文件检测

    private List<List<string>> _duplicateGroups = [];

    private void BtnDupScan_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folders = new[]
        {
            instance.PathIndie + @"mods\",
            instance.PathIndie + @"resourcepacks\"
        }.Where(Directory.Exists).ToList();
        if (folders.Count == 0)
        {
            LabDup.Text = "该实例没有 mods 或 resourcepacks 目录。";
            return;
        }

        BtnDupScan.IsEnabled = false;
        LabDup.Text = "正在计算文件哈希……";
        Task.Run(() =>
        {
            string result;
            var groups = new List<List<string>>();
            try
            {
                var files = folders.SelectMany(f =>
                        Directory.EnumerateFiles(f, "*.*", SearchOption.TopDirectoryOnly).Take(300))
                    .Where(f => new FileInfo(f).Length > 0).ToList();

                var byHash = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var file in files)
                {
                    using var stream = File.OpenRead(file);
                    var hash = Convert.ToHexString(SHA256.HashData(stream));
                    if (!byHash.TryGetValue(hash, out var list)) byHash[hash] = list = [];
                    list.Add(file);
                }

                groups = byHash.Values.Where(g => g.Count > 1).ToList();

                var builder = new StringBuilder();
                builder.AppendLine($"扫描了 {files.Count} 个文件，发现 {groups.Count} 组完全相同的文件。");
                foreach (var group in groups.Take(8))
                {
                    builder.AppendLine($"  · {Path.GetFileName(group[0])}");
                    foreach (var file in group.Skip(1))
                        builder.AppendLine($"      重复：{Path.GetFileName(file)}");
                }

                if (groups.Count > 0) builder.AppendLine("可点「重复项移入备份」把每组保留第一个、其余移到 PCL\\Backups\\Duplicates。");
                result = builder.ToString();
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 扫描重复文件失败", ModBase.LogLevel.Debug);
                result = "扫描失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                _duplicateGroups = groups;
                LabDup.Text = result;
                BtnDupScan.IsEnabled = true;
            });
        });
    }

    private void BtnDupMove_Click(object sender, MouseButtonEventArgs e)
    {
        if (_duplicateGroups.Count == 0)
        {
            HintService.Hint("请先扫描重复文件。", HintType.Error);
            return;
        }

        var total = _duplicateGroups.Sum(g => g.Count - 1);
        if (ModMain.MyMsgBox($"将把 {total} 个重复文件移到 PCL\\Backups\\Duplicates，每组保留第一个。是否继续？",
                "移入备份", "移动", "取消") != 1)
            return;

        var backup = BackupRoot + @"Duplicates\" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + @"\";
        var moved = 0;
        foreach (var group in _duplicateGroups)
            foreach (var file in group.Skip(1))
                try
                {
                    Directory.CreateDirectory(backup);
                    File.Move(file, Path.Combine(backup, Path.GetFileName(file)), true);
                    moved++;
                }
                catch (Exception ex)
                {
                    ModBase.Log(ex, $"[Instance] 移动重复文件失败：{file}", ModBase.LogLevel.Debug);
                }

        _duplicateGroups = [];
        LabDup.Text = $"已移动 {moved} 个重复文件到：{backup}";
    }

    #endregion

    #region 启动时间线

    private void BtnTimeline_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"logs\";
        if (!Directory.Exists(folder))
        {
            LabTimeline.Text = "该实例没有 logs 目录。";
            return;
        }

        var newest = new DirectoryInfo(folder).GetFiles("*.log*")
            .OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
        if (newest is null)
        {
            LabTimeline.Text = "没有可分析的日志。";
            return;
        }

        BtnTimeline.IsEnabled = false;
        LabTimeline.Text = "正在分析……";
        var path = newest.FullName;
        Task.Run(() =>
        {
            string result;
            try
            {
                var lines = _ReadLogLines(path, 20000);
                var regex = new Regex(@"^\[(\d{2}):(\d{2}):(\d{2})\]");
                var gaps = new List<(int Seconds, string Before, string After)>();
                var lastTime = -1;
                var lastLine = "";

                foreach (var line in lines)
                {
                    var match = regex.Match(line);
                    if (!match.Success) continue;
                    var seconds = int.Parse(match.Groups[1].Value) * 3600 +
                                  int.Parse(match.Groups[2].Value) * 60 +
                                  int.Parse(match.Groups[3].Value);
                    if (lastTime >= 0)
                    {
                        var gap = seconds - lastTime;
                        if (gap < 0) gap += 86400; // 跨零点
                        // 只记录 2–600 秒：更长的多半是切出游戏/挂机，不是加载停顿
                        if (gap is >= 2 and <= 600) gaps.Add((gap, lastLine, line));
                    }

                    lastTime = seconds;
                    lastLine = line;
                }

                var builder = new StringBuilder();
                builder.AppendLine($"日志：{Path.GetFileName(path)}，共 {lines.Count} 行，检出 {gaps.Count} 处 ≥2 秒的停顿。");
                foreach (var (seconds, before, after) in gaps.OrderByDescending(g => g.Seconds).Take(8))
                {
                    builder.AppendLine($"  停顿 {seconds,3} 秒");
                    builder.AppendLine($"    前：{Truncate(before, 110)}");
                    builder.AppendLine($"    后：{Truncate(after, 110)}");
                }

                if (gaps.Count == 0) builder.AppendLine("没有明显的长时间停顿。");
                result = builder.ToString();
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 分析启动时间线失败", ModBase.LogLevel.Debug);
                result = "分析失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                LabTimeline.Text = result;
                BtnTimeline.IsEnabled = true;
            });
        });
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max] + "…";

    #endregion

    #region 配置内容搜索

    private void BtnSearch_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var keyword = TextSearchKey.Text?.Trim() ?? "";
        if (keyword.Length < 2)
        {
            HintService.Hint("关键词至少 2 个字符。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"config\";
        if (!Directory.Exists(folder))
        {
            LabSearch.Text = "该实例没有 config 目录。";
            return;
        }

        BtnSearch.IsEnabled = false;
        LabSearch.Text = "正在搜索……";
        Task.Run(() =>
        {
            string result;
            try
            {
                var extensions = new[] { ".json", ".json5", ".toml", ".cfg", ".yml", ".yaml", ".txt", ".properties" };
                var files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
                    .Where(f => extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                    .Take(1200).ToList();

                var hits = new List<string>();
                foreach (var file in files)
                {
                    try
                    {
                        if (new FileInfo(file).Length > 8 * 1024 * 1024) continue;
                        var lineNo = 0;
                        foreach (var line in File.ReadLines(file))
                        {
                            lineNo++;
                            if (!line.Contains(keyword, StringComparison.OrdinalIgnoreCase)) continue;
                            hits.Add($"{Path.GetRelativePath(folder, file)}:{lineNo}  {Truncate(line.Trim(), 100)}");
                            if (hits.Count >= 60) break;
                        }
                    }
                    catch (Exception)
                    {
                        // 跳过无法读取的文件
                    }

                    if (hits.Count >= 60) break;
                }

                var builder = new StringBuilder();
                builder.AppendLine($"在 {files.Count} 个文本文件中搜索「{keyword}」，命中 {hits.Count} 处" +
                                   (hits.Count >= 60 ? "（已达上限 60）" : "") + "：");
                foreach (var hit in hits.Take(30)) builder.AppendLine("  " + hit);
                if (hits.Count > 30) builder.AppendLine($"  ……另有 {hits.Count - 30} 处");
                result = builder.ToString();
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 搜索配置内容失败", ModBase.LogLevel.Debug);
                result = "搜索失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                LabSearch.Text = result;
                BtnSearch.IsEnabled = true;
            });
        });
    }

    #endregion

    #region JAR 内容速览

    private void BtnJarPeek_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile("模组文件|*.jar", "选择要分析的 jar");
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

        try
        {
            using var archive = ZipFile.OpenRead(path);
            long totalUncompressed = 0;
            long totalCompressed = new FileInfo(path).Length;
            var byFolder = new Dictionary<string, (int Count, long Size)>(StringComparer.OrdinalIgnoreCase);
            var classCount = 0;

            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;
                totalUncompressed += entry.Length;
                if (entry.FullName.EndsWith(".class", StringComparison.OrdinalIgnoreCase)) classCount++;

                var segments = entry.FullName.Split('/');
                var key = segments.Length switch
                {
                    <= 1 => "(根目录)",
                    2 => segments[0],
                    _ => segments[0] + "/" + segments[1]
                };
                var current = byFolder.GetValueOrDefault(key);
                byFolder[key] = (current.Count + 1, current.Size + entry.Length);
            }

            var builder = new StringBuilder();
            builder.AppendLine($"文件：{Path.GetFileName(path)}");
            builder.AppendLine($"压缩后 {_FormatSize(totalCompressed)}，解压后 {_FormatSize(totalUncompressed)}，压缩比 " +
                               (totalUncompressed == 0 ? "-" : $"{(double)totalCompressed / totalUncompressed:P0}"));
            builder.AppendLine($"条目 {archive.Entries.Count} 个，其中 class 文件 {classCount} 个。");
            builder.AppendLine("占用最大的目录：");
            foreach (var (key, stats) in byFolder.OrderByDescending(kv => kv.Value.Size).Take(8))
                builder.AppendLine($"  {key,-30} {stats.Count,6} 项  {_FormatSize(stats.Size),10}");

            LabJar.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 分析 jar 失败", ModBase.LogLevel.Debug);
            LabJar.Text = "分析失败：文件可能损坏或被占用。";
        }
    }

    #endregion

    #region 存档体积统计

    private void BtnSaveStats_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var saves = Path.Combine(instance.PathIndie, "saves");
        if (!Directory.Exists(saves))
        {
            LabSaveStats.Text = "该实例没有 saves 目录。";
            return;
        }

        BtnSaveStats.IsEnabled = false;
        LabSaveStats.Text = "正在统计……";
        Task.Run(() =>
        {
            string result;
            try
            {
                var builder = new StringBuilder();
                var worlds = Directory.GetDirectories(saves);
                foreach (var world in worlds)
                {
                    var regionFolder = Path.Combine(world, "region");
                    var regions = Directory.Exists(regionFolder)
                        ? Directory.GetFiles(regionFolder, "*.mca").Length
                        : 0;
                    var size = _GetDirectorySize(new DirectoryInfo(world), []);
                    var lastWrite = Directory.GetLastWriteTime(world);
                    builder.AppendLine($"{Path.GetFileName(world)}");
                    builder.AppendLine($"  区块文件 {regions} 个，体积 {_FormatSize(size)}，最后修改 {lastWrite:yyyy-MM-dd HH:mm}");
                }

                if (worlds.Length == 0) builder.AppendLine("没有存档。");
                result = builder.ToString();
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 统计存档体积失败", ModBase.LogLevel.Debug);
                result = "统计失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                LabSaveStats.Text = result;
                BtnSaveStats.IsEnabled = true;
            });
        });
    }

    #endregion

    #region 启动参数导出

    private string _lastArgsText = "";

    private void BtnExportArgs_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var path = instance.PathInstance;
        var instanceJvm = Config.Instance.JvmArgs[path];
        var effectiveJvm = string.IsNullOrEmpty(instanceJvm) ? Config.Launch.JvmArgs : instanceJvm;
        var solution = Config.Instance.MemorySolution[path];
        var ram = solution switch
        {
            0 => "跟随全局",
            1 => "自动分配",
            _ => $"{PageSetupLaunch.GetRamFromTick(Config.Instance.CustomMemorySize[path]):F1} GB（手动）"
        };

        var builder = new StringBuilder();
        builder.AppendLine($"实例：{instance.Name}（{instance.Info.vanilla}）");
        builder.AppendLine($"内存：{ram}");
        builder.AppendLine($"JVM 参数来源：{(string.IsNullOrEmpty(instanceJvm) ? "全局" : "实例自定义")}");
        builder.AppendLine($"JVM 参数：{effectiveJvm}");
        builder.AppendLine($"全局内存模式：{Config.Launch.MemoryAllocationMode}，自定义值（刻度）：{Config.Launch.CustomMemorySize}");
        builder.AppendLine($"锁定内存：{Config.Launch.LockMemory}");
        try
        {
            builder.AppendLine($"Java：{ModJava.Javas.GetSortedJavaList().Count} 个可用条目");
        }
        catch (Exception)
        {
            builder.AppendLine("Java：读取失败");
        }

        _lastArgsText = builder.ToString();
        LabArgs.Text = _lastArgsText;
    }

    private void BtnCopyArgs_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastArgsText))
        {
            HintService.Hint("请先生成参数文本。", HintType.Error);
            return;
        }

        Clipboard.SetText(_lastArgsText);
        HintService.Hint("已复制到剪贴板。", HintType.Success);
    }

    #endregion

    #region 日志过滤

    private void BtnLogFilter_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"logs\";
        if (!Directory.Exists(folder))
        {
            LabLogFilter.Text = "该实例没有 logs 目录。";
            return;
        }

        var newest = new DirectoryInfo(folder).GetFiles("*.log*")
            .OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
        if (newest is null)
        {
            LabLogFilter.Text = "没有可读取的日志。";
            return;
        }

        var keyword = TextLogFilter.Text?.Trim() ?? "";
        BtnLogFilter.IsEnabled = false;
        LabLogFilter.Text = "正在筛选……";
        var path = newest.FullName;
        Task.Run(() =>
        {
            string result;
            try
            {
                var lines = _ReadLogLines(path, 30000);
                var regex = new Regex(@"\[(?:[^\]]*/)?(WARN|ERROR|FATAL)\]", RegexOptions.Compiled);
                var hits = new List<string>();
                foreach (var line in lines)
                {
                    if (!regex.IsMatch(line)) continue;
                    if (keyword.Length > 0 && !line.Contains(keyword, StringComparison.OrdinalIgnoreCase)) continue;
                    hits.Add(line);
                    if (hits.Count >= 200) break;
                }

                var builder = new StringBuilder();
                builder.AppendLine($"{Path.GetFileName(path)}：共 {lines.Count} 行" +
                                   (keyword.Length > 0 ? $"，含「{keyword}」" : "") +
                                   $"，命中 WARN/ERROR {hits.Count} 条" +
                                   (hits.Count >= 200 ? "（已达上限 200）" : "") + "。");
                foreach (var hit in hits.Take(40)) builder.AppendLine("  " + Truncate(hit, 150));
                if (hits.Count > 40) builder.AppendLine($"  ……另有 {hits.Count - 40} 条");
                result = builder.ToString();
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 过滤日志失败", ModBase.LogLevel.Debug);
                result = "筛选失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                LabLogFilter.Text = result;
                BtnLogFilter.IsEnabled = true;
            });
        });
    }

    #endregion

    #region 模组文件名规范化

    private static readonly Regex JunkSuffixRegex = new(
        @"(\s*-\s*副本)|(\(\d+\))|(（\d+）)|(【[^】]*】)|(\[[^\]]*下载[^\]]*\])|(@\w+download)",
        RegexOptions.Compiled);

    private List<(string Old, string New)> _renamePreview = [];

    /// <summary>
    ///     计算规范化后的文件名（仅去掉冗余后缀，不重组名称）。
    /// </summary>
    private static string _NormalizeModName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        name = JunkSuffixRegex.Replace(name, "");
        name = Regex.Replace(name, @"\s{2,}", " "); // 多个空格折叠为一个，避免粘连单词
        name = name.Trim().TrimEnd('-', '_', ' ');
        var extension = Path.GetExtension(fileName);
        return name + extension;
    }

    private void BtnRenamePreview_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            LabRename.Text = "该实例没有 mods 目录。";
            return;
        }

        _renamePreview = [];
        var existing = new HashSet<string>(
            Directory.GetFiles(folder).Select(f => Path.GetFileName(f)), StringComparer.OrdinalIgnoreCase);

        foreach (var file in Directory.GetFiles(folder, "*.jar*"))
        {
            var oldName = Path.GetFileName(file);
            var newName = _NormalizeModName(oldName);
            if (string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase)) continue;
            if (existing.Contains(newName)) continue; // 目标已存在，跳过避免覆盖
            _renamePreview.Add((file, newName));
        }

        if (_renamePreview.Count == 0)
        {
            LabRename.Text = "没有需要改名的文件（或改名后会与现有文件重名）。";
            return;
        }

        var builder = new StringBuilder();
        builder.AppendLine($"将重命名 {_renamePreview.Count} 个文件：");
        foreach (var (oldPath, newName) in _renamePreview.Take(15))
            builder.AppendLine($"  {Path.GetFileName(oldPath)}  →  {newName}");
        if (_renamePreview.Count > 15) builder.AppendLine($"  ……另有 {_renamePreview.Count - 15} 个");
        builder.AppendLine();
        builder.AppendLine("确认无误后点「执行改名」，映射会记录到 PCL\\Backups\\RenameLog 以便撤销。");
        LabRename.Text = builder.ToString();
    }

    private void BtnRenameApply_Click(object sender, MouseButtonEventArgs e)
    {
        if (_renamePreview.Count == 0)
        {
            HintService.Hint("请先点「预览改名」。", HintType.Error);
            return;
        }

        if (ModMain.MyMsgBox($"将重命名 {_renamePreview.Count} 个模组文件。是否继续？", "执行改名", "改名", "取消") != 1)
            return;

        try
        {
            var logFolder = BackupRoot + @"RenameLog\";
            Directory.CreateDirectory(logFolder);
            var logFile = logFolder + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json";
            var mapping = new JsonArray();
            var ok = 0;
            var fail = 0;

            foreach (var (oldPath, newName) in _renamePreview)
            {
                try
                {
                    var target = Path.Combine(Path.GetDirectoryName(oldPath)!, newName);
                    File.Move(oldPath, target);
                    mapping.Add(new JsonObject
                    {
                        ["old"] = Path.GetFileName(oldPath),
                        ["new"] = newName,
                        ["dir"] = Path.GetDirectoryName(oldPath)
                    });
                    ok++;
                }
                catch (Exception ex)
                {
                    fail++;
                    ModBase.Log(ex, $"[Instance] 重命名失败：{oldPath}", ModBase.LogLevel.Debug);
                }
            }

            File.WriteAllText(logFile, mapping.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            LabRename.Text = $"已重命名 {ok} 个{(fail > 0 ? $"，{fail} 个失败（详见日志）" : "")}。\n映射记录：{logFile}";
            _renamePreview = [];
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 执行改名失败", ModBase.LogLevel.Msgbox, userSummary: "执行改名失败");
        }
    }

    private void BtnRenameUndo_Click(object sender, MouseButtonEventArgs e)
    {
        var logFolder = BackupRoot + @"RenameLog\";
        if (!Directory.Exists(logFolder))
        {
            LabRename.Text = "没有改名记录。";
            return;
        }

        var newest = new DirectoryInfo(logFolder).GetFiles("*.json")
            .OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
        if (newest is null)
        {
            LabRename.Text = "没有改名记录。";
            return;
        }

        if (ModMain.MyMsgBox($"将按 {newest.Name} 撤销上一次改名。是否继续？", "撤销改名", "撤销", "取消") != 1)
            return;

        try
        {
            var array = JsonNode.Parse(File.ReadAllText(newest.FullName)) as JsonArray ?? [];
            var ok = 0;
            foreach (var node in array)
            {
                var oldName = node?["old"]?.ToString();
                var newName = node?["new"]?.ToString();
                var dir = node?["dir"]?.ToString();
                if (oldName is null || newName is null || dir is null) continue;
                var current = Path.Combine(dir, newName);
                var target = Path.Combine(dir, oldName);
                if (!File.Exists(current) || File.Exists(target)) continue;
                File.Move(current, target);
                ok++;
            }

            File.Delete(newest.FullName);
            LabRename.Text = $"已撤销 {ok} 个文件的重命名，记录文件已删除。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 撤销改名失败", ModBase.LogLevel.Msgbox, userSummary: "撤销改名失败");
        }
    }

    #endregion

    #region 资源包格式分布

    private void BtnPackDist_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"resourcepacks\";
        if (!Directory.Exists(folder))
        {
            LabPackDist.Text = "该实例没有 resourcepacks 目录。";
            return;
        }

        try
        {
            var (targetMajor, targetMinor) = _GetPackFormat(instance.Info.vanilla);
            var stats = new Dictionary<string, int>(StringComparer.Ordinal);
            var mismatched = new List<string>();

            foreach (var zip in Directory.GetFiles(folder, "*.zip"))
            {
                var format = _ReadPackFormatOf(zip);
                var key = format < 0 ? "无法读取" : format.ToString();
                stats[key] = stats.GetValueOrDefault(key) + 1;
                if (format >= 0 && format != targetMajor) mismatched.Add($"{Path.GetFileName(zip)}（{format}）");
            }

            var builder = new StringBuilder();
            builder.AppendLine($"当前实例 {instance.Info.vanilla} 对应资源包格式 {targetMajor}.{targetMinor}。");
            builder.AppendLine($"共 {stats.Values.Sum()} 个 zip 资源包，格式分布：");
            foreach (var (key, count) in stats.OrderByDescending(kv => kv.Value))
                builder.AppendLine($"  格式 {key}：{count} 个");
            if (mismatched.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine($"与当前版本格式不一致的包（{mismatched.Count} 个，游戏可能标记为不兼容）：");
                foreach (var item in mismatched.Take(15)) builder.AppendLine("  · " + item);
            }

            LabPackDist.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 统计资源包格式失败", ModBase.LogLevel.Debug);
            LabPackDist.Text = "统计失败，请查看日志。";
        }
    }

    #endregion

    #region 配置与模组一致性

    private void BtnConfigMatch_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var configFolder = instance.PathIndie + @"config\";
        var modsFolder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(configFolder))
        {
            LabConfigMatch.Text = "该实例没有 config 目录。";
            return;
        }

        BtnConfigMatch.IsEnabled = false;
        LabConfigMatch.Text = "正在比对……";
        Task.Run(() =>
        {
            string result;
            try
            {
                var modNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (Directory.Exists(modsFolder))
                    foreach (var jar in Directory.GetFiles(modsFolder, "*.jar*"))
                    {
                        var info = _ReadModInfo(jar);
                        if (!string.IsNullOrWhiteSpace(info.Id)) modNames.Add(_Compact(info.Id));
                        var fileName = Path.GetFileNameWithoutExtension(jar);
                        modNames.Add(_Compact(fileName));
                    }

                var orphans = new List<string>();
                foreach (var entry in Directory.GetFileSystemEntries(configFolder))
                {
                    var name = _Compact(Path.GetFileNameWithoutExtension(entry));
                    if (name.Length < 3) continue;
                    var matched = modNames.Any(m => m.Contains(name) || name.Contains(m));
                    if (!matched) orphans.Add(Path.GetFileName(entry));
                }

                var builder = new StringBuilder();
                builder.AppendLine($"config 目录 {Directory.GetFileSystemEntries(configFolder).Length} 项，" +
                                   $"已安装模组 {modNames.Count} 个标识。");
                builder.AppendLine($"疑似没有对应模组的配置项：{orphans.Count} 个");
                foreach (var item in orphans.Take(20)) builder.AppendLine("  · " + item);
                if (orphans.Count > 20) builder.AppendLine($"  ……另有 {orphans.Count - 20} 个");
                builder.AppendLine();
                builder.AppendLine("说明：这是按名称相似度做的启发式判断，模组配置名与模组 ID 不一致时会误报，请人工确认后再清理。");
                result = builder.ToString();
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 检查配置一致性失败", ModBase.LogLevel.Debug);
                result = "检查失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                LabConfigMatch.Text = result;
                BtnConfigMatch.IsEnabled = true;
            });
        });
    }

    private static string _Compact(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.ToLowerInvariant())
            if (char.IsLetterOrDigit(c)) builder.Append(c);
        return builder.ToString();
    }

    #endregion

    #region 依赖图导出

    private void BtnMermaid_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            LabMermaid.Text = "该实例没有 mods 目录。";
            return;
        }

        BtnMermaid.IsEnabled = false;
        LabMermaid.Text = "正在生成……";
        Task.Run(() =>
        {
            string result;
            try
            {
                var maps = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var jar in Directory.GetFiles(folder, "*.jar"))
                {
                    var info = _ReadModInfo(jar);
                    if (string.IsNullOrWhiteSpace(info.Id)) continue;
                    maps[info.Id] = _ReadModDependencies(jar);
                }

                var builder = new StringBuilder();
                builder.AppendLine("graph TD");
                var edges = 0;
                foreach (var (id, deps) in maps)
                    foreach (var dep in deps.Distinct(StringComparer.OrdinalIgnoreCase))
                        if (maps.ContainsKey(dep))
                        {
                            builder.AppendLine($"    {_MermaidId(id)}[\"{id}\"] --> {_MermaidId(dep)}[\"{dep}\"]");
                            edges++;
                        }

                if (edges == 0) builder.AppendLine("    empty[\"没有可绘制的依赖关系\"]");

                Directory.CreateDirectory(BackupRoot);
                var file = BackupRoot + "depgraph-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".mmd";
                File.WriteAllText(file, builder.ToString(), new UTF8Encoding(false));

                result = $"已生成 {edges} 条依赖边（{maps.Count} 个模组）。\n文件：{file}\n\n" + builder +
                         "\n把上面内容粘贴到支持 Mermaid 的编辑器中即可渲染成图。";
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 导出依赖图失败", ModBase.LogLevel.Debug);
                result = "生成失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                LabMermaid.Text = result;
                BtnMermaid.IsEnabled = true;
            });
        });
    }

    /// <summary>
    ///     把 ModID 转成 Mermaid 可用的节点 ID（字母数字下划线）。
    /// </summary>
    private static string _MermaidId(string id)
    {
        var builder = new StringBuilder(id.Length + 1);
        if (id.Length == 0 || !char.IsLetter(id[0])) builder.Append('n');
        foreach (var c in id)
            builder.Append(char.IsLetterOrDigit(c) ? c : '_');
        return builder.ToString();
    }

    #endregion

    #region 综合体检报告

    private async void BtnFullReport_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(folder))
        {
            LabFullReport.Text = "该实例没有 mods 目录。";
            return;
        }

        BtnFullReport.IsEnabled = false;
        LabFullReport.Text = "正在收集信息并查询更新（需要联网）……";
        try
        {
            var jars = Directory.GetFiles(folder, "*.jar");
            var report = new StringBuilder();
            report.AppendLine($"# 实例体检报告：{instance.Name}");
            report.AppendLine();
            report.AppendLine($"- 游戏版本：{instance.Info.vanilla}");
            report.AppendLine($"- 加载器：{_DetectLoader(jars)}");
            report.AppendLine($"- 模组数量：{jars.Length}");
            report.AppendLine($"- 生成时间：{DateTime.Now:yyyy-MM-dd HH:mm}");
            report.AppendLine();

            // 1. 依赖与重复
            var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var deps = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var jar in jars)
            {
                var info = _ReadModInfo(jar);
                if (string.IsNullOrWhiteSpace(info.Id)) continue;
                ids[info.Id] = ids.GetValueOrDefault(info.Id) + 1;
                deps[info.Id] = _ReadModDependencies(jar);
            }

            var duplicates = ids.Where(kv => kv.Value > 1).ToList();
            var missing = deps.SelectMany(kv => kv.Value)
                .Where(d => !ids.ContainsKey(d) && !BuiltinModIds.Contains(d))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            report.AppendLine("## 依赖与冲突");
            report.AppendLine();
            report.AppendLine($"- 重复 ModID：{duplicates.Count} 组" +
                              (duplicates.Count > 0 ? "（" + string.Join("、", duplicates.Take(5).Select(kv => kv.Key)) + "）" : ""));
            report.AppendLine($"- 缺失前置：{missing.Count} 个" +
                              (missing.Count > 0 ? "（" + string.Join("、", missing.Take(8)) + "）" : ""));
            report.AppendLine();

            // 2. 更新
            var updates = await _FindUpdatesAsync(jars, instance);
            report.AppendLine("## 可更新模组");
            report.AppendLine();
            if (updates.Count == 0)
            {
                report.AppendLine("没有发现可更新的模组。");
            }
            else
            {
                report.AppendLine($"共 {updates.Count} 个：");
                foreach (var update in updates.Take(15))
                    report.AppendLine($"- {update.Name}：{update.Current} → {update.Newest}");
                if (updates.Count > 15) report.AppendLine($"- ……另有 {updates.Count - 15} 个");
            }

            report.AppendLine();

            // 3. 日志
            var latestLog = instance.PathIndie + @"logs\latest.log";
            report.AppendLine("## 日志告警");
            report.AppendLine();
            if (File.Exists(latestLog))
            {
                var error = 0;
                var warn = 0;
                var levelRegex = new Regex(@"\[(?:[^\]]*/)?(ERROR|WARN)\]", RegexOptions.Compiled);
                foreach (var line in File.ReadLines(latestLog))
                {
                    var match = levelRegex.Match(line);
                    if (!match.Success) continue;
                    if (match.Groups[1].Value == "ERROR") error++;
                    else warn++;
                }

                report.AppendLine($"- ERROR {error} 条，WARN {warn} 条");
            }
            else
            {
                report.AppendLine("- 没有 latest.log");
            }

            Directory.CreateDirectory(BackupRoot);
            var file = BackupRoot + "report-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".md";
            File.WriteAllText(file, report.ToString(), new UTF8Encoding(true));

            LabFullReport.Text = $"报告已保存：{file}\n\n" + report.ToString()[..Math.Min(report.Length, 800)];
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 生成综合报告失败", ModBase.LogLevel.Debug);
            LabFullReport.Text = "生成失败：无法连接网络或读取文件。\n" + ex.Message;
        }
        finally
        {
            BtnFullReport.IsEnabled = true;
        }
    }

    #endregion

    #region 自定义检查规则

    private static string RulesPath => ModBase.exePath + @"PCL\Data\custom-rules.json";

    private List<(string Keyword, string Advice)> _rules = [];

    private void _LoadRules()
    {
        try
        {
            if (!File.Exists(RulesPath))
            {
                _rules = [];
                return;
            }

            var array = JsonNode.Parse(File.ReadAllText(RulesPath)) as JsonArray ?? [];
            _rules = array.Select(node => (
                    node?["keyword"]?.ToString() ?? "",
                    node?["advice"]?.ToString() ?? ""))
                .Where(r => r.Item1.Length > 0).ToList();
        }
        catch (Exception)
        {
            _rules = [];
        }
        finally
        {
            // 合并插件提供的规则（去重，插件规则在前）
            try
            {
                var pluginRules = ModPlugin.CollectRules();
                foreach (var rule in pluginRules)
                    if (!_rules.Any(r => string.Equals(r.Keyword, rule.Keyword, StringComparison.OrdinalIgnoreCase)))
                        _rules.Insert(0, rule);
            }
            catch (Exception)
            {
                // 插件规则合并失败不影响内置功能
            }
        }
    }

    private void _SaveRules()
    {
        try
        {
            var directory = Path.GetDirectoryName(RulesPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var array = new JsonArray();
            foreach (var (keyword, advice) in _rules)
                array.Add(new JsonObject { ["keyword"] = keyword, ["advice"] = advice });
            File.WriteAllText(RulesPath, array.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 保存自定义规则失败", ModBase.LogLevel.Debug);
        }
    }

    private void _RefreshRulesText()
    {
        if (_rules.Count == 0)
        {
            LabRules.Text = "当前没有规则。";
            return;
        }

        var builder = new StringBuilder();
        builder.AppendLine($"共 {_rules.Count} 条规则：");
        foreach (var (keyword, advice) in _rules)
            builder.AppendLine($"  {keyword} → {advice}");
        LabRules.Text = builder.ToString();
    }

    private void BtnRuleAdd_Click(object sender, MouseButtonEventArgs e)
    {
        var keyword = TextRuleKeyword.Text?.Trim() ?? "";
        var advice = TextRuleAdvice.Text?.Trim() ?? "";
        if (keyword.Length < 2)
        {
            HintService.Hint("关键词至少 2 个字符。", HintType.Error);
            return;
        }

        _rules.RemoveAll(r => string.Equals(r.Keyword, keyword, StringComparison.OrdinalIgnoreCase));
        _rules.Add((keyword, advice.Length == 0 ? "命中该关键词" : advice));
        _SaveRules();
        _RefreshRulesText();
        TextRuleKeyword.Text = "";
        TextRuleAdvice.Text = "";
    }

    private void BtnRuleClear_Click(object sender, MouseButtonEventArgs e)
    {
        if (_rules.Count == 0) return;
        if (ModMain.MyMsgBox($"将删除全部 {_rules.Count} 条自定义规则。是否继续？", "清空规则", "清空", "取消") != 1)
            return;
        _rules = [];
        _SaveRules();
        _RefreshRulesText();
    }

    private void BtnRuleRun_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        if (_rules.Count == 0)
        {
            HintService.Hint("请先添加至少一条规则。", HintType.Error);
            return;
        }

        BtnRuleRun.IsEnabled = false;
        LabRules.Text = "正在检查……";
        Task.Run(() =>
        {
            string result;
            try
            {
                var targets = new List<string>();
                var modsFolder = instance.PathIndie + @"mods\";
                if (Directory.Exists(modsFolder))
                    targets.AddRange(Directory.GetFiles(modsFolder).Select(Path.GetFileName));
                var configFolder = instance.PathIndie + @"config\";
                if (Directory.Exists(configFolder))
                    targets.AddRange(Directory.GetFileSystemEntries(configFolder).Select(Path.GetFileName));

                var logLines = Array.Empty<string>();
                var latestLog = instance.PathIndie + @"logs\latest.log";
                if (File.Exists(latestLog)) logLines = File.ReadAllLines(latestLog).TakeLast(3000).ToArray();

                var builder = new StringBuilder();
                var totalHits = 0;
                foreach (var (keyword, advice) in _rules)
                {
                    var fileHits = targets.Where(t => t is not null &&
                                                      t.Contains(keyword, StringComparison.OrdinalIgnoreCase)).ToList();
                    var logHits = logLines.Count(l => l.Contains(keyword, StringComparison.OrdinalIgnoreCase));
                    totalHits += fileHits.Count + logHits;
                    if (fileHits.Count == 0 && logHits == 0) continue;

                    builder.AppendLine($"【{keyword}】{advice}");
                    foreach (var hit in fileHits.Take(6)) builder.AppendLine("  文件：" + hit);
                    if (logHits > 0) builder.AppendLine($"  日志：{logHits} 行命中");
                }

                if (totalHits == 0) builder.AppendLine("所有规则均未命中。");
                result = $"检查完成，共命中 {totalHits} 处。\n{builder}";
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 运行自定义规则失败", ModBase.LogLevel.Debug);
                result = "检查失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                LabRules.Text = result;
                BtnRuleRun.IsEnabled = true;
            });
        });
    }

    #endregion

    #region 一键体检

    private void BtnHealthCheck_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        BtnHealthCheck.IsEnabled = false;
        LabHealth.Text = "正在体检……";
        Task.Run(() =>
        {
            string result;
            try
            {
                var issues = new List<(int Level, string Message, string Advice)>();
                var modsFolder = instance.PathIndie + @"mods\";
                var jars = Directory.Exists(modsFolder) ? Directory.GetFiles(modsFolder, "*.jar") : [];

                // 1. 版本 JSON
                var jsonPath = instance.PathInstance + instance.Name + ".json";
                if (!File.Exists(jsonPath)) issues.Add((3, "缺少版本 JSON", "在版本设置里重新补全实例"));

                // 2. 依赖与重复
                var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var deps = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var jar in jars)
                {
                    var info = _ReadModInfo(jar);
                    if (string.IsNullOrWhiteSpace(info.Id)) continue;
                    ids[info.Id] = ids.GetValueOrDefault(info.Id) + 1;
                    deps[info.Id] = _ReadModDependencies(jar);
                }

                var duplicates = ids.Where(kv => kv.Value > 1).Select(kv => kv.Key).ToList();
                if (duplicates.Count > 0)
                    issues.Add((2, $"重复 ModID {duplicates.Count} 组", "删除多余版本：" + string.Join("、", duplicates.Take(4))));

                var missing = deps.SelectMany(kv => kv.Value)
                    .Where(d => !ids.ContainsKey(d) && !BuiltinModIds.Contains(d))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (missing.Count > 0)
                    issues.Add((3, $"缺失前置 {missing.Count} 个", "用「补齐缺失前置」安装：" + string.Join("、", missing.Take(5))));

                // 3. config JSON 语法
                var configFolder = instance.PathIndie + @"config\";
                if (Directory.Exists(configFolder))
                {
                    var broken = 0;
                    foreach (var file in Directory.EnumerateFiles(configFolder, "*.json", SearchOption.AllDirectories).Take(300))
                        try
                        {
                            using var document = JsonDocument.Parse(File.ReadAllText(file));
                        }
                        catch (JsonException)
                        {
                            broken++;
                        }
                        catch (Exception)
                        {
                            // 读取失败不计入语法问题
                        }

                    if (broken > 0) issues.Add((2, $"{broken} 个配置 JSON 语法错误", "用「配置文件语法检查」定位具体文件"));
                }

                // 4. 日志告警
                var latestLog = instance.PathIndie + @"logs\latest.log";
                if (File.Exists(latestLog))
                {
                    var error = 0;
                    var levelRegex = new Regex(@"\[(?:[^\]]*/)?ERROR\]", RegexOptions.Compiled);
                    foreach (var line in File.ReadLines(latestLog).Take(20000))
                        if (levelRegex.IsMatch(line)) error++;
                    if (error > 50) issues.Add((2, $"日志中有 {error} 条 ERROR", "用「日志过滤」或「崩溃报告摘要」进一步定位"));
                    else if (error > 0) issues.Add((1, $"日志中有 {error} 条 ERROR", "若不影响游玩可忽略"));
                }

                // 5. 资源包格式
                var packFolder = instance.PathIndie + @"resourcepacks\";
                if (Directory.Exists(packFolder))
                {
                    var (targetMajor, _) = _GetPackFormat(instance.Info.vanilla);
                    var mismatch = Directory.GetFiles(packFolder, "*.zip")
                        .Count(zip => _ReadPackFormatOf(zip) is var f && f >= 0 && f != targetMajor);
                    if (mismatch > 0) issues.Add((1, $"{mismatch} 个资源包格式与 {instance.Info.vanilla} 不一致", "可用「修正资源包格式」批量处理"));
                }

                // 6. Java 版本
                try
                {
                    var recommended = _RecommendJavaMajor(instance.Info.vanilla);
                    var javas = ModJava.Javas.GetSortedJavaList();
                    if (javas.Count == 0) issues.Add((3, "没有可用的 Java", "在「设置 → Java」中扫描或手动添加"));
                    else if (javas.All(j => j.Installation.MajorVersion < recommended))
                        issues.Add((2, $"已有 Java 均低于建议版本 {recommended}", "安装对应版本的 Java"));
                }
                catch (Exception)
                {
                    // 忽略 Java 检测异常
                }

                // 汇总
                var penalty = issues.Sum(i => i.Level switch { 3 => 25, 2 => 10, _ => 3 });
                var score = Math.Max(0, 100 - penalty);

                var builder = new StringBuilder();
                builder.AppendLine($"体检完成，得分 {score} / 100（{jars.Length} 个模组）");
                builder.AppendLine();
                if (issues.Count == 0)
                {
                    builder.AppendLine("没有发现明显问题。");
                }
                else
                {
                    foreach (var issue in issues.OrderByDescending(i => i.Level))
                    {
                        var tag = issue.Level switch { 3 => "【高】", 2 => "【中】", _ => "【低】" };
                        builder.AppendLine($"{tag}{issue.Message}");
                        builder.AppendLine($"     建议：{issue.Advice}");
                    }
                }

                result = builder.ToString();
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Instance] 一键体检失败", ModBase.LogLevel.Debug);
                result = "体检失败，请查看日志。";
            }

            ModBase.RunInUi(() =>
            {
                LabHealth.Text = result;
                BtnHealthCheck.IsEnabled = true;
            });
        });
    }

    #endregion

    #region 存档信息汇总

    private void BtnSaveSummary_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var saves = Path.Combine(instance.PathIndie, "saves");
        if (!Directory.Exists(saves))
        {
            LabSaveSummary.Text = "该实例没有 saves 目录。";
            return;
        }

        try
        {
            var builder = new StringBuilder();
            var worlds = Directory.GetDirectories(saves);
            foreach (var world in worlds)
            {
                var levelPath = Path.Combine(world, "level.dat");
                if (!File.Exists(levelPath))
                {
                    builder.AppendLine($"{Path.GetFileName(world)}（缺少 level.dat）");
                    continue;
                }

                var data = ModNbt.ReadFile(levelPath)?.GetCompound("Data");
                var name = data.GetString("LevelName") ?? Path.GetFileName(world);
                var version = data.GetCompound("Version")?.GetString("Name") ?? "未知";
                var lastPlayed = data.GetLong("LastPlayed");
                var time = lastPlayed > 0
                    ? DateTimeOffset.FromUnixTimeMilliseconds(lastPlayed).ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                    : "未知";
                var mode = data.GetInt("GameType") switch
                {
                    0 => "生存", 1 => "创造", 2 => "冒险", 3 => "旁观", _ => "未知"
                };
                var cheats = data.GetByte("allowCommands") == 1 ? "作弊：开" : "作弊：关";

                builder.AppendLine($"{name}");
                builder.AppendLine($"  版本 {version}｜{mode}｜{cheats}｜最后游玩 {time}");
            }

            LabSaveSummary.Text = worlds.Length == 0
                ? "没有存档。"
                : $"共 {worlds.Length} 个存档：\n{builder}";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 汇总存档信息失败", ModBase.LogLevel.Debug);
            LabSaveSummary.Text = "汇总失败，请查看日志。";
        }
    }

    #endregion

    #region 配置清单导出

    private void BtnConfigManifest_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"config\";
        if (!Directory.Exists(folder))
        {
            LabConfigManifest.Text = "该实例没有 config 目录。";
            return;
        }

        try
        {
            var files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(2000).ToList();

            var builder = new StringBuilder();
            builder.AppendLine($"# 配置清单：{instance.Name}");
            builder.AppendLine();
            builder.AppendLine($"- 游戏版本：{instance.Info.vanilla}");
            builder.AppendLine($"- 文件数：{files.Count}");
            builder.AppendLine($"- 导出时间：{DateTime.Now:yyyy-MM-dd HH:mm}");
            builder.AppendLine();
            builder.AppendLine("| 文件 | 大小 | 修改时间 |");
            builder.AppendLine("|------|------|----------|");
            foreach (var file in files)
            {
                var info = new FileInfo(file);
                builder.AppendLine($"| {Path.GetRelativePath(folder, file).Replace('\\', '/')} | {_FormatSize(info.Length)} | {info.LastWriteTime:yyyy-MM-dd HH:mm} |");
            }

            Directory.CreateDirectory(BackupRoot);
            var output = BackupRoot + "config-manifest-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".md";
            File.WriteAllText(output, builder.ToString(), new UTF8Encoding(true));
            LabConfigManifest.Text = $"已导出 {files.Count} 个文件的清单：\n{output}";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 导出配置清单失败", ModBase.LogLevel.Msgbox, userSummary: "导出配置清单失败");
        }
    }

    #endregion

    #region 一键修复

    private async void BtnAutoFix_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var modsFolder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(modsFolder))
        {
            LabHealth.Text = "该实例没有 mods 目录。";
            return;
        }

        BtnAutoFix.IsEnabled = false;
        LabHealth.Text = "正在分析可自动修复的项目……";
        try
        {
            var jars = Directory.GetFiles(modsFolder, "*.jar");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var deps = new List<string>();
            foreach (var jar in jars)
            {
                var info = _ReadModInfo(jar);
                if (string.IsNullOrWhiteSpace(info.Id)) continue;
                ids.Add(info.Id);
                deps.AddRange(_ReadModDependencies(jar));
            }

            var missing = deps.Where(d => !ids.Contains(d) && !BuiltinModIds.Contains(d))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            var packFolder = instance.PathIndie + @"resourcepacks\";
            var (targetMajor, targetMinor) = _GetPackFormat(instance.Info.vanilla);
            var mismatchedPacks = Directory.Exists(packFolder)
                ? Directory.GetFiles(packFolder, "*.zip")
                    .Where(zip => _ReadPackFormatOf(zip) is var f && f >= 0 && f != targetMajor).ToList()
                : [];

            if (missing.Count == 0 && mismatchedPacks.Count == 0)
            {
                LabHealth.Text = "没有可自动修复的项目。配置 JSON 语法错误与 Java 版本需要手动处理。";
                return;
            }

            var summary = new StringBuilder();
            if (missing.Count > 0) summary.AppendLine($"· 下载并安装 {missing.Count} 个缺失前置：{string.Join("、", missing.Take(6))}");
            if (mismatchedPacks.Count > 0) summary.AppendLine($"· 把 {mismatchedPacks.Count} 个资源包的格式改写为 {targetMajor}.{targetMinor}");
            summary.AppendLine();
            summary.AppendLine("旧文件会备份到 PCL\\Backups。是否继续？");

            if (ModMain.MyMsgBox(summary.ToString(), "一键修复", "开始修复", "取消") != 1)
            {
                LabHealth.Text = "已取消。";
                return;
            }

            var log = new StringBuilder();
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-Plus/auto-fix");
            var loader = _DetectLoader(jars);

            foreach (var id in missing)
            {
                var found = await _ResolveModrinthVersionAsync(client, id, instance.Info.vanilla.ToString(), loader);
                if (found is null)
                {
                    log.AppendLine($"  ✗ {id}：未找到适配版本");
                    continue;
                }

                var (name, version, fileName, _, url) = found.Value;
                try
                {
                    var target = Path.Combine(modsFolder, fileName);
                    if (File.Exists(target))
                    {
                        log.AppendLine($"  · {name} 已存在，跳过");
                        continue;
                    }

                    var bytes = await client.GetByteArrayAsync(url);
                    await File.WriteAllBytesAsync(target, bytes);
                    log.AppendLine($"  ✓ {name} {version}");
                }
                catch (Exception ex)
                {
                    log.AppendLine($"  ✗ {name}：{ex.GetType().Name}");
                }
            }

            var fixedPacks = 0;
            foreach (var pack in mismatchedPacks)
                try
                {
                    _WritePackFormat(pack, true, targetMajor, targetMinor, targetMajor >= 65);
                    fixedPacks++;
                }
                catch (Exception ex)
                {
                    ModBase.Log(ex, $"[Instance] 自动修正资源包失败：{pack}", ModBase.LogLevel.Debug);
                }

            log.AppendLine($"资源包格式已改写 {fixedPacks} / {mismatchedPacks.Count} 个。");
            LabHealth.Text = "修复完成：\n" + log;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 一键修复失败", ModBase.LogLevel.Debug);
            LabHealth.Text = "修复失败：无法连接网络或文件被占用。\n" + ex.Message;
        }
        finally
        {
            BtnAutoFix.IsEnabled = true;
        }
    }

    #endregion

    #region 配置基线

    private static string BaselineRoot => BackupRoot + @"Baselines\";

    private void BtnBaselineSave_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var modsFolder = instance.PathIndie + @"mods\";
        if (!Directory.Exists(modsFolder))
        {
            LabBaseline.Text = "该实例没有 mods 目录。";
            return;
        }

        try
        {
            Directory.CreateDirectory(BaselineRoot);
            var files = Directory.GetFiles(modsFolder).Select(Path.GetFileName).Where(x => x is not null)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var data = new JsonObject
            {
                ["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["instance"] = instance.Name,
                ["version"] = instance.Info.vanilla.ToString(),
                ["files"] = new JsonArray(files.Select(f => (JsonNode?)JsonValue.Create(f)).ToArray())
            };
            var path = BaselineRoot + "mods-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json";
            File.WriteAllText(path, data.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            LabBaseline.Text = $"已保存基线（{files.Count} 个文件）：\n{path}";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 保存配置基线失败", ModBase.LogLevel.Msgbox, userSummary: "保存配置基线失败");
        }
    }

    private void BtnBaselineDiff_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        if (!Directory.Exists(BaselineRoot))
        {
            LabBaseline.Text = "还没有基线，请先点「保存当前为基线」。";
            return;
        }

        // 优先取同一实例的最近基线，避免拿别的实例的基线来比
        var candidates = new DirectoryInfo(BaselineRoot).GetFiles("mods-*.json")
            .OrderByDescending(f => f.LastWriteTime).ToList();
        FileInfo? newest = null;
        foreach (var candidate in candidates)
            try
            {
                var test = JsonNode.Parse(File.ReadAllText(candidate.FullName));
                if (string.Equals(test?["instance"]?.ToString(), instance.Name, StringComparison.Ordinal))
                {
                    newest = candidate;
                    break;
                }
            }
            catch (Exception)
            {
                // 无法解析的基线跳过
            }

        newest ??= candidates.FirstOrDefault();
        if (newest is null)
        {
            LabBaseline.Text = "还没有基线，请先点「保存当前为基线」。";
            return;
        }

        try
        {
            var node = JsonNode.Parse(File.ReadAllText(newest.FullName));
            var oldFiles = (node?["files"] as JsonArray)?.Select(x => x?.ToString() ?? "")
                .Where(x => x.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
            var oldInstance = node?["instance"]?.ToString() ?? "";
            var oldTime = node?["time"]?.ToString() ?? "";

            var modsFolder = instance.PathIndie + @"mods\";
            var current = Directory.Exists(modsFolder)
                ? Directory.GetFiles(modsFolder).Select(Path.GetFileName).Where(x => x is not null)
                    .Select(x => x!).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : [];

            var added = current.Except(oldFiles, StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
            var removed = oldFiles.Except(current, StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();

            var builder = new StringBuilder();
            builder.AppendLine($"基线：{Path.GetFileName(newest.FullName)}（{oldInstance}，{oldTime}）");
            builder.AppendLine($"当前：{instance.Name}，{current.Count} 个文件");
            builder.AppendLine($"新增 {added.Count} 个，移除 {removed.Count} 个。");
            if (added.Count > 0)
            {
                builder.AppendLine("新增：");
                foreach (var item in added.Take(20)) builder.AppendLine("  + " + item);
            }

            if (removed.Count > 0)
            {
                builder.AppendLine("移除：");
                foreach (var item in removed.Take(20)) builder.AppendLine("  - " + item);
            }

            if (added.Count == 0 && removed.Count == 0) builder.AppendLine("与基线一致。");
            LabBaseline.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 对比基线失败", ModBase.LogLevel.Debug);
            LabBaseline.Text = "对比失败，请查看日志。";
        }
    }

    private void BtnBaselineOpen_Click(object sender, MouseButtonEventArgs e)
    {
        Directory.CreateDirectory(BaselineRoot);
        ModBase.OpenExplorer(BaselineRoot);
    }

    #endregion

    #region 世界存档

    private readonly List<string> _worldPaths = [];

    private void _RefreshWorlds()
    {
        _worldPaths.Clear();
        ComboWorld.Items.Clear();
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            LabWorldInfo.Text = "当前未选择实例。";
            return;
        }

        var folder = instance.PathIndie + @"saves\";
        if (!Directory.Exists(folder))
        {
            LabWorldInfo.Text = "该实例没有存档目录。";
            return;
        }

        try
        {
            foreach (var dir in Directory.GetDirectories(folder))
            {
                var level = Path.Combine(dir, "level.dat");
                if (!File.Exists(level)) continue;
                _worldPaths.Add(dir);
                ComboWorld.Items.Add(new MyComboBoxItem { Content = Path.GetFileName(dir) });
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 读取存档列表失败", ModBase.LogLevel.Debug);
        }

        if (_worldPaths.Count == 0)
        {
            LabWorldInfo.Text = "没有找到存档。";
            return;
        }

        ComboWorld.SelectedIndex = 0;
        LabWorldInfo.Text = $"共 {_worldPaths.Count} 个存档，目录：{folder}";
    }

    private void BtnWorldRefresh_Click(object sender, MouseButtonEventArgs e) => _RefreshWorlds();

    private void BtnBackupWorld_Click(object sender, MouseButtonEventArgs e)
    {
        var index = ComboWorld.SelectedIndex;
        if (index < 0 || index >= _worldPaths.Count)
        {
            HintService.Hint("请先选择一个存档。", HintType.Error);
            return;
        }

        try
        {
            var source = _worldPaths[index];
            var folder = BackupRoot + @"Saves\";
            Directory.CreateDirectory(folder);
            var file = folder + Path.GetFileName(source) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip";
            ZipFile.CreateFromDirectory(source, file, CompressionLevel.Optimal, false);
            if (ModMain.MyMsgBox($"存档已备份：\n{file}", "备份完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(folder);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 备份存档失败", ModBase.LogLevel.Msgbox, userSummary: "备份存档失败");
        }
    }

    private void BtnOpenWorldFolder_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例。", HintType.Error);
            return;
        }

        var folder = instance.PathIndie + @"saves\";
        if (!Directory.Exists(folder))
        {
            HintService.Hint("该实例没有存档目录。", HintType.Warning);
            return;
        }

        ModBase.OpenExplorer(folder);
    }

    #endregion

    #region 截图相册

    private string? _shotFolder;
    private string[] _shotFiles = [];

    private void _RefreshShots()
    {
        _shotFiles = [];
        _shotFolder = null;
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            LabShotInfo.Text = "当前未选择实例。";
            return;
        }

        var folder = instance.PathIndie + @"screenshots\";
        if (!Directory.Exists(folder))
        {
            LabShotInfo.Text = "该实例没有截图目录。";
            return;
        }

        try
        {
            _shotFolder = folder;
            _shotFiles = Directory.GetFiles(folder, "*.png");
            var size = _shotFiles.Sum(f => new FileInfo(f).Length);
            LabShotInfo.Text = _shotFiles.Length == 0
                ? "还没有截图。"
                : $"共 {_shotFiles.Length} 张截图，合计 {_FormatSize(size)}，目录：{folder}";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 读取截图失败", ModBase.LogLevel.Debug);
            LabShotInfo.Text = "读取截图目录失败。";
        }
    }

    private void BtnShotRefresh_Click(object sender, MouseButtonEventArgs e) => _RefreshShots();

    private void BtnShotExport_Click(object sender, MouseButtonEventArgs e)
    {
        if (_shotFolder is null || _shotFiles.Length == 0)
        {
            HintService.Hint("没有可导出的截图。", HintType.Error);
            return;
        }

        try
        {
            Directory.CreateDirectory(ShotExportRoot);
            var file = ShotExportRoot + "screenshots-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip";
            using (var archive = ZipFile.Open(file, ZipArchiveMode.Create))
                foreach (var shot in _shotFiles)
                    archive.CreateEntryFromFile(shot, Path.GetFileName(shot));

            if (ModMain.MyMsgBox($"截图已打包：\n{file}", "导出完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(ShotExportRoot);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Instance] 导出截图失败", ModBase.LogLevel.Msgbox, userSummary: "导出截图失败");
        }
    }

    private void BtnOpenShotFolder_Click(object sender, MouseButtonEventArgs e)
    {
        if (_shotFolder is not null && Directory.Exists(_shotFolder))
        {
            ModBase.OpenExplorer(_shotFolder);
            return;
        }

        HintService.Hint("该实例没有截图目录。", HintType.Warning);
    }

    private static string _FormatSize(long bytes) => bytes switch
    {
        >= 1024 * 1024 => $"{bytes / 1024d / 1024d:F1} MB",
        >= 1024 => $"{bytes / 1024d:F1} KB",
        _ => $"{bytes} B"
    };

    #endregion
}
