using System;
using System.Collections.Generic;
using System.Linq;

namespace PCL;

/// <summary>一条药水酿造配方（纯 BCL，可离线测试）。</summary>
public sealed class PotionRecipe
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public string Base { get; init; } = "";
    public string Ingredient { get; init; } = "";
    public string Effect { get; init; } = "";
    public string Duration { get; init; } = "";
    public bool CanExtend { get; init; }
    public bool CanAmplify { get; init; }
    public string ConvertsTo { get; init; } = "";
    public string Notes { get; init; } = "";
}

/// <summary>
///     Minecraft Java 版药水酿造配方数据与查找（参考原版酿造台配方，覆盖基础药水、增益 / 负面药水、
///     1.21 新增药水与喷溅 / 滞留形态变化）。
/// </summary>
public static class ModPotionRecipes
{
    public const string CategoryAll = "全部分类";
    public const string CategoryBase = "基础药水";
    public const string CategoryBeneficial = "增益药水";
    public const string CategoryHarmful = "负面药水";
    public const string CategorySpecial = "特殊 / 1.21";
    public const string CategoryForm = "形态变化";

    public static readonly string[] Categories =
    [
        CategoryBase, CategoryBeneficial, CategoryHarmful, CategorySpecial, CategoryForm
    ];

    public static readonly IReadOnlyList<PotionRecipe> All =
    [
        // 基础药水
        new()
        {
            Id = "awkward_potion", Name = "粗制的药水", Category = CategoryBase,
            Base = "水瓶", Ingredient = "下界疣", Effect = "无直接效果（大多数效果药水的基础）", Duration = "—",
            Notes = "几乎所有效果药水都要先把水瓶酿成粗制的药水。"
        },
        new()
        {
            Id = "mundane_potion", Name = "平凡的药水", Category = CategoryBase,
            Base = "水瓶", Ingredient = "红石粉（或其他无效原料）", Effect = "无效果", Duration = "—",
            Notes = "直接往水瓶里加多数原料都会得到平凡的药水，通常没有用途；下界疣、萤石粉、发酵蛛眼、火药与龙息除外。"
        },
        new()
        {
            Id = "thick_potion", Name = "浓稠的药水", Category = CategoryBase,
            Base = "水瓶", Ingredient = "萤石粉", Effect = "无效果", Duration = "—",
            Notes = "目前没有实际用途。"
        },

        // 增益药水
        new()
        {
            Id = "night_vision", Name = "夜视药水", Category = CategoryBeneficial,
            Base = "粗制的药水", Ingredient = "金胡萝卜", Effect = "夜视", Duration = "3:00（延长 8:00）",
            CanExtend = true, ConvertsTo = "隐身药水（发酵蛛眼）"
        },
        new()
        {
            Id = "invisibility", Name = "隐身药水", Category = CategoryBeneficial,
            Base = "夜视药水", Ingredient = "发酵蛛眼", Effect = "隐身", Duration = "3:00（延长 8:00）",
            CanExtend = true, Notes = "用延长版夜视药水转化可得到延长版隐身药水。"
        },
        new()
        {
            Id = "fire_resistance", Name = "抗火药水", Category = CategoryBeneficial,
            Base = "粗制的药水", Ingredient = "岩浆膏", Effect = "抗火", Duration = "3:00（延长 8:00）",
            CanExtend = true
        },
        new()
        {
            Id = "water_breathing", Name = "水肺药水", Category = CategoryBeneficial,
            Base = "粗制的药水", Ingredient = "河豚", Effect = "水下呼吸", Duration = "3:00（延长 8:00）",
            CanExtend = true
        },
        new()
        {
            Id = "slow_falling", Name = "缓降药水", Category = CategoryBeneficial,
            Base = "粗制的药水", Ingredient = "幻翼膜", Effect = "缓降", Duration = "1:30（延长 4:00）",
            CanExtend = true
        },
        new()
        {
            Id = "swiftness", Name = "迅捷药水", Category = CategoryBeneficial,
            Base = "粗制的药水", Ingredient = "糖", Effect = "迅捷", Duration = "3:00（延长 8:00；强化 II 1:30）",
            CanExtend = true, CanAmplify = true, ConvertsTo = "缓慢药水（发酵蛛眼）"
        },
        new()
        {
            Id = "leaping", Name = "跳跃提升药水", Category = CategoryBeneficial,
            Base = "粗制的药水", Ingredient = "兔子脚", Effect = "跳跃提升", Duration = "3:00（延长 8:00；强化 II 1:30）",
            CanExtend = true, CanAmplify = true, ConvertsTo = "缓慢药水（发酵蛛眼）"
        },
        new()
        {
            Id = "strength", Name = "力量药水", Category = CategoryBeneficial,
            Base = "粗制的药水", Ingredient = "烈焰粉", Effect = "力量", Duration = "3:00（延长 8:00；强化 II 1:30）",
            CanExtend = true, CanAmplify = true
        },
        new()
        {
            Id = "healing", Name = "治疗药水", Category = CategoryBeneficial,
            Base = "粗制的药水", Ingredient = "闪烁的西瓜片", Effect = "立即治疗", Duration = "瞬间",
            CanAmplify = true, ConvertsTo = "伤害药水（发酵蛛眼）",
            Notes = "强化版治疗 II 需要萤石粉；无法用红石粉延长。"
        },
        new()
        {
            Id = "regeneration", Name = "再生药水", Category = CategoryBeneficial,
            Base = "粗制的药水", Ingredient = "恶魂之泪", Effect = "生命恢复", Duration = "0:45（延长 1:30；强化 II 0:22）",
            CanExtend = true, CanAmplify = true
        },
        new()
        {
            Id = "turtle_master", Name = "神龟药水", Category = CategoryBeneficial,
            Base = "粗制的药水", Ingredient = "海龟壳", Effect = "抗性提升 III + 缓慢 IV", Duration = "0:20（延长 0:40；强化 II 0:20）",
            CanExtend = true, CanAmplify = true, Notes = "强化版为抗性提升 IV + 缓慢 VI。"
        },

        // 负面药水
        new()
        {
            Id = "weakness", Name = "虚弱药水", Category = CategoryHarmful,
            Base = "水瓶", Ingredient = "发酵蛛眼", Effect = "虚弱", Duration = "1:30（延长 4:00）",
            CanExtend = true, Notes = "直接用水瓶加发酵蛛眼酿造；不能用萤石粉强化。"
        },
        new()
        {
            Id = "poison", Name = "中毒药水", Category = CategoryHarmful,
            Base = "粗制的药水", Ingredient = "蜘蛛眼", Effect = "中毒", Duration = "0:45（延长 1:30；强化 II 0:21）",
            CanExtend = true, CanAmplify = true, ConvertsTo = "伤害药水（发酵蛛眼）"
        },
        new()
        {
            Id = "harming", Name = "伤害药水", Category = CategoryHarmful,
            Base = "治疗药水 / 中毒药水", Ingredient = "发酵蛛眼", Effect = "立即造成伤害", Duration = "瞬间",
            CanAmplify = true, Notes = "由治疗药水或中毒药水加发酵蛛眼转化；强化版伤害 II 需要萤石粉。"
        },
        new()
        {
            Id = "slowness", Name = "缓慢药水", Category = CategoryHarmful,
            Base = "迅捷药水 / 跳跃提升药水", Ingredient = "发酵蛛眼", Effect = "缓慢", Duration = "1:30（延长 4:00；强化 II 0:20）",
            CanExtend = true, CanAmplify = true, Notes = "由迅捷或跳跃提升药水加发酵蛛眼转化；强化版为缓慢 IV。"
        },

        // 特殊 / 1.21
        new()
        {
            Id = "infestation", Name = "虫蚀药水", Category = CategorySpecial,
            Base = "粗制的药水", Ingredient = "石头", Effect = "虫蚀（受伤时生成蠹虫）", Duration = "3:00（延长 8:00）",
            CanExtend = true, Notes = "1.21 新增药水。"
        },
        new()
        {
            Id = "oozing", Name = "渗浆药水", Category = CategorySpecial,
            Base = "粗制的药水", Ingredient = "黏液块", Effect = "渗浆（死亡时生成史莱姆）", Duration = "3:00（延长 8:00）",
            CanExtend = true, Notes = "1.21 新增药水。"
        },
        new()
        {
            Id = "weaving", Name = "盘丝药水", Category = CategorySpecial,
            Base = "粗制的药水", Ingredient = "蜘蛛网", Effect = "盘丝（死亡时生成蜘蛛网）", Duration = "3:00（延长 8:00）",
            CanExtend = true, Notes = "1.21 新增药水。"
        },
        new()
        {
            Id = "wind_charged", Name = "蓄风药水", Category = CategorySpecial,
            Base = "粗制的药水", Ingredient = "旋风棒", Effect = "蓄风（死亡时产生风爆）", Duration = "3:00（延长 8:00）",
            CanExtend = true, Notes = "1.21 新增药水。"
        },
        new()
        {
            Id = "luck", Name = "幸运药水", Category = CategorySpecial,
            Base = "—（无法通过酿造台获得）", Ingredient = "—", Effect = "幸运", Duration = "5:00",
            Notes = "无法通过酿造台酿造，只能用命令或创造模式物品栏获取。"
        },

        // 形态变化
        new()
        {
            Id = "splash_potion", Name = "喷溅药水", Category = CategoryForm,
            Base = "任意可酿造药水", Ingredient = "火药", Effect = "投掷后生效", Duration = "持续时间会缩短（瞬间效果不变）",
            Notes = "把任意药水（包括延长版 / 强化版）与火药一起酿造即可。"
        },
        new()
        {
            Id = "lingering_potion", Name = "滞留药水", Category = CategoryForm,
            Base = "喷溅药水", Ingredient = "龙息", Effect = "投掷后留下药水区域", Duration = "持续时间会进一步缩短",
            Notes = "需要先把喷溅药水与龙息一起酿造；滞留药水还可与箭合成药水箭（工作台，非酿造台）。"
        }
    ];

    /// <summary>按分类与关键词筛选药水配方；关键词可为空，分类为空或「全部分类」时不过滤分类。</summary>
    public static List<PotionRecipe> Filter(string? keyword, string? category)
    {
        var cat = string.IsNullOrWhiteSpace(category) || category == CategoryAll ? "" : category.Trim();
        var key = (keyword ?? "").Trim();
        return All.Where(r =>
                (cat.Length == 0 || r.Category == cat) &&
                (key.Length == 0 || Contains(r.Name, key) || Contains(r.Id, key) || Contains(r.Base, key) ||
                 Contains(r.Ingredient, key) || Contains(r.Effect, key) || Contains(r.Notes, key) ||
                 Contains(r.ConvertsTo, key)))
            .ToList();
    }

    private static bool Contains(string? source, string value) =>
        !string.IsNullOrEmpty(source) && source.Contains(value, StringComparison.OrdinalIgnoreCase);

    /// <summary>把单条药水配方格式化为多行文本。</summary>
    public static string FormatRecipe(PotionRecipe recipe)
    {
        var lines = new List<string>
        {
            $"【{recipe.Category}】{recipe.Name}（{recipe.Id}）",
            $"  酿造：{recipe.Base} + {recipe.Ingredient}",
            $"  效果：{recipe.Effect}",
            $"  时长：{recipe.Duration}"
        };
        var variants = new List<string>();
        if (recipe.CanExtend) variants.Add("红石粉 → 延长持续时间");
        if (recipe.CanAmplify) variants.Add("萤石粉 → 强化等级");
        if (variants.Count > 0) lines.Add("  变体：" + string.Join("；", variants));
        if (!string.IsNullOrEmpty(recipe.ConvertsTo)) lines.Add("  转化：+ 发酵蛛眼 → " + recipe.ConvertsTo);
        if (!string.IsNullOrEmpty(recipe.Notes)) lines.Add("  说明：" + recipe.Notes);
        return string.Join("\n", lines);
    }

    /// <summary>把筛选结果格式化为可直接展示 / 复制的文本。</summary>
    public static string FormatList(IEnumerable<PotionRecipe> recipes, string? keyword, string? category)
    {
        var list = recipes.ToList();
        var cat = string.IsNullOrWhiteSpace(category) ? CategoryAll : category.Trim();
        var key = (keyword ?? "").Trim();
        if (list.Count == 0)
            return $"没有找到匹配的药水配方（分类：{cat}" + (key.Length > 0 ? $"，搜索：{key}" : "") +
                   "）。\n可尝试：治疗、夜视、迅捷、下界疣、发酵蛛眼、火药，或切换到「全部分类」。";
        var header = $"分类：{cat}" + (key.Length > 0 ? $"　搜索：{key}" : "") + $"　共 {list.Count} 条药水配方";
        return header + "\n\n" + string.Join("\n\n", list.Select(FormatRecipe));
    }
}
