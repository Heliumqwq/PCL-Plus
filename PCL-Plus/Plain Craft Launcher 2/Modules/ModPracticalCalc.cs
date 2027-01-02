using System;
using System.Collections.Generic;
using System.Linq;

namespace PCL;

/// <summary>
///     Minecraft 实用计算（纯 BCL，可离线测试）：
///     信标金字塔 / 范围、熔炉阵列与漏斗传输效率、下界传送门坐标换算与红石比较器信号强度。
/// </summary>
public static class ModPracticalCalc
{
    // ===== 信标 =====

    public static readonly int[] BeaconRanges = [20, 30, 40, 50];
    public static readonly int[] BeaconLayerSides = [3, 5, 7, 9];
    public static readonly int[] BeaconTotals = [9, 34, 83, 164];

    public static int BeaconRange(int level)
    {
        if (level < 1 || level > 4) throw new ArgumentOutOfRangeException(nameof(level), "信标等级必须在 1 到 4 之间。");
        return BeaconRanges[level - 1];
    }

    public static int BeaconBlockTotal(int level)
    {
        if (level < 1 || level > 4) throw new ArgumentOutOfRangeException(nameof(level), "信标等级必须在 1 到 4 之间。");
        return BeaconTotals[level - 1];
    }

    /// <summary>返回从底层到顶层的各层方块数量（例如 2 级为 [9, 25]）。</summary>
    public static int[] BeaconLayers(int level)
    {
        if (level < 1 || level > 4) throw new ArgumentOutOfRangeException(nameof(level), "信标等级必须在 1 到 4 之间。");
        return Enumerable.Range(0, level).Select(i => BeaconLayerSides[i] * BeaconLayerSides[i]).ToArray();
    }

    public static string FormatBeacon(int level)
    {
        if (level < 1 || level > 4) return "输入无效：信标等级必须在 1 到 4 之间。";
        var layers = BeaconLayers(level);
        var detail = string.Join(" + ", Enumerable.Range(0, level)
            .Select(i => $"{BeaconLayerSides[i]}×{BeaconLayerSides[i]}={layers[i]}"));
        return
            $"信标等级 {level}：需要矿物方块 {BeaconBlockTotal(level)} 个（{detail}）\n" +
            $"作用范围：半径 {BeaconRange(level)} 格\n" +
            "可用底座方块：铁块、金块、钻石块、绿宝石块或下界合金块（同一座金字塔需使用同一种矿物块）\n" +
            "提示：信标放在金字塔顶层中央，上方需要留出透明方块空间。";
    }

    // ===== 熔炉与漏斗 =====

    public const int FurnaceTicksPerItem = 200;
    public const int HopperTicksPerItem = 8;
    public const int CoalSmeltCount = 8;

    /// <summary>单台熔炉每分钟烧炼数量（1 个 / 10 秒 = 6 个 / 分钟）。</summary>
    public static double FurnaceItemsPerMinute(int furnaces)
    {
        if (furnaces < 0) throw new ArgumentOutOfRangeException(nameof(furnaces), "熔炉数量不能为负数。");
        return furnaces * 6d;
    }

    public static double FurnaceItemsPerHour(int furnaces) => FurnaceItemsPerMinute(furnaces) * 60d;

    /// <summary>漏斗传输速率：每 8 刻 1 个物品 = 2.5 个 / 秒 = 150 个 / 分钟。</summary>
    public static double HopperItemsPerMinute() => 1200d / HopperTicksPerItem;

    /// <summary>按熔炉数量估算输入漏斗数量（每 25 台熔炉约需 1 个漏斗）。</summary>
    public static int HoppersNeeded(int furnaces)
    {
        if (furnaces < 0) throw new ArgumentOutOfRangeException(nameof(furnaces), "熔炉数量不能为负数。");
        if (furnaces == 0) return 0;
        return (int)Math.Ceiling(furnaces * 6d / HopperItemsPerMinute());
    }

    /// <summary>烧炼指定数量物品所需秒数（每台熔炉每 10 秒烧炼 1 个，向上取整批数）。</summary>
    public static double SmeltSeconds(long items, int furnaces)
    {
        if (items < 0) throw new ArgumentOutOfRangeException(nameof(items), "物品数量不能为负数。");
        if (furnaces < 0) throw new ArgumentOutOfRangeException(nameof(furnaces), "熔炉数量不能为负数。");
        if (items == 0 || furnaces == 0) return 0;
        var batches = (items + furnaces - 1) / furnaces;
        return batches * 10d;
    }

    public static long CoalNeeded(long items)
    {
        if (items < 0) throw new ArgumentOutOfRangeException(nameof(items), "物品数量不能为负数。");
        return (items + CoalSmeltCount - 1) / CoalSmeltCount;
    }

    public static string FormatFurnace(int furnaces, long items)
    {
        if (furnaces <= 0) return "输入无效：熔炉数量必须是大于 0 的整数。";
        if (items < 0) return "输入无效：物品数量必须是不小于 0 的整数。";
        var perMinute = FurnaceItemsPerMinute(furnaces);
        var perHour = FurnaceItemsPerHour(furnaces);
        var hoppers = HoppersNeeded(furnaces);
        if (items == 0)
            return $"{furnaces} 台熔炉：每分钟可烧炼 {perMinute:0.##} 个，每小时 {perHour:0.##} 个；输入至少需要 {hoppers} 个漏斗。";
        var seconds = SmeltSeconds(items, furnaces);
        var coal = CoalNeeded(items);
        var minutes = seconds / 60d;
        return
            $"{furnaces} 台熔炉：每分钟可烧炼 {perMinute:0.##} 个，每小时 {perHour:0.##} 个\n" +
            $"烧炼 {items} 个物品需要 {seconds:0.##} 秒（约 {minutes:0.##} 分钟），至少需要煤炭 / 木炭 {coal} 个\n" +
            $"输入至少需要 {hoppers} 个漏斗（漏斗速率约 {HopperItemsPerMinute():0.##} 个/秒，每 25 台熔炉约需 1 个漏斗）";
    }

    // ===== 下界传送门坐标 =====

    /// <summary>主世界 → 下界：坐标除以 8 并向下取整；下界 → 主世界：坐标乘以 8。</summary>
    public static (long X, long Z) PortalTarget(int x, int z, bool fromOverworld)
    {
        if (fromOverworld)
            return ((long)Math.Floor(x / 8d), (long)Math.Floor(z / 8d));
        return (x * 8L, z * 8L);
    }

    /// <summary>在目标维度寻找已有传送门的搜索半径：目标为下界 16 格，目标为主世界 128 格。</summary>
    public static int PortalSearchRadius(bool targetIsOverworld) => targetIsOverworld ? 128 : 16;

    public static string FormatPortal(int x, int z, bool fromOverworld)
    {
        var target = PortalTarget(x, z, fromOverworld);
        var sourceName = fromOverworld ? "主世界" : "下界";
        var targetName = fromOverworld ? "下界" : "主世界";
        var radius = PortalSearchRadius(!fromOverworld);
        var rule = fromOverworld ? "坐标除以 8 并向下取整" : "坐标乘以 8";
        return
            $"当前维度：{sourceName}（X={x}, Z={z}）\n" +
            $"对应{targetName}坐标：X={target.X}, Z={target.Z}（{rule}，Y 坐标保持不变）\n" +
            $"传送门搜索：进入{targetName}后会在对应坐标半径 {radius} 格范围内寻找已有传送门\n" +
            "提示：建议在主世界与下界换算后的对应坐标附近各建一座传送门，可避免串门或额外生成新传送门。";
    }

    // ===== 红石比较器信号强度 =====

    public static readonly string[] ComparatorContainerNames =
    [
        "箱子 / 木桶 / 潜影盒（27 格）",
        "大箱子（54 格）",
        "漏斗（5 格）",
        "发射器 / 投掷器（9 格）",
        "熔炉 / 烟熏炉 / 高炉（3 格）"
    ];

    public static readonly int[] ComparatorContainerSlots = [27, 54, 5, 9, 3];

    /// <summary>
    ///     容器比较器信号强度：空容器为 0，否则为 floor(1 + 14 × 装满度)，范围 1–15。
    ///     装满度 = 物品总数 / (格子数 × 单格堆叠上限)。
    /// </summary>
    public static int ComparatorSignal(int slots, long items, int maxStack)
    {
        if (slots <= 0) throw new ArgumentOutOfRangeException(nameof(slots), "容器格数必须大于 0。");
        if (maxStack <= 0) throw new ArgumentOutOfRangeException(nameof(maxStack), "堆叠上限必须大于 0。");
        if (items < 0) throw new ArgumentOutOfRangeException(nameof(items), "物品数量不能为负数。");
        if (items == 0) return 0;
        var capacity = slots * (long)maxStack;
        var fullness = Math.Min(1d, items / (double)capacity);
        return Math.Clamp((int)Math.Floor(1 + 14 * fullness), 1, 15);
    }

    public static string FormatComparator(int containerIndex, long items, int maxStack)
    {
        if (containerIndex < 0 || containerIndex >= ComparatorContainerSlots.Length)
            return "输入无效：未知的容器类型。";
        if (items < 0) return "输入无效：物品数量必须是不小于 0 的整数。";
        if (maxStack <= 0) return "输入无效：堆叠上限必须大于 0。";
        var slots = ComparatorContainerSlots[containerIndex];
        var capacity = slots * (long)maxStack;
        if (items > capacity)
            return $"输入无效：{ComparatorContainerNames[containerIndex]}最多容纳 {capacity} 个物品（{slots} 格 × {maxStack}）。";
        var signal = ComparatorSignal(slots, items, maxStack);
        var fullness = capacity == 0 ? 0 : items * 100d / capacity;
        return
            $"容器：{ComparatorContainerNames[containerIndex]}\n" +
            $"物品：{items} 个（堆叠上限 {maxStack}）　容量：{capacity} 个（已装满 {fullness:0.##}%）\n" +
            $"红石比较器信号强度：{signal} 格（范围 0–15）\n" +
            "提示：信号强度 = 向下取整(1 + 14 × 装满度)，空容器为 0；可用于检测容器是否已满或作为物品计数。";
    }
}
