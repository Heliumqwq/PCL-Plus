using System;
using System.Collections.Generic;
using System.Linq;

namespace PCL;

/// <summary>
///     Minecraft 实用计算（纯 BCL，可离线测试）：
///     信标金字塔 / 范围，以及熔炉阵列与漏斗传输效率。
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
}
