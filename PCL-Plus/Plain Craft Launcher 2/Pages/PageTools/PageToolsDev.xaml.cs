using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PCL;

/// <summary>
///     面向开发者的游戏编辑：NBT 树编辑（level.dat / playerdata / servers.dat 等）与文本配置编辑。
/// </summary>
public partial class PageToolsDev
{
    private sealed class NbtNode
    {
        public string Name = "";
        public object? Value;
        public NbtNode? Parent;
        public object? Key;
        public string TypeName = "";
        public int Depth;
        public List<NbtNode> Children = [];
    }

    private readonly List<(string Label, string Path)> _quickNbt = [];
    private readonly List<(string Label, string Path)> _quickText = [];
    private bool _init;
    private bool _refreshing;

    private Dictionary<string, object?>? _nbtRoot;
    private NbtNode? _rootNode;
    private NbtNode? _selectedNode;
    private string? _nbtPath;
    private bool _nbtGzip;
    private TreeViewItem? _rootTreeItem;
    private bool _rebuildingTree;

    private string? _textPath;

    public PageToolsDev()
    {
        InitializeComponent();
        _init = true;
        foreach (var name in new[] { "字节 (byte)", "短整型 (short)", "整型 (int)", "长整型 (long)", "浮点 (float)", "双精度 (double)", "字符串 (string)", "复合标签 (compound)", "列表 (list，空)" })
            ComboNewType.Items.Add(new MyComboBoxItem { Content = name });
        ComboNewType.SelectedIndex = 2;
        ComboQuickFile.SelectionChanged += (_, _) =>
        {
            if (!_init || _refreshing) return;
            _UpdateQuickHint();
        };
        ComboQuickText.SelectionChanged += (_, _) =>
        {
            if (!_init || _refreshing) return;
            _UpdateQuickHint();
        };
        PageEnter += _RefreshQuickFiles;
    }

    private void _UpdateQuickHint()
    {
        // 选中列表项时不自动打开，避免误改；只提示点击对应按钮
    }

    #region 快捷文件列表

    private void _RefreshQuickFiles()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        _refreshing = true;
        ComboQuickFile.Items.Clear();
        ComboQuickText.Items.Clear();
        _quickNbt.Clear();
        _quickText.Clear();
        if (instance is null)
        {
            _refreshing = false;
            LabNbtPath.Text = "当前未选择实例，请先在启动页选择实例；也可以直接点击「浏览任意 NBT 文件…」。";
            LabTextPath.Text = "当前未选择实例，请先在启动页选择实例。";
            return;
        }

        var indie = instance.PathIndie;
        try
        {
            var saves = Path.Combine(indie, "saves");
            if (Directory.Exists(saves))
            {
                foreach (var dir in Directory.GetDirectories(saves).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    var worldName = Path.GetFileName(dir);
                    var level = Path.Combine(dir, "level.dat");
                    if (File.Exists(level)) _quickNbt.Add(($"存档 / {worldName} / level.dat", level));
                    var playerData = Path.Combine(dir, "playerdata");
                    if (Directory.Exists(playerData))
                        foreach (var dat in Directory.GetFiles(playerData, "*.dat").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(12))
                            _quickNbt.Add(($"玩家数据 / {worldName} / {Path.GetFileName(dat)}", dat));
                }
            }

            var servers = Path.Combine(indie, "servers.dat");
            if (File.Exists(servers)) _quickNbt.Add(("servers.dat（服务器列表）", servers));

            // 文本配置：实例根目录与 config 目录下的常见文本文件
            foreach (var ext in new[] { "*.txt", "*.json", "*.toml" })
                foreach (var file in Directory.GetFiles(indie, ext).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                    _quickText.Add((Path.GetFileName(file), file));
            var configDir = Path.Combine(indie, "config");
            if (Directory.Exists(configDir))
                foreach (var ext in new[] { "*.toml", "*.cfg", "*.conf", "*.json", "*.txt", "*.properties" })
                    foreach (var file in Directory.GetFiles(configDir, ext).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                        _quickText.Add(("config / " + Path.GetFileName(file), file));
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[DevEditor] 枚举快捷文件失败", ModBase.LogLevel.Debug);
        }

        foreach (var (label, _) in _quickNbt) ComboQuickFile.Items.Add(new MyComboBoxItem { Content = label });
        foreach (var (label, _) in _quickText) ComboQuickText.Items.Add(new MyComboBoxItem { Content = label });
        if (_quickNbt.Count > 0) ComboQuickFile.SelectedIndex = 0;
        if (_quickText.Count > 0) ComboQuickText.SelectedIndex = 0;
        _refreshing = false;
        LabNbtPath.Text = _nbtPath is null
            ? $"实例 {instance.Name}：找到 {_quickNbt.Count} 个可快捷打开的 NBT 文件，选择后点击「打开选中」，或浏览任意 NBT 文件。"
            : $"当前文件：{_nbtPath}（{(_nbtGzip ? "gzip 压缩" : "未压缩")}）";
        LabTextPath.Text = _textPath is null
            ? $"实例 {instance.Name}：找到 {_quickText.Count} 个可快捷打开的文本配置，选择后点击「加载选中」。"
            : $"当前文件：{_textPath}";
    }

    #endregion

    #region NBT 树编辑

    private static string _TypeName(object? value) => value switch
    {
        byte => "字节",
        short => "短整型",
        int => "整型",
        long => "长整型",
        float => "浮点",
        double => "双精度",
        byte[] => "字节数组",
        string => "字符串",
        List<object?> => "列表",
        Dictionary<string, object?> => "复合标签",
        int[] => "整型数组",
        long[] => "长整型数组",
        null => "空",
        _ => value.GetType().Name
    };

    private static string _Preview(object? value)
    {
        switch (value)
        {
            case null:
                return "null";
            case byte[] bytes:
                return $"[{bytes.Length} 字节] " + string.Join(", ", bytes.Take(12)) + (bytes.Length > 12 ? ", …" : "");
            case int[] ints:
                return $"[{ints.Length} 项] " + string.Join(", ", ints.Take(16)) + (ints.Length > 16 ? ", …" : "");
            case long[] longs:
                return $"[{longs.Length} 项] " + string.Join(", ", longs.Take(16)) + (longs.Length > 16 ? ", …" : "");
            case string text:
                return "\"" + (text.Length > 90 ? text[..90] + "…" : text) + "\"";
            case List<object?> list:
                return $"[{list.Count} 项]";
            case Dictionary<string, object?> dict:
                return $"{{{dict.Count} 项}}";
            case float f:
                return f.ToString("R", CultureInfo.InvariantCulture);
            case double d:
                return d.ToString("R", CultureInfo.InvariantCulture);
            default:
                return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }
    }

    private static bool _IsContainer(object? value) => value is Dictionary<string, object?> or List<object?>;

    private static NbtNode _BuildNode(string name, object? value, NbtNode? parent, object? key, int depth)
    {
        var node = new NbtNode { Name = name, Value = value, Parent = parent, Key = key, TypeName = _TypeName(value), Depth = depth };
        if (depth >= 32) return node;
        if (value is Dictionary<string, object?> dict)
        {
            foreach (var (k, v) in dict)
            {
                if (node.Children.Count >= 6000) break;
                node.Children.Add(_BuildNode(k, v, node, k, depth + 1));
            }
        }
        else if (value is List<object?> list)
        {
            for (var i = 0; i < list.Count && i < 6000; i++)
                node.Children.Add(_BuildNode($"[{i}]", list[i], node, i, depth + 1));
        }

        return node;
    }

    private TreeViewItem _BuildTreeItem(NbtNode node, int depth = 0)
    {
        var header = new TextBlock
        {
            Text = $"{(node.Parent is null ? "根" : node.Name)}: {node.TypeName} = {_Preview(node.Value)}",
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12
        };
        header.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1");
        var item = new TreeViewItem { Header = header, Tag = node, IsExpanded = depth < 2 };
        if (node.Children.Count > 0 && depth < 32)
            foreach (var child in node.Children) item.Items.Add(_BuildTreeItem(child, depth + 1));
        return item;
    }

    private void _RebuildTree()
    {
        if (_rootNode is null) return;
        _rebuildingTree = true;
        TreeNbt.Items.Clear();
        _rootTreeItem = _BuildTreeItem(_rootNode);
        _rootTreeItem.IsExpanded = true;
        TreeNbt.Items.Add(_rootTreeItem);
        _rebuildingTree = false;
        _selectedNode = null;
        _ShowSelected(null);
    }

    private void _ShowSelected(NbtNode? node)
    {
        _selectedNode = node;
        if (node is null)
        {
            LabNodeInfo.Text = "在上方树中选择一个标签后，可在这里查看并修改它的值。";
            TextNodeValue.Text = "";
            TextNodeValue.IsEnabled = false;
            return;
        }

        var pathParts = new List<string>();
        var cursor = node;
        while (cursor.Parent is not null)
        {
            pathParts.Add(cursor.Name);
            cursor = cursor.Parent;
        }

        pathParts.Reverse();
        LabNodeInfo.Text = $"路径：{string.Join(" / ", pathParts)}　类型：{node.TypeName}　{(node.Parent is null ? "根标签不可直接编辑" : "可直接修改值")}";
        var container = _IsContainer(node.Value);
        TextNodeValue.IsEnabled = !container && node.Parent is not null;
        TextNodeValue.Text = node.Value switch
        {
            null => "",
            byte[] bytes => string.Join(", ", bytes),
            int[] ints => string.Join(", ", ints),
            long[] longs => string.Join(", ", longs),
            string s => s,
            List<object?> list => $"[列表，共 {list.Count} 项] 请使用「添加子标签」或「删除选中标签」修改；要修改某一项请选中列表里的元素。",
            Dictionary<string, object?> dict => $"[复合标签，共 {dict.Count} 项] 请使用下方「添加子标签」或「删除选中标签」修改。",
            float f => f.ToString("R", CultureInfo.InvariantCulture),
            double d => d.ToString("R", CultureInfo.InvariantCulture),
            _ => Convert.ToString(node.Value, CultureInfo.InvariantCulture) ?? ""
        };
    }

    private void TreeNbt_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_rebuildingTree) return;
        if (e.NewValue is TreeViewItem item && item.Tag is NbtNode node) _ShowSelected(node);
        else _ShowSelected(null);
    }

    private static byte _ParseByte(string text)
    {
        text = text.Trim();
        var value = int.Parse(text, CultureInfo.InvariantCulture);
        if (value < -128 || value > 255) throw new FormatException("字节必须在 -128 ~ 255 之间");
        return unchecked((byte)(sbyte)value);
    }

    private static object? _ParseValue(int kind, string text)
    {
        text = text.Trim();
        return kind switch
        {
            0 => _ParseByte(text),
            1 => short.Parse(text, CultureInfo.InvariantCulture),
            2 => int.Parse(text, CultureInfo.InvariantCulture),
            3 => long.Parse(text, CultureInfo.InvariantCulture),
            4 => float.Parse(text, CultureInfo.InvariantCulture),
            5 => double.Parse(text, CultureInfo.InvariantCulture),
            6 => text,
            7 => new Dictionary<string, object?>(),
            8 => new List<object?>(),
            _ => throw new FormatException("未知的类型")
        };
    }

    private void _SetNodeValue(NbtNode node, object? value)
    {
        node.Value = value;
        node.TypeName = _TypeName(value);
        if (node.Parent?.Value is Dictionary<string, object?> dict && node.Key is string key) dict[key] = value;
        else if (node.Parent?.Value is List<object?> list && node.Key is int index) list[index] = value;
        else if (node.Parent is null && value is Dictionary<string, object?> root) _nbtRoot = root;
    }

    private void _OpenNbt(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                HintService.Hint("文件不存在。", HintType.Error);
                return;
            }
            var fileInfo = new FileInfo(path);
            if (fileInfo.Length > 64 * 1024 * 1024)
            {
                HintService.Hint("文件超过 64 MB，不适合在树编辑器中打开。", HintType.Error);
                return;
            }

            var root = ModNbt.ReadFile(path);
            if (root is null)
            {
                LabNbtStatus.Text = "无法读取：不是有效的 NBT 复合标签文件。";
                HintService.Hint("不是有效的 NBT 文件，或根标签不是 compound。", HintType.Error);
                return;
            }

            _nbtRoot = root;
            _nbtPath = path;
            _nbtGzip = ModNbtWriter.IsGzipFile(path);
            _rootNode = _BuildNode("root", root, null, null, 0);
            _RebuildTree();
            LabNbtPath.Text = $"文件：{path}　压缩：{(_nbtGzip ? "gzip" : "未压缩")}　大小：{fileInfo.Length:N0} 字节　根标签 {root.Count} 项";
            LabNbtStatus.Text = "已读取。修改后请点击「保存 NBT 修改」写回磁盘（会自动备份原文件）。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[DevEditor] 打开 NBT 失败", ModBase.LogLevel.Debug);
            LabNbtStatus.Text = "打开失败：" + ex.Message;
            HintService.Hint("无法解析该 NBT 文件：" + ex.Message, HintType.Error);
        }
    }

    private void BtnOpenQuick_Click(object sender, MouseButtonEventArgs e)
    {
        var index = ComboQuickFile.SelectedIndex;
        if (index < 0 || index >= _quickNbt.Count)
        {
            HintService.Hint("没有选中的快捷 NBT 文件；可以点击「浏览任意 NBT 文件…」。", HintType.Info);
            return;
        }

        _OpenNbt(_quickNbt[index].Path);
    }

    private void BtnBrowseNbt_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile(
            "NBT 文件|*.dat;*.nbt;*.schem;*.litematic;*.dat_old;*.dat-new|所有文件|*.*", "选择 NBT 文件");
        if (!string.IsNullOrWhiteSpace(path)) _OpenNbt(path);
    }

    private void BtnApplyValue_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selectedNode is null)
        {
            HintService.Hint("请先在树中选择要修改的标签。", HintType.Info);
            return;
        }

        var node = _selectedNode;
        if (node.Parent is null)
        {
            HintService.Hint("根标签不能直接替换值，请选中子标签，或用「添加子标签」。", HintType.Info);
            return;
        }

        if (_IsContainer(node.Value))
        {
            HintService.Hint("复合标签 / 列表不能直接按文本修改，请选中其子项，或使用添加 / 删除。", HintType.Info);
            return;
        }

        try
        {
            object? newValue = node.Value switch
            {
                byte => _ParseByte(TextNodeValue.Text),
                short => short.Parse(TextNodeValue.Text.Trim(), CultureInfo.InvariantCulture),
                int => int.Parse(TextNodeValue.Text.Trim(), CultureInfo.InvariantCulture),
                long => long.Parse(TextNodeValue.Text.Trim(), CultureInfo.InvariantCulture),
                float => float.Parse(TextNodeValue.Text.Trim(), CultureInfo.InvariantCulture),
                double => double.Parse(TextNodeValue.Text.Trim(), CultureInfo.InvariantCulture),
                string => TextNodeValue.Text,
                byte[] => TextNodeValue.Text.Split([',', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(_ParseByte).ToArray(),
                int[] => TextNodeValue.Text.Split([',', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => int.Parse(s.Trim(), CultureInfo.InvariantCulture)).ToArray(),
                long[] => TextNodeValue.Text.Split([',', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => long.Parse(s.Trim(), CultureInfo.InvariantCulture)).ToArray(),
                _ => node.Value
            };

            _SetNodeValue(node, newValue);
            _rootNode = _BuildNode("root", _nbtRoot, null, null, 0);
            _RebuildTree();
            LabNbtStatus.Text = $"已修改标签（{_TypeName(newValue)}），尚未写入磁盘。点击「保存 NBT 修改」后生效。";
        }
        catch (Exception ex)
        {
            LabNbtStatus.Text = "输入格式有误：" + ex.Message;
            HintService.Hint("输入格式有误：" + ex.Message, HintType.Error);
        }
    }

    private void BtnDeleteNode_Click(object sender, MouseButtonEventArgs e)
    {
        var node = _selectedNode;
        if (node is null)
        {
            HintService.Hint("请先在树中选择要删除的标签。", HintType.Info);
            return;
        }

        if (node.Parent is null)
        {
            HintService.Hint("根标签不能删除。", HintType.Info);
            return;
        }

        if (ModMain.MyMsgBox($"确定删除标签「{node.Name}」（{node.TypeName}）及其所有子标签吗？\n此操作只修改内存中的树，保存后才会写入磁盘。",
                "删除 NBT 标签", "删除", "取消") != 1)
            return;
        if (node.Parent.Value is Dictionary<string, object?> dict && node.Key is string key) dict.Remove(key);
        else if (node.Parent.Value is List<object?> list && node.Key is int index && index >= 0 && index < list.Count) list.RemoveAt(index);
        _rootNode = _BuildNode("root", _nbtRoot, null, null, 0);
        _RebuildTree();
        LabNbtStatus.Text = $"已删除标签「{node.Name}」，尚未写入磁盘。";
    }

    private void BtnAddChild_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selectedNode is null || _selectedNode.Value is not Dictionary<string, object?> dict)
        {
            HintService.Hint("请先在树中选中一个复合标签（compound），新标签会作为它的子项加入。", HintType.Info);
            return;
        }

        var key = TextNewKey.Text.Trim();
        if (key.Length == 0)
        {
            HintService.Hint("请输入新标签的名字。", HintType.Info);
            return;
        }

        if (dict.ContainsKey(key) && ModMain.MyMsgBox($"标签「{key}」已存在，是否覆盖它？", "覆盖 NBT 标签", "覆盖", "取消") != 1)
            return;
        try
        {
            var kind = Math.Clamp(ComboNewType.SelectedIndex, 0, 8);
            dict[key] = _ParseValue(kind, TextNewValue.Text);
            _rootNode = _BuildNode("root", _nbtRoot, null, null, 0);
            _RebuildTree();
            TextNewKey.Text = "";
            TextNewValue.Text = "";
            LabNbtStatus.Text = $"已向复合标签添加「{key}」（{_TypeName(dict[key])}），尚未写入磁盘。";
        }
        catch (Exception ex)
        {
            LabNbtStatus.Text = "新标签的值格式有误：" + ex.Message;
            HintService.Hint("新标签的值格式有误：" + ex.Message, HintType.Error);
        }
    }

    private void _SetExpanded(TreeViewItem item, bool expanded)
    {
        item.IsExpanded = expanded;
        foreach (var child in item.Items)
            if (child is TreeViewItem childItem) _SetExpanded(childItem, expanded);
    }

    private void BtnExpandAll_Click(object sender, MouseButtonEventArgs e)
    {
        if (_rootTreeItem is not null) _SetExpanded(_rootTreeItem, true);
    }

    private void BtnCollapseAll_Click(object sender, MouseButtonEventArgs e)
    {
        if (_rootTreeItem is null) return;
        _SetExpanded(_rootTreeItem, false);
        _rootTreeItem.IsExpanded = true;
    }

    private static void _BuildTreeText(NbtNode node, int indent, StringBuilder sb, ref int lines)
    {
        if (lines > 5000) return;
        lines++;
        var prefix = node.Parent is null ? "" : new string(' ', indent * 2) + (node.Key is int ? "[" + node.Key + "] " : node.Name + ": ");
        sb.Append(prefix).Append(node.TypeName).Append(" = ").AppendLine(_Preview(node.Value));
        foreach (var child in node.Children) _BuildTreeText(child, indent + 1, sb, ref lines);
    }

    private void BtnCopyNbt_Click(object sender, MouseButtonEventArgs e)
    {
        if (_rootNode is null)
        {
            HintService.Hint("还没有打开 NBT 文件。", HintType.Info);
            return;
        }

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# 文件：{_nbtPath}（{(_nbtGzip ? "gzip" : "未压缩")}）");
            var lines = 0;
            _BuildTreeText(_rootNode, 0, sb, ref lines);
            if (lines > 5000) sb.AppendLine("…… 节点过多，已截断");
            Clipboard.SetText(sb.ToString());
            HintService.Hint("已复制 NBT 树文本。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[DevEditor] 复制 NBT 树失败", ModBase.LogLevel.Debug);
        }
    }

    private static string _BackupFolder => ModBase.exePath + @"PCL\Backups\DevEditor\";

    private static string _BackupFile(string path)
    {
        Directory.CreateDirectory(_BackupFolder);
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        var target = Path.Combine(_BackupFolder, $"{name}.{DateTime.Now:yyyyMMdd-HHmmss-fff}{ext}.bak");
        File.Copy(path, target, true);
        return target;
    }

    private void BtnSaveNbt_Click(object sender, MouseButtonEventArgs e)
    {
        if (_nbtPath is null || _nbtRoot is null)
        {
            HintService.Hint("请先打开一个 NBT 文件。", HintType.Info);
            return;
        }

        if (ModMain.MyMsgBox($"即将把修改写回：\n{_nbtPath}\n\n原文件会先备份到 PCL\\Backups\\DevEditor。\n如果游戏正在运行或存档正被占用，请先退出游戏。确定继续吗？",
                "保存 NBT 修改", "保存", "取消") != 1)
            return;
        try
        {
            var backup = _BackupFile(_nbtPath);
            ModNbtWriter.WriteFile(_nbtPath, _nbtRoot, _nbtGzip);
            var check = ModNbt.ReadFile(_nbtPath);
            if (check is null) throw new InvalidDataException("写回后回读校验失败");
            LabNbtStatus.Text = $"已保存并回读校验通过。\n备份：{backup}";
            HintService.Hint("NBT 修改已保存。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[DevEditor] 保存 NBT 失败", ModBase.LogLevel.Debug);
            LabNbtStatus.Text = "保存失败：" + ex.Message;
            HintService.Hint("保存 NBT 失败：" + ex.Message, HintType.Error);
        }
    }

    #endregion

    #region 文本配置编辑

    private void _OpenText(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                HintService.Hint("文件不存在。", HintType.Error);
                return;
            }
            var info = new FileInfo(path);
            if (info.Length > 4 * 1024 * 1024)
            {
                HintService.Hint("文件超过 4 MB，不适合在文本编辑器中加载。", HintType.Error);
                return;
            }

            _textPath = path;
            TextFileEditor.Text = File.ReadAllText(path);
            LabTextPath.Text = $"文件：{path}　大小：{info.Length:N0} 字节　行数：{TextFileEditor.LineCount}";
            LabTextStatus.Text = "已加载。修改内容后点击「保存文本修改」写回（会自动备份原文件）。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[DevEditor] 加载文本文件失败", ModBase.LogLevel.Debug);
            LabTextStatus.Text = "加载失败：" + ex.Message;
        }
    }

    private void BtnLoadQuickText_Click(object sender, MouseButtonEventArgs e)
    {
        var index = ComboQuickText.SelectedIndex;
        if (index < 0 || index >= _quickText.Count)
        {
            HintService.Hint("没有选中的快捷文本文件。", HintType.Info);
            return;
        }

        _OpenText(_quickText[index].Path);
    }

    private void BtnBrowseText_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile(
            "文本配置文件|*.txt;*.json;*.toml;*.cfg;*.conf;*.properties;*.yml;*.yaml;*.ini|所有文件|*.*", "选择文本文件");
        if (!string.IsNullOrWhiteSpace(path)) _OpenText(path);
    }

    private void BtnSaveText_Click(object sender, MouseButtonEventArgs e)
    {
        if (_textPath is null)
        {
            HintService.Hint("请先加载一个文本文件。", HintType.Info);
            return;
        }

        if (ModMain.MyMsgBox($"即将把文本内容写回：\n{_textPath}\n\n原文件会先备份到 PCL\\Backups\\DevEditor。确定继续吗？",
                "保存文本修改", "保存", "取消") != 1)
            return;
        try
        {
            var backup = _BackupFile(_textPath);
            File.WriteAllText(_textPath, TextFileEditor.Text, new UTF8Encoding(false));
            LabTextStatus.Text = $"已保存（UTF-8 无 BOM）。\n备份：{backup}";
            HintService.Hint("文本修改已保存。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[DevEditor] 保存文本失败", ModBase.LogLevel.Debug);
            LabTextStatus.Text = "保存失败：" + ex.Message;
            HintService.Hint("保存文本失败：" + ex.Message, HintType.Error);
        }
    }

    #endregion
}
