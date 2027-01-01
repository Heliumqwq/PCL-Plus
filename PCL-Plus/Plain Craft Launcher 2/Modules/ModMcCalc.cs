using System;

namespace PCL;

/// <summary>Minecraft Java 版经验值换算（纯 BCL，可离线测试）。</summary>
public static class ModMcCalc
{
    /// <summary>从 0 级升到指定等级所需的累计经验点数。</summary>
    public static long TotalXpForLevel(int level)
    {
        if (level <= 0) return 0;
        double xp = level switch
        {
            <= 16 => (double)level * level + 6d * level,
            <= 31 => 2.5d * level * level - 40.5d * level + 360d,
            _ => 4.5d * level * level - 162.5d * level + 2220d
        };
        return (long)Math.Floor(xp);
    }

    /// <summary>指定等级升到下一级所需的经验点数。</summary>
    public static long XpToNextLevel(int level)
    {
        if (level < 0) level = 0;
        return level switch
        {
            <= 15 => 2L * level + 7,
            <= 30 => 5L * level - 38,
            _ => 9L * level - 158
        };
    }

    /// <summary>根据累计经验点数反推当前等级（向上取整边界，返回不超过 100000 的最高等级）。</summary>
    public static int LevelForTotalXp(long totalXp)
    {
        if (totalXp <= 0) return 0;
        int low = 0, high = 100000;
        while (low < high)
        {
            var mid = low + (high - low + 1) / 2;
            if (TotalXpForLevel(mid) <= totalXp) low = mid;
            else high = mid - 1;
        }
        return low;
    }

    /// <summary>游戏刻转现实秒数（20 刻 = 1 秒）。</summary>
    public static double TicksToSeconds(long ticks)
    {
        if (ticks < 0) throw new ArgumentOutOfRangeException(nameof(ticks), "游戏刻不能为负数。");
        return ticks / 20.0;
    }

    /// <summary>现实秒数转游戏刻（四舍五入）。</summary>
    public static long SecondsToTicks(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
            throw new ArgumentOutOfRangeException(nameof(seconds), "秒数必须是不小于 0 的有限数字。");
        return (long)Math.Round(seconds * 20.0, MidpointRounding.AwayFromZero);
    }

    /// <summary>按燃料燃烧时长（游戏刻）计算可烧炼的物品总数（每 200 刻烧炼 1 个）。</summary>
    public static long SmeltCount(long fuelCount, int burnTicks)
    {
        if (fuelCount < 0) throw new ArgumentOutOfRangeException(nameof(fuelCount), "燃料数量不能为负数。");
        if (burnTicks < 0) throw new ArgumentOutOfRangeException(nameof(burnTicks), "燃烧时长不能为负数。");
        return (long)((decimal)fuelCount * burnTicks / 200m);
    }

    /// <summary>酿造台换算结果：酿造批次、所需烈焰粉、总游戏刻与秒数。</summary>
    public readonly record struct BrewingPlanResult(long Batches, long BlazePowder, long Ticks, double Seconds);

    /// <summary>按药水数量估算酿造批次、烈焰粉与耗时（每批最多 3 瓶、400 刻，1 个烈焰粉可酿造 20 批）。</summary>
    public static BrewingPlanResult PlanBrewing(long potions)
    {
        if (potions < 0) throw new ArgumentOutOfRangeException(nameof(potions), "药水数量不能为负数。");
        var batches = potions / 3 + (potions % 3 == 0 ? 0 : 1);
        var powder = batches / 20 + (batches % 20 == 0 ? 0 : 1);
        var ticks = batches * 400L;
        return new BrewingPlanResult(batches, powder, ticks, ticks / 20.0);
    }

    /// <summary>物品数量换算结果：组 / 余数、潜影盒 / 余数、大箱子 / 余数。</summary>
    public readonly record struct ItemCountResult(
        long Stacks, long Remainder,
        long ShulkerBoxes, long ShulkerRemainder,
        long DoubleChests, long DoubleChestRemainder);

    /// <summary>按堆叠上限换算物品数量：潜影盒 27 格、大箱子 54 格。</summary>
    public static ItemCountResult ConvertItemCount(long count, int stackSize = 64)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count), "物品数量不能为负数。");
        if (stackSize <= 0) stackSize = 64;
        var stacks = count / stackSize;
        var remainder = count % stackSize;
        var shulkerCapacity = 27L * stackSize;
        var chestCapacity = 54L * stackSize;
        return new ItemCountResult(
            stacks, remainder,
            count / shulkerCapacity, count % shulkerCapacity,
            count / chestCapacity, count % chestCapacity);
    }
}
