using System;
using System.Collections.Generic;
using System.Linq;

namespace PCL;

/// <summary>工具页分类（含分类下的功能项编号，对应 FormMain.PageSubType 的 Tools 段）。</summary>
public sealed record LayoutCategory(string Key, string Title, int[] Items);

/// <summary>界面布局预设：决定工具左栏显示哪些分类与功能。</summary>
public sealed record LayoutPreset(string Key, string DisplayName, string Description, int[]? VisibleItems)
{
    public bool Contains(int item) => VisibleItems is null || VisibleItems.Contains(item);
}

/// <summary>
///     界面布局预设（按多数用户习惯整理，避免所有功能都堆进同一个分类）：
///     预设仅控制「工具」页左栏的可见分类与功能项，不影响任何功能的实现与数据。
///     核心逻辑不依赖 WPF，便于离线测试。
/// </summary>
public static class ModLayoutPresets
{
    public const string DefaultKey = "standard";

    /// <summary>工具功能项编号（与 FormMain.PageSubType 的 Tools 段一致）。</summary>
    public const int ItemGameLink = 1;
    public const int ItemTest = 3;
    public const int ItemCreator = 4;
    public const int ItemInstance = 5;
    public const int ItemWeb = 6;
    public const int ItemPlugin = 7;
    public const int ItemSchematic = 8;
    public const int ItemSeed = 9;
    public const int ItemSaves = 10;
    public const int ItemModMap = 11;
    public const int ItemLog = 12;
    public const int ItemDev = 13;
    public const int ItemReplay = 14;
    public const int ItemJava = 15;
    public const int ItemTextGen = 16;
    public const int ItemWardrobe = 18;
    public const int ItemDiag = 19;
    public const int ItemRecipe = 20;
    public const int ItemImport = 21;
    public const int ItemSkinEditor = 22;
    public const int ItemAi = 23;
    public const int ItemMcp = 24;
    public const int ItemMonitor = 25;
    public const int ItemBedrock = 26;
    public const int ItemClicker = 27;
    public const int ItemPack = 28;

    /// <summary>工具页分类定义：功能按用途归类，仅确实无合适归属的放入「其他」。</summary>
    public static readonly LayoutCategory[] Categories =
    [
        new("link", "联机", [ItemGameLink]),
        new("instance", "游戏与实例", [ItemInstance, ItemSaves, ItemJava, ItemImport, ItemMonitor, ItemBedrock, ItemPack]),
        new("build", "建造与探索", [ItemSeed, ItemSchematic, ItemRecipe]),
        new("create", "创作与皮肤", [ItemCreator, ItemTextGen, ItemSkinEditor, ItemWardrobe]),
        new("modlog", "模组与日志", [ItemModMap, ItemLog, ItemDev, ItemReplay, ItemDiag]),
        new("ext", "AI 与扩展", [ItemAi, ItemMcp, ItemPlugin, ItemWeb]),
        new("other", "其他", [ItemTest, ItemClicker])
    ];

    /// <summary>全部功能项（完整布局）。</summary>
    public static readonly int[] AllItems = Categories.SelectMany(c => c.Items).Distinct().OrderBy(i => i).ToArray();

    public static readonly LayoutPreset[] Presets =
    [
        new("simple", "简洁（新手 / 轻度玩家）",
            "只保留联机、实例与存档、投影、模组依赖、日志、皮肤衣柜、网页工具与连点器等最常用入口，左栏最短。",
            [ItemGameLink, ItemTest, ItemInstance, ItemSaves, ItemSchematic, ItemModMap, ItemLog, ItemWardrobe, ItemWeb, ItemClicker]),
        new(DefaultKey, "标准（默认，适配多数玩家）",
            "在简洁基础上补齐 Java 管理、种子查找、配方查询、创作者工具、文字生成、皮肤编辑、诊断包、AI 助手、运行监控、版本打包与插件；跨启动器迁移、开发者编辑、回放查看、MCP 服务与基岩版启动属于进阶功能，默认折叠在「完整布局」中。",
            [ItemGameLink, ItemTest, ItemInstance, ItemSaves, ItemJava, ItemSeed, ItemSchematic, ItemRecipe, ItemModMap, ItemLog,
                ItemCreator, ItemTextGen, ItemSkinEditor, ItemWardrobe, ItemDiag, ItemAi, ItemMonitor, ItemPack, ItemPlugin, ItemWeb, ItemClicker]),
        new("full", "完整（全功能）",
            "显示全部分类与全部工具项，适合重度用户与调试用途。",
            null),
        new("creator", "创作者（皮肤 / 建筑 / 视频）",
            "突出创作者工具、投影预览、种子查找、配方查询、文字生成、皮肤编辑与衣柜、回放查看、开发者编辑、AI 助手与 MCP 服务。",
            [ItemGameLink, ItemInstance, ItemSaves, ItemSchematic, ItemSeed, ItemRecipe, ItemCreator, ItemTextGen, ItemSkinEditor,
                ItemWardrobe, ItemReplay, ItemDev, ItemAi, ItemMcp, ItemDiag, ItemPlugin]),
        new("modpack", "模组与整合包玩家",
            "突出实例与存档、Java 管理、模组依赖、配方查询、游戏日志、回放查看、跨启动器迁移、运行监控、版本打包、诊断包、皮肤衣柜与插件。",
            [ItemGameLink, ItemTest, ItemInstance, ItemSaves, ItemJava, ItemSeed, ItemSchematic, ItemRecipe, ItemModMap, ItemLog,
                ItemReplay, ItemImport, ItemMonitor, ItemPack, ItemDiag, ItemWardrobe, ItemPlugin, ItemWeb, ItemClicker])
    ];

    public static LayoutPreset GetPreset(string? key)
    {
        var preset = Presets.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
        return preset ?? Presets.First(p => p.Key == DefaultKey);
    }

    public static string NormalizeKey(string? key) => GetPreset(key).Key;

    /// <summary>判断某功能项在指定预设下是否显示。</summary>
    public static bool IsItemVisible(string? presetKey, int item) => GetPreset(presetKey).Contains(item);

    /// <summary>列出指定预设下至少有一个可见功能项的分类。</summary>
    public static List<LayoutCategory> GetVisibleCategories(string? presetKey)
    {
        var preset = GetPreset(presetKey);
        return Categories.Where(c => c.Items.Any(preset.Contains)).ToList();
    }

    /// <summary>按预设顺序列出可见的功能项编号。</summary>
    public static List<int> GetVisibleItems(string? presetKey)
    {
        var preset = GetPreset(presetKey);
        return Categories.SelectMany(c => c.Items).Where(preset.Contains).ToList();
    }
}
