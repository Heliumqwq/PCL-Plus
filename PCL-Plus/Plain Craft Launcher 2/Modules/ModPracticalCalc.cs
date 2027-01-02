using System;
using System.Collections.Generic;
using System.Linq;

namespace PCL;

/// <summary>
///     Minecraft 实用计算（纯 BCL，可离线测试）：
///     信标金字塔 / 范围、熔炉阵列与漏斗传输效率、下界传送门坐标换算、红石比较器信号强度、
///     像素圆生成、两点距离 / 方位计算、矿石分布查询、附魔台书架、火把亮度防刷怪、装备耐久、
///     红石信号与中继器、盔甲减伤、爆炸伤害计算以及方块挖掘时间计算。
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

    // ===== 像素圆生成 =====

    /// <summary>按直径生成像素圆，从上到下返回每一行应放置的方块数量。</summary>
    public static int[] PixelCircleRows(int diameter)
    {
        if (diameter < 3 || diameter > 99)
            throw new ArgumentOutOfRangeException(nameof(diameter), "圆的直径必须在 3 到 99 之间。");
        var radius = diameter / 2d;
        var radiusSq = radius * radius + 1e-9;
        var even = diameter % 2 == 0;
        var rows = new int[diameter];
        for (var i = 0; i < diameter; i++)
        {
            var y = even ? i + 0.5 - diameter / 2d : i - diameter / 2;
            var count = 0;
            for (var j = 0; j < diameter; j++)
            {
                var x = even ? j + 0.5 - diameter / 2d : j - diameter / 2;
                if (x * x + y * y <= radiusSq) count++;
            }

            rows[i] = count;
        }

        return rows;
    }

    public static int PixelCircleBlocks(int diameter) => PixelCircleRows(diameter).Sum();

    public static string FormatPixelCircle(int diameter)
    {
        if (diameter < 3 || diameter > 99)
            return "输入无效：圆的直径必须是 3 到 99 之间的整数。";
        var rows = PixelCircleRows(diameter);
        return
            $"直径 {diameter} 的像素圆：共需 {rows.Sum()} 个方块\n" +
            $"从上到下每行宽度：{string.Join(", ", rows)}\n" +
            "提示：按每行宽度在对应行居中摆放即可；大直径建议先用方块搭轮廓再填充。";
    }

    // ===== 两点距离与方位 =====

    public static double HorizontalDistance(int x1, int z1, int x2, int z2)
    {
        var dx = (double)x2 - x1;
        var dz = (double)z2 - z1;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    public static int ManhattanDistance(int x1, int z1, int x2, int z2)
        => Math.Abs(x2 - x1) + Math.Abs(z2 - z1);

    /// <summary>按 Minecraft 坐标系返回 8 方位（北为 -Z，东为 +X）。</summary>
    public static string CompassDirection(int x1, int z1, int x2, int z2)
    {
        if (x1 == x2 && z1 == z2) return "原地";
        var dx = (double)x2 - x1;
        var dz = (double)z2 - z1;
        var angle = Math.Atan2(dx, -dz) * 180d / Math.PI;
        if (angle < 0) angle += 360d;
        var names = new[] { "正北", "东北", "正东", "东南", "正南", "西南", "正西", "西北" };
        return names[(int)Math.Round(angle / 45d) % 8];
    }

    public static string FormatDistance(int x1, int z1, int x2, int z2)
    {
        var dx = x2 - x1;
        var dz = z2 - z1;
        var distance = HorizontalDistance(x1, z1, x2, z2);
        var manhattan = ManhattanDistance(x1, z1, x2, z2);
        var direction = CompassDirection(x1, z1, x2, z2);
        var walkSeconds = distance / 4.317d;
        var sprintSeconds = distance / 5.612d;
        return
            $"起点（{x1}, {z1}）→ 终点（{x2}, {z2}）：ΔX={dx}, ΔZ={dz}\n" +
            $"直线距离：{distance:0.##} 格　曼哈顿距离：{manhattan} 格\n" +
            $"方位：{direction}（北为 -Z，东为 +X）\n" +
            $"预计步行约 {walkSeconds:0.##} 秒，疾跑约 {sprintSeconds:0.##} 秒";
    }

    // ===== 矿石分布查询（Java 版 1.18+） =====

    public sealed record OreDistribution(string Name, string Dimension, string Range, string Best, string Tip);

    public static readonly OreDistribution[] Ores =
    [
        new("煤炭", "主世界", "Y 0 ~ 256", "Y 96 附近最多", "山地 Y 96 左右或洞穴中都能找到，木镐及以上即可开采。"),
        new("铁", "主世界", "Y -64 ~ 72（山地高处也有少量）", "Y 16 附近较多", "建议在 Y 16 左右或山地高处寻找，石镐及以上即可开采。"),
        new("铜", "主世界", "Y -16 ~ 112", "Y 48 附近最多", "建议在 Y 48 左右寻找，石镐及以上即可开采。"),
        new("金", "主世界", "Y -64 ~ 32（恶地额外在 Y 32 ~ 256 生成）", "Y -16 附近最多", "建议在 Y -16 左右寻找，恶地高处也有分布，铁镐及以上即可开采。"),
        new("红石", "主世界", "Y -64 ~ 16", "越靠近底部越多，建议 Y -59 ~ -64", "深层矿洞中较多，铁镐及以上即可开采。"),
        new("青金石", "主世界", "Y -64 ~ 64", "Y 0 附近最多", "建议在 Y 0 左右寻找，石镐及以上即可开采。"),
        new("钻石", "主世界", "Y -64 ~ 16", "越靠近底部越多，建议 Y -59 ~ -64", "注意避开基岩与岩浆湖，铁镐及以上即可开采。"),
        new("绿宝石", "主世界（山地）", "Y -16 ~ 320", "越高越多，建议 Y 232 以上", "仅在山地生物群系生成，铁镐及以上即可开采。"),
        new("下界石英", "下界", "Y 10 ~ 117", "各高度较均匀", "沿下界岩开凿即可大量获取，木镐及以上即可开采。"),
        new("远古残骸", "下界", "Y 8 ~ 119", "Y 15 附近概率最高", "每区块最多生成 5 个，建议在 Y 15 左右用床或 TNT 炸矿，钻石镐及以上可开采。"),
        new("下界金矿", "下界", "Y 10 ~ 117", "各高度均可见", "分布广泛，铁镐及以上即可开采；掉落金粒，时运可增加产量。")
    ];

    public static string FormatOre(int index)
    {
        if (index < 0 || index >= Ores.Length) return "输入无效：未知的矿石类型。";
        var ore = Ores[index];
        return
            $"矿石：{ore.Name}（{ore.Dimension}）\n" +
            $"生成高度：{ore.Range}\n" +
            $"高概率高度：{ore.Best}\n" +
            $"挖掘建议：{ore.Tip}\n" +
            "说明：以上为 Java 版 1.18 及以后版本的分布规律，不同版本或模组可能有所调整。";
    }

    // ===== 附魔台书架计算 =====

    public const int EnchantMaxBookshelves = 15;

    public static string FormatEnchantTable(int bookshelves)
    {
        if (bookshelves < 0 || bookshelves > EnchantMaxBookshelves)
            return "输入无效：已放置书架数量必须是 0 到 15 之间的整数。";
        var remaining = EnchantMaxBookshelves - bookshelves;
        var status = remaining == 0
            ? "已满足 30 级附魔的书架要求，可以刷新出最高 30 级附魔。"
            : $"距离 30 级附魔还差 {remaining} 个书架（需要 {EnchantMaxBookshelves} 个）。";
        return
            $"已放置书架：{bookshelves} / {EnchantMaxBookshelves}\n" +
            $"{status}\n" +
            "摆放要求：\n" +
            "- 附魔台放在中间，书架放在周围 5×5 范围内（与附魔台同层或高一格）\n" +
            "- 书架与附魔台之间需留出空气，中间隔一格\n" +
            "- 附魔台周围最多计入 15 个书架，多放不会继续提升\n" +
            "- 书架可搭成两层书架墙，四角同样可以放置";
    }

    // ===== 火把亮度与防刷怪间距 =====

    public sealed record LightSource(string Name, int Level);

    public static readonly LightSource[] LightSources =
    [
        new("火把 / 末地烛", 14),
        new("灵魂火把", 10),
        new("红石火把", 7),
        new("萤石 / 海晶灯 / 灯笼 / 菌光体 / 蛙明灯", 15),
        new("营火", 15),
        new("岩浆块", 3)
    ];

    /// <summary>光照每远离光源 1 格（曼哈顿距离）衰减 1 级，最低为 0。</summary>
    public static int LightLevelAt(int sourceLevel, int distance)
    {
        if (sourceLevel < 0) throw new ArgumentOutOfRangeException(nameof(sourceLevel), "光源亮度不能为负数。");
        if (distance < 0) throw new ArgumentOutOfRangeException(nameof(distance), "距离不能为负数。");
        return Math.Max(0, sourceLevel - distance);
    }

    /// <summary>保证光照不低于 minLight 时，离光源的最大曼哈顿距离（也是正方形网格的最大安全间距）。</summary>
    public static int SafeLightRadius(int sourceLevel, int minLight)
    {
        if (sourceLevel < 0) throw new ArgumentOutOfRangeException(nameof(sourceLevel), "光源亮度不能为负数。");
        if (minLight < 0) throw new ArgumentOutOfRangeException(nameof(minLight), "最低亮度不能为负数。");
        return Math.Max(0, sourceLevel - minLight);
    }

    /// <summary>modern 为 true 表示 1.18+（敌对生物仅在亮度 0 生成），否则为 1.18 前（亮度 ≤7 生成）。</summary>
    public static string FormatLight(int sourceIndex, bool modern)
    {
        if (sourceIndex < 0 || sourceIndex >= LightSources.Length) return "输入无效：未知的光源类型。";
        var source = LightSources[sourceIndex];
        var minLight = modern ? 1 : 8;
        var radius = SafeLightRadius(source.Level, minLight);
        var rule = modern ? "1.18+（敌对生物仅在亮度 0 生成，需保持亮度 ≥ 1）" : "1.18 前（敌对生物在亮度 ≤ 7 生成，需保持亮度 ≥ 8）";
        return
            $"光源：{source.Name}（亮度 {source.Level}）\n" +
            $"防刷怪规则：{rule}\n" +
            $"最大安全距离：离光源 {radius} 格（曼哈顿距离）\n" +
            $"正方形网格建议间距：每隔 {radius} 格放置一个光源（最远点曼哈顿距离不超过 {radius}）\n" +
            "提示：光照每远离光源 1 格衰减 1 级，实际会被方块遮挡；屋顶与洞穴顶部也需要照亮。";
    }

    // ===== 装备耐久与经验修补 =====

    /// <summary>耐久附魔平均可用次数 = 最大耐久 × (等级 + 1)，等级范围 0–3。</summary>
    public static long UnbreakingExpectedUses(int durability, int level)
    {
        if (durability <= 0) throw new ArgumentOutOfRangeException(nameof(durability), "最大耐久必须大于 0。");
        if (level < 0 || level > 3) throw new ArgumentOutOfRangeException(nameof(level), "耐久附魔等级必须在 0 到 3 之间。");
        return durability * (long)(level + 1);
    }

    /// <summary>经验修补每 1 点经验修复 2 点耐久，向上取整。</summary>
    public static long MendingXpForRepair(int missingDurability)
    {
        if (missingDurability < 0) throw new ArgumentOutOfRangeException(nameof(missingDurability), "已损失耐久不能为负数。");
        return (missingDurability + 1L) / 2L;
    }

    public static string FormatDurability(int durability, int unbreakingLevel, int missingDurability)
    {
        if (durability <= 0 || durability > 100000)
            return "输入无效：最大耐久必须是 1 到 100000 之间的整数。";
        if (unbreakingLevel < 0 || unbreakingLevel > 3)
            return "输入无效：耐久附魔等级必须在 0 到 3 之间。";
        if (missingDurability < 0 || missingDurability > durability)
            return "输入无效：已损失耐久必须是 0 到最大耐久之间的整数。";
        var expected = UnbreakingExpectedUses(durability, unbreakingLevel);
        var chance = unbreakingLevel == 0 ? "100%" : $"{100d / (unbreakingLevel + 1):0.##}%";
        var xp = MendingXpForRepair(missingDurability);
        return
            $"装备最大耐久：{durability}，当前剩余耐久：{durability - missingDurability}\n" +
            $"耐久附魔：{(unbreakingLevel == 0 ? "无" : $"{unbreakingLevel} 级")}（每次消耗耐久概率 {chance}）\n" +
            $"平均可用次数：约 {expected} 次（未附魔 {durability} 次）\n" +
            $"经验修补：已损失 {missingDurability} 点耐久，修满约需 {xp} 点经验（每 1 点经验修复 2 点耐久）";
    }

    // ===== 红石信号与中继器 =====

    /// <summary>红石粉每格衰减 1 级；dustBlocks 为红石粉格数（第 1 格信号等于起始强度）。</summary>
    public static int RedstoneSignalAt(int startStrength, int dustBlocks)
    {
        if (startStrength < 1 || startStrength > 15)
            throw new ArgumentOutOfRangeException(nameof(startStrength), "起始信号强度必须在 1 到 15 之间。");
        if (dustBlocks < 0) throw new ArgumentOutOfRangeException(nameof(dustBlocks), "红石粉格数不能为负数。");
        if (dustBlocks == 0) return 0;
        return Math.Max(0, startStrength - (dustBlocks - 1));
    }

    /// <summary>信号最多传输 startStrength 格，超过后每个中继器恢复为 15 级并延长 15 格。</summary>
    public static int RepeatersNeeded(int startStrength, int dustBlocks)
    {
        if (startStrength < 1 || startStrength > 15)
            throw new ArgumentOutOfRangeException(nameof(startStrength), "起始信号强度必须在 1 到 15 之间。");
        if (dustBlocks < 0) throw new ArgumentOutOfRangeException(nameof(dustBlocks), "红石粉格数不能为负数。");
        if (dustBlocks <= startStrength) return 0;
        return (int)Math.Ceiling((dustBlocks - startStrength) / 15d);
    }

    public static string FormatRedstone(int startStrength, int dustBlocks)
    {
        if (startStrength < 1 || startStrength > 15)
            return "输入无效：起始信号强度必须是 1 到 15 之间的整数。";
        if (dustBlocks < 0 || dustBlocks > 10000)
            return "输入无效：红石粉格数必须是 0 到 10000 之间的整数。";
        if (dustBlocks == 0) return "红石粉格数为 0：没有可传输的红石粉，无需中继器。";
        var end = RedstoneSignalAt(startStrength, dustBlocks);
        var repeaters = RepeatersNeeded(startStrength, dustBlocks);
        return
            $"红石粉格数：{dustBlocks} 格，起始信号强度：{startStrength} 级\n" +
            $"末端信号强度：{end} 级（每格红石粉衰减 1 级）\n" +
            $"所需中继器：{repeaters} 个（信号最多从 {startStrength} 级传输 {startStrength} 格，每个中继器恢复为 15 级并再延长 15 格）\n" +
            "提示：中继器本身占 1 格并具有 1–4 刻可调延迟；实际信号还会被方块阻挡或分流。";
    }

    // ===== 盔甲减伤（Java 版） =====

    public static double EffectiveArmor(double armor, double toughness, double damage)
    {
        if (double.IsNaN(armor) || double.IsInfinity(armor) || armor < 0)
            throw new ArgumentOutOfRangeException(nameof(armor), "护甲值必须是不小于 0 的有限数值。");
        if (double.IsNaN(toughness) || double.IsInfinity(toughness) || toughness < 0)
            throw new ArgumentOutOfRangeException(nameof(toughness), "盔甲韧性必须是不小于 0 的有限数值。");
        if (double.IsNaN(damage) || double.IsInfinity(damage) || damage < 0)
            throw new ArgumentOutOfRangeException(nameof(damage), "伤害值必须是不小于 0 的有限数值。");
        var factor = 2d + toughness / 4d;
        var reduced = armor - damage / factor;
        return Math.Clamp(reduced, armor * 0.2d, 20d);
    }

    public static double DamageAfterArmor(double armor, double toughness, double damage)
        => damage * (1d - EffectiveArmor(armor, toughness, damage) / 25d);

    public static string FormatArmor(double armor, double toughness, double damage)
    {
        if (double.IsNaN(armor) || double.IsInfinity(armor) || armor < 0 || armor > 100)
            return "输入无效：护甲值必须是 0 到 100 之间的数值。";
        if (double.IsNaN(toughness) || double.IsInfinity(toughness) || toughness < 0 || toughness > 100)
            return "输入无效：盔甲韧性必须是 0 到 100 之间的数值。";
        if (double.IsNaN(damage) || double.IsInfinity(damage) || damage < 0 || damage > 100000)
            return "输入无效：伤害值必须是 0 到 100000 之间的数值。";
        var effective = EffectiveArmor(armor, toughness, damage);
        var final = DamageAfterArmor(armor, toughness, damage);
        var reduction = effective / 25d * 100d;
        return
            $"盔甲值：{armor:0.##}，盔甲韧性：{toughness:0.##}，原始伤害：{damage:0.##}\n" +
            $"有效护甲值：{effective:0.##}（上限 20）\n" +
            $"减伤比例：{reduction:0.##}%，实际受到伤害：{final:0.##}\n" +
            "提示：Java 版有效护甲 = clamp(护甲 - 伤害 / (2 + 韧性 / 4), 护甲 × 20%, 20)，减伤 = 有效护甲 / 25；保护附魔会在此基础上进一步减伤。";
    }

    // ===== 爆炸伤害（Java 版 Wiki 公式） =====

    public sealed record ExplosiveType(string Name, double Power);

    public static readonly ExplosiveType[] Explosives =
    [
        new("TNT / TNT 矿车（基础威力）", 4),
        new("苦力怕", 3),
        new("高压苦力怕", 6),
        new("末影水晶", 6),
        new("床 / 重生锚（错误维度）", 5),
        new("恶魂火球", 1),
        new("凋灵（生成时）", 7),
        new("凋灵头颅", 1),
        new("自定义威力", -1)
    ];

    public sealed record ExplosionDamageResult(
        double Power, double Distance, double ExposurePercent,
        double RawDamage, double DifficultyDamage,
        double EffectiveArmor, double ArmorReductionPercent, double AfterArmor,
        double EnchantmentReductionPercent, double AfterEnchantment,
        double ResistanceReductionPercent, double FinalDamage);

    /// <summary>
    ///     Wiki 公式：impact = (1 - distance / (2 × power)) × exposure；
    ///     damage = (float)((impact² + impact) / 2 × 7 × (2 × power) + 1)。
    ///     exposurePercent 为 0–100；距离超过 2 × power 时不受爆炸影响，返回 0。
    /// </summary>
    public static double ExplosionRawDamage(double power, double distance, double exposurePercent)
    {
        if (double.IsNaN(power) || double.IsInfinity(power) || power <= 0 || power > 100)
            throw new ArgumentOutOfRangeException(nameof(power), "爆炸威力必须是大于 0 且不超过 100 的数值。");
        if (double.IsNaN(distance) || double.IsInfinity(distance) || distance < 0 || distance > 1000)
            throw new ArgumentOutOfRangeException(nameof(distance), "距离必须是 0 到 1000 之间的数值。");
        if (double.IsNaN(exposurePercent) || double.IsInfinity(exposurePercent) || exposurePercent < 0 || exposurePercent > 100)
            throw new ArgumentOutOfRangeException(nameof(exposurePercent), "暴露度必须是 0 到 100 之间的数值。");
        if (distance > 2d * power) return 0d;
        var exposure = exposurePercent / 100d;
        var impact = (1d - distance / (2d * power)) * exposure;
        return (float)(((impact * impact + impact) / 2d) * 7d * (2d * power) + 1d);
    }

    /// <summary>难度：0 和平（0）、1 简单（min(伤害/2+1, 伤害)）、2 普通（伤害）、3 困难（伤害 × 1.5）。</summary>
    public static double ExplosionDifficultyDamage(double rawDamage, int difficulty)
    {
        if (double.IsNaN(rawDamage) || double.IsInfinity(rawDamage) || rawDamage < 0)
            throw new ArgumentOutOfRangeException(nameof(rawDamage), "原始伤害必须是不小于 0 的有限数值。");
        return difficulty switch
        {
            0 => 0d,
            1 => Math.Min(rawDamage / 2d + 1d, rawDamage),
            2 => rawDamage,
            3 => rawDamage * 1.5d,
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty), "难度必须是 0 到 3（和平 / 简单 / 普通 / 困难）。")
        };
    }

    /// <summary>保护每级 1 EPF（4%），爆炸保护每级 2 EPF（8%），合计 EPF 封顶 20（80%）。</summary>
    public static double EnchantmentReductionPercent(int protectionLevels, int blastProtectionLevels)
    {
        if (protectionLevels < 0) throw new ArgumentOutOfRangeException(nameof(protectionLevels), "保护等级不能为负数。");
        if (blastProtectionLevels < 0) throw new ArgumentOutOfRangeException(nameof(blastProtectionLevels), "爆炸保护等级不能为负数。");
        var epf = Math.Min(20, protectionLevels + 2 * blastProtectionLevels);
        return epf * 4d;
    }

    /// <summary>抗性提升每级减少 20%，5 级及以上达到 100%（免疫）。</summary>
    public static double ResistanceReductionPercent(int resistanceLevel)
    {
        if (resistanceLevel < 0) throw new ArgumentOutOfRangeException(nameof(resistanceLevel), "抗性提升等级不能为负数。");
        return Math.Min(100d, resistanceLevel * 20d);
    }

    public static ExplosionDamageResult CalculateExplosion(double power, double distance, double exposurePercent,
        double armor, double toughness, int protectionLevels, int blastProtectionLevels, int resistanceLevel,
        int difficulty)
    {
        if (double.IsNaN(armor) || double.IsInfinity(armor) || armor < 0 || armor > 100)
            throw new ArgumentOutOfRangeException(nameof(armor), "护甲值必须是 0 到 100 之间的数值。");
        if (double.IsNaN(toughness) || double.IsInfinity(toughness) || toughness < 0 || toughness > 100)
            throw new ArgumentOutOfRangeException(nameof(toughness), "盔甲韧性必须是 0 到 100 之间的数值。");
        if (protectionLevels < 0 || protectionLevels > 100)
            throw new ArgumentOutOfRangeException(nameof(protectionLevels), "保护等级必须是 0 到 100 之间的整数。");
        if (blastProtectionLevels < 0 || blastProtectionLevels > 100)
            throw new ArgumentOutOfRangeException(nameof(blastProtectionLevels), "爆炸保护等级必须是 0 到 100 之间的整数。");
        if (resistanceLevel < 0 || resistanceLevel > 5)
            throw new ArgumentOutOfRangeException(nameof(resistanceLevel), "抗性提升等级必须是 0 到 5 之间的整数。");
        if (difficulty < 0 || difficulty > 3)
            throw new ArgumentOutOfRangeException(nameof(difficulty), "难度必须是 0 到 3（和平 / 简单 / 普通 / 困难）。");

        var raw = ExplosionRawDamage(power, distance, exposurePercent);
        var diff = ExplosionDifficultyDamage(raw, difficulty);
        var effectiveArmor = diff > 0 ? EffectiveArmor(armor, toughness, diff) : 0d;
        var armorPct = effectiveArmor / 25d * 100d;
        var afterArmor = diff > 0 ? diff * (1d - effectiveArmor / 25d) : 0d;
        var enchPct = EnchantmentReductionPercent(protectionLevels, blastProtectionLevels);
        var afterEnch = afterArmor * (1d - enchPct / 100d);
        var resPct = ResistanceReductionPercent(resistanceLevel);
        var final = afterEnch * (1d - resPct / 100d);
        return new ExplosionDamageResult(power, distance, exposurePercent, raw, diff, effectiveArmor, armorPct,
            afterArmor, enchPct, afterEnch, resPct, final);
    }

    public static string FormatExplosion(int explosiveIndex, double customPower, double distance,
        double exposurePercent, double armor, double toughness, int protectionLevels,
        int blastProtectionLevels, int resistanceLevel, int difficulty)
    {
        if (explosiveIndex < 0 || explosiveIndex >= Explosives.Length)
            return "输入无效：未知的爆炸物类型。";
        var explosive = Explosives[explosiveIndex];
        var power = explosive.Power > 0 ? explosive.Power : customPower;
        if (double.IsNaN(power) || double.IsInfinity(power) || power <= 0 || power > 100)
            return "输入无效：爆炸威力必须是大于 0 且不超过 100 的数值。";
        if (double.IsNaN(distance) || double.IsInfinity(distance) || distance < 0 || distance > 1000)
            return "输入无效：距离必须是 0 到 1000 之间的数值。";
        if (double.IsNaN(exposurePercent) || double.IsInfinity(exposurePercent) || exposurePercent < 0 || exposurePercent > 100)
            return "输入无效：暴露度必须是 0 到 100 之间的数值（%）。";
        if (double.IsNaN(armor) || double.IsInfinity(armor) || armor < 0 || armor > 100)
            return "输入无效：护甲值必须是 0 到 100 之间的数值。";
        if (double.IsNaN(toughness) || double.IsInfinity(toughness) || toughness < 0 || toughness > 100)
            return "输入无效：盔甲韧性必须是 0 到 100 之间的数值。";
        if (protectionLevels < 0 || protectionLevels > 100)
            return "输入无效：保护总等级必须是 0 到 100 之间的整数。";
        if (blastProtectionLevels < 0 || blastProtectionLevels > 100)
            return "输入无效：爆炸保护总等级必须是 0 到 100 之间的整数。";
        if (resistanceLevel < 0 || resistanceLevel > 5)
            return "输入无效：抗性提升等级必须是 0 到 5 之间的整数。";
        if (difficulty < 0 || difficulty > 3)
            return "输入无效：难度必须是 和平 / 简单 / 普通 / 困难 之一。";

        var result = CalculateExplosion(power, distance, exposurePercent, armor, toughness, protectionLevels,
            blastProtectionLevels, resistanceLevel, difficulty);
        var difficultyNames = new[] { "和平", "简单", "普通", "困难" };
        var epf = Math.Min(20, protectionLevels + 2 * blastProtectionLevels);
        var rangeNote = distance > 2d * power
            ? $"\n距离超过爆炸影响范围（2 × 威力 = {2d * power:0.##} 格），不会受到爆炸伤害。"
            : "";
        return
            $"爆炸物：{explosive.Name}（威力 {power:0.##}，影响半径约 {2d * power:0.##} 格）\n" +
            $"距离：{distance:0.##} 格，暴露度：{exposurePercent:0.##}%（由方块遮挡与相对角度决定）\n" +
            $"原始爆炸伤害：{result.RawDamage:0.##} 点\n" +
            $"难度修正（{difficultyNames[difficulty]}）：{result.DifficultyDamage:0.##} 点\n" +
            $"盔甲减伤：护甲 {armor:0.##} / 韧性 {toughness:0.##} → 有效护甲 {result.EffectiveArmor:0.##}，减伤 {result.ArmorReductionPercent:0.##}%，剩余 {result.AfterArmor:0.##} 点\n" +
            $"附魔减伤：保护 {protectionLevels} 级 + 爆炸保护 {blastProtectionLevels} 级 → EPF {epf}，减伤 {result.EnchantmentReductionPercent:0.##}%，剩余 {result.AfterEnchantment:0.##} 点\n" +
            $"抗性提升：{resistanceLevel} 级 → 减伤 {result.ResistanceReductionPercent:0.##}%，最终伤害 {result.FinalDamage:0.##} 点（约 {result.FinalDamage / 2d:0.##} 颗心）" +
            rangeNote + "\n" +
            "说明：严格按 Java 版 Wiki 顺序：原始爆炸伤害 → 难度修正 → 盔甲 → 附魔（保护 / 爆炸保护，EPF 封顶 20）→ 抗性提升；爆炸伤害公式不含独立角度系数，角度通过射线遮挡影响暴露度。";
    }

    // ===== 方块挖掘时间（Java 版 Wiki 公式） =====

    public sealed record ToolMaterial(string Name, double Speed);

    public static readonly ToolMaterial[] ToolMaterials =
    [
        new("空手 / 不适用工具（速度 1）", 1),
        new("木制工具（速度 2）", 2),
        new("石制工具（速度 4）", 4),
        new("铁制工具（速度 6）", 6),
        new("钻石工具（速度 8）", 8),
        new("下界合金工具（速度 9）", 9),
        new("金制工具（速度 12）", 12),
        new("自定义基础速度", -1)
    ];

    public sealed record BreakingResult(double BaseSpeed, double Speed, double Hardness, bool CorrectTool,
        double ProgressPerTick, int Ticks, double Seconds, int EfficiencyLevel, int HasteLevel, int FatigueLevel,
        bool OnGround, bool HeadUnderwater, bool AquaAffinity);

    /// <summary>
    ///     挖掘速度：基础速度 × (1 + 效率等级²) × (1 + 0.2 × 急迫等级) × 0.3^挖掘疲劳等级；
    ///     不在地面 ÷5；头部在水下且没有水下速掘 ÷5。
    /// </summary>
    public static double BreakingSpeed(double baseSpeed, int efficiencyLevel, int hasteLevel, int fatigueLevel,
        bool onGround, bool headUnderwater, bool aquaAffinity)
    {
        if (double.IsNaN(baseSpeed) || double.IsInfinity(baseSpeed) || baseSpeed <= 0 || baseSpeed > 1000)
            throw new ArgumentOutOfRangeException(nameof(baseSpeed), "工具基础速度必须是大于 0 且不超过 1000 的数值。");
        if (efficiencyLevel < 0 || efficiencyLevel > 255)
            throw new ArgumentOutOfRangeException(nameof(efficiencyLevel), "效率等级必须是 0 到 255 之间的整数。");
        if (hasteLevel < 0 || hasteLevel > 255)
            throw new ArgumentOutOfRangeException(nameof(hasteLevel), "急迫等级必须是 0 到 255 之间的整数。");
        if (fatigueLevel < 0 || fatigueLevel > 255)
            throw new ArgumentOutOfRangeException(nameof(fatigueLevel), "挖掘疲劳等级必须是 0 到 255 之间的整数。");

        var speed = baseSpeed * (1d + (double)efficiencyLevel * efficiencyLevel);
        speed *= 1d + 0.2d * hasteLevel;
        speed *= Math.Pow(0.3d, fatigueLevel);
        if (!onGround) speed /= 5d;
        if (headUnderwater && !aquaAffinity) speed /= 5d;
        return speed;
    }

    /// <summary>每 tick 破坏进度；可正确采集（掉落）时除数 30，否则 100；硬度为 0 时瞬间破坏。</summary>
    public static double BreakingProgressPerTick(double speed, double hardness, bool correctTool)
    {
        if (speed <= 0) return 0;
        if (hardness <= 0) return 1;
        return speed / hardness / (correctTool ? 30d : 100d);
    }

    /// <summary>破坏方块所需 tick 数；0 表示硬度为 0 的瞬间破坏。</summary>
    public static int BreakingTicks(double speed, double hardness, bool correctTool)
    {
        if (hardness <= 0) return 0;
        var progress = BreakingProgressPerTick(speed, hardness, correctTool);
        if (progress <= 0) return int.MaxValue;
        if (progress >= 1d) return 1;
        return (int)Math.Ceiling(1d / progress - 1e-9);
    }

    public static BreakingResult CalculateBreaking(double baseSpeed, double hardness, int efficiencyLevel,
        int hasteLevel, int fatigueLevel, bool onGround, bool headUnderwater, bool aquaAffinity, bool correctTool)
    {
        if (double.IsNaN(hardness) || double.IsInfinity(hardness) || hardness < 0 || hardness > 1000)
            throw new ArgumentOutOfRangeException(nameof(hardness), "方块硬度必须是 0 到 1000 之间的数值。");
        var speed = BreakingSpeed(baseSpeed, efficiencyLevel, hasteLevel, fatigueLevel, onGround, headUnderwater,
            aquaAffinity);
        var progress = BreakingProgressPerTick(speed, hardness, correctTool);
        var ticks = BreakingTicks(speed, hardness, correctTool);
        return new BreakingResult(baseSpeed, speed, hardness, correctTool, progress, ticks, ticks / 20d,
            efficiencyLevel, hasteLevel, fatigueLevel, onGround, headUnderwater, aquaAffinity);
    }

    public static string FormatBreaking(int toolIndex, double customSpeed, double hardness, int efficiencyLevel,
        int hasteLevel, int fatigueLevel, bool onGround, bool headUnderwater, bool aquaAffinity, bool correctTool)
    {
        if (toolIndex < 0 || toolIndex >= ToolMaterials.Length)
            return "输入无效：未知的工具材质。";
        var tool = ToolMaterials[toolIndex];
        var baseSpeed = tool.Speed > 0 ? tool.Speed : customSpeed;
        if (double.IsNaN(baseSpeed) || double.IsInfinity(baseSpeed) || baseSpeed <= 0 || baseSpeed > 1000)
            return "输入无效：工具基础速度必须是大于 0 且不超过 1000 的数值。";
        if (double.IsNaN(hardness) || double.IsInfinity(hardness) || hardness < 0 || hardness > 1000)
            return "输入无效：方块硬度必须是 0 到 1000 之间的数值。";
        if (efficiencyLevel < 0 || efficiencyLevel > 255)
            return "输入无效：效率等级必须是 0 到 255 之间的整数。";
        if (hasteLevel < 0 || hasteLevel > 255)
            return "输入无效：急迫等级必须是 0 到 255 之间的整数。";
        if (fatigueLevel < 0 || fatigueLevel > 255)
            return "输入无效：挖掘疲劳等级必须是 0 到 255 之间的整数。";

        var result = CalculateBreaking(baseSpeed, hardness, efficiencyLevel, hasteLevel, fatigueLevel, onGround,
            headUnderwater, aquaAffinity, correctTool);
        var timeText = result.Ticks == 0
            ? "瞬间破坏（硬度为 0）"
            : result.Ticks == 1
                ? "1 tick（约 0.05 秒，瞬间破坏）"
                : $"{result.Ticks} tick（约 {result.Seconds:0.##} 秒）";
        var penaltyText = (onGround ? "在地面（无空中惩罚）" : "不在地面（速度 ÷5）") + "，" +
                          (headUnderwater
                              ? (aquaAffinity ? "头部在水下但拥有水下速掘（无惩罚）" : "头部在水下且没有水下速掘（速度 ÷5）")
                              : "头部不在水下（无水下惩罚）");
        return
            $"工具：{tool.Name}（基础速度 {baseSpeed:0.##}）\n" +
            $"附魔与状态：效率 {efficiencyLevel} 级（×{1d + (double)efficiencyLevel * efficiencyLevel:0.##}）、急迫 {hasteLevel} 级（×{1d + 0.2d * hasteLevel:0.##}）、挖掘疲劳 {fatigueLevel} 级（×{Math.Pow(0.3d, fatigueLevel):0.####}）\n" +
            $"环境惩罚：{penaltyText}\n" +
            $"最终挖掘速度：{result.Speed:0.####}\n" +
            $"方块硬度：{hardness:0.##}，可正确采集：{(correctTool ? "是（除数 30）" : "否（除数 100，不掉落）")}\n" +
            $"每 tick 进度：{result.ProgressPerTick:0.######} → 需要 {timeText}\n" +
            "说明：按 Java 版 Wiki 公式计算（1 秒 = 20 tick），时运 / 精准采集不影响挖掘速度；不需要工具的方块（泥土、沙子等）空手也视为可正确采集；剑对竹子 / 蜘蛛网基础速度为 15、剪刀对羊毛为 5、对树叶 / 蜘蛛网为 15，可在「自定义基础速度」中填写。";
    }
}
