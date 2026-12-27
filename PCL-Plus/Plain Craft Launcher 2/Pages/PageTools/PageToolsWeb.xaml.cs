using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PCL.Core.App;

namespace PCL;

/// <summary>
///     MC 相关网站导航：按分类列出常用站点，点击用默认浏览器打开。
/// </summary>
public partial class PageToolsWeb
{
    private static readonly (string Category, (string Name, string Desc, string Url)[] Items)[] Groups =
    [
        ("资料与百科", [
            ("Minecraft Wiki", "官方英文 Wiki，版本与机制的第一手资料", "https://minecraft.wiki/"),
            ("中文 Minecraft Wiki", "中文 Wiki，版本更新与合成表查询", "https://zh.minecraft.wiki/"),
            ("MCMod 百科", "中文模组百科，整合包与模组资料最全", "https://www.mcmod.cn/"),
            ("CurseForge", "老牌模组与整合包分发平台", "https://www.curseforge.com/minecraft"),
            ("Modrinth", "开源友好的模组平台，支持按版本与加载器筛选", "https://modrinth.com/"),
            ("Planet Minecraft", "建筑、地图与皮肤作品社区", "https://www.planetminecraft.com/"),
        ]),
        ("开发与资源", [
            ("Blockbench", "低多边形建模工具，做方块模型与皮肤必备", "https://blockbench.net/"),
            ("MCAsset", "在线浏览原版贴图与模型，可直接定位资源路径", "https://mcasset.cloud/"),
            ("Misode 生成器", "数据包、战利品表、进度等 JSON 的可视化生成", "https://misode.github.io/"),
            ("Vanilla Tweaks", "原版风格微调资源包与数据包合集", "https://vanillatweaks.net/"),
            ("Fabric", "Fabric 加载器官网，下载安装器与依赖", "https://fabricmc.net/"),
            ("Forge", "Forge 加载器下载页", "https://files.minecraftforge.net/"),
            ("NeoForge", "NeoForge 官网，1.20.2+ 的 Forge 分支", "https://neoforged.net/"),
            ("OptiFine", "光影与性能优化模组下载", "https://optifine.net/downloads"),
            ("PaperMC", "高性能服务端，插件服常用", "https://papermc.io/"),
        ]),
        ("创作工具", [
            ("MCStacker", "图形化生成 /summon、/give、/setblock 等命令", "https://mcstacker.net/"),
            ("Minecraft Tools", "附魔、药水、信标等参数计算与命令生成", "https://minecraft.tools/en/"),
            ("Textcraft", "生成 Minecraft 风格文字图片，做封面标题很方便", "https://textcraft.net/"),
            ("像素圆生成器", "按方块数生成圆形/球体建造图纸", "https://donatstudios.com/PixelCircleGenerator"),
            ("物品 ID 查询", "按版本查询物品、方块 ID 与标签", "https://minecraftitemids.com/"),
        ]),
        ("模组文件与模型", [
            ("Litematica 投影", "投影模组项目页，查看支持的版本与依赖", "https://modrinth.com/mod/litematica"),
            ("Figura 模型", "玩家自定义模型与脚本，含官方文档入口", "https://figura.wiki/"),
            ("CPM 玩家模型", "Customizable Player Models 项目页", "https://modrinth.com/mod/custom-player-models"),
            ("Minecraft Schematics", "结构/投影作品下载站，多为 .schem 格式", "https://www.minecraft-schematics.com/"),
        ]),
        ("实用查询", [
            ("Chunkbase 种子地图", "按种子查看地形、结构、史莱姆区块", "https://www.chunkbase.com/apps/seed-map"),
            ("MCVersions", "各版本客户端与服务端下载与版本对照", "https://mcversions.net/"),
            ("NameMC", "玩家皮肤、改名记录与名字可用性查询", "https://namemc.com/"),
            ("MC Server Status", "查询服务器在线状态与 MOTD", "https://mcsrvstat.us/"),
            ("Mojang 状态页", "正版验证与各服务运行状态", "https://status.mojang.com/"),
        ]),
    ];

    private readonly List<(MyButton Button, string Keyword)> _buttons = [];

    public PageToolsWeb()
    {
        InitializeComponent();
        _BuildLinks();
        TextFilter.TextChanged += (_, _) => _ApplyFilter();
        LabFilterHint.Text = $"共 {_buttons.Count} 个站点，点击按钮用默认浏览器打开。";
    }

    private void _BuildLinks()
    {
        foreach (var (category, items) in Groups)
        {
            PanLinks.Children.Add(new TextBlock
            {
                Text = category,
                FontSize = 12.5,
                Opacity = 0.6,
                Margin = new Thickness(0, 10, 0, 8)
            });

            var panel = new WrapPanel { ItemHeight = 50 };
            foreach (var (name, desc, url) in items)
            {
                var button = new MyButton
                {
                Height = 35, MinWidth = 140, Padding = new Thickness(13, 0, 13, 0),
                    Text = name,
                    Margin = new Thickness(0, 0, 15, 15),
                    ToolTip = $"{desc}\n{url}"
                };
                button.Click += (_, _) => ModBase.OpenWebsite(url);
                panel.Children.Add(button);
                _buttons.Add((button, (name + " " + desc + " " + category).ToLowerInvariant()));
            }

            PanLinks.Children.Add(panel);
        }

        // 插件提供的链接：按插件里声明的 group 分组，排在最后
        var pluginLinks = ModPlugin.CollectLinks();
        foreach (var group in pluginLinks.GroupBy(l => string.IsNullOrWhiteSpace(l.Group) ? "插件提供" : l.Group))
        {
            PanLinks.Children.Add(new TextBlock
            {
                Text = group.Key + "（插件）",
                FontSize = 12.5,
                Opacity = 0.6,
                Margin = new Thickness(0, 10, 0, 8)
            });

            var panel = new WrapPanel { ItemHeight = 50 };
            foreach (var (name, url, desc, _) in group)
            {
                var button = new MyButton
                {
                Height = 35, MinWidth = 140, Padding = new Thickness(13, 0, 13, 0),
                    Text = name,
                    Margin = new Thickness(0, 0, 15, 15),
                    ToolTip = string.IsNullOrWhiteSpace(desc) ? url : desc + "\n" + url
                };
                button.Click += (_, _) => ModBase.OpenWebsite(url);
                panel.Children.Add(button);
                _buttons.Add((button, (name + " " + desc + " 插件").ToLowerInvariant()));
            }

            PanLinks.Children.Add(panel);
        }
    }

    private void _ApplyFilter()
    {
        var keyword = TextFilter.Text?.Trim().ToLowerInvariant() ?? "";
        var visible = 0;
        foreach (var (button, haystack) in _buttons)
        {
            var match = keyword.Length == 0 || haystack.Contains(keyword, StringComparison.Ordinal);
            button.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            if (match) visible++;
        }

        LabFilterHint.Text = keyword.Length == 0
            ? $"共 {_buttons.Count} 个站点，点击按钮用默认浏览器打开。"
            : $"匹配到 {visible} 个站点。";
    }
}
