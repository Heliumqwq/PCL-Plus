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
}
