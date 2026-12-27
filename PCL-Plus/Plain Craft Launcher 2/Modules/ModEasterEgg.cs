using System;
using System.Windows;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.UI.Theme;

namespace PCL;

/// <summary>
///     百宝箱里的小彩蛋：回声洞与“千万别点”。
///     这些内容完全在本地生成，不访问任何服务器。
/// </summary>
public static class ModEasterEgg
{
    private static readonly string[] Echoes =
    [
        "回声洞：有人在这里留了一句话，然后又删掉了。",
        "回声洞：第 1 次启动的时候，我们都以为自己会一直玩下去。",
        "回声洞：存档可以备份，时间不行。",
        "回声洞：你听见的不是回声，是别人没说完的话。",
        "回声洞：有人在凌晨三点给整合包改名，改成了“最终版2”。",
        "回声洞：别关灯，Java 还在编译。",
        "回声洞：最难的从来不是装 Mod，是决定装哪一个。",
        "回声洞：山就在那里，可是服务器在维护。",
        "回声洞：如果你看到这行字，说明你确实很闲。",
        "回声洞：所有“马上就修好”的承诺，都留在了群里。",
        "回声洞：你以为是 Bug，其实是特性。",
        "回声洞：曾经有个空岛，后来它掉下去了。",
        "回声洞：最好的光影，永远是下一款。",
        "回声洞：有人在等你回家，哪怕只是回到出生点。",
        "回声洞：这个洞里没有宝藏，只有回声。",
        "回声洞：请勿在此处投放垃圾，包括情绪。",
        "回声洞：他们说会一直开着服，后来服关了，人还在。",
        "回声洞：你按下 F3 的时候，世界也没有变得更清楚。",
        "回声洞：如果重来一次，你还会挖那个直井吗？",
        "回声洞：这里记录的不是历史，是大家都不肯承认的舍不得。",
    ];

    private static readonly Random Random = new();
    private static int _dontClickCount;

    /// <summary>
    ///     打开回声洞：随机播报一条回声，可反复“再听一次”。
    /// </summary>
    public static void ShowEchoCave()
    {
        var line = Echoes[Random.Next(Echoes.Length)];
        var index = ModMain.MyMsgBox(line, "回声洞", "再听一次", "离开");
        if (index == 1) ShowEchoCave();
    }

    /// <summary>
    ///     千万别点：点击次数越多，后果越离谱。
    /// </summary>
    public static void DontClick()
    {
        _dontClickCount++;
        switch (_dontClickCount)
        {
            case 1:
                HintService.Hint("别点。", HintType.Info);
                break;
            case 2:
                HintService.Hint("说了别点。", HintType.Warning);
                break;
            case 3:
                ModMain.MyMsgBox("这个按钮上写着“千万别点”，你点了三次。\n\n再点一次，后果自负。",
                    "千万别点", "我偏要点", "算了");
                break;
            case 4:
                HintService.Hint("好吧，是你自己选的。", HintType.Warning);
                break;
            case 5:
                _dontClickCount = 0;
                _RainbowPrank();
                break;
        }
    }

    /// <summary>
    ///     把主题临时切成动态彩虹，十秒后恢复。
    /// </summary>
    private static void _RainbowPrank()
    {
        var theme = Config.Preference.Theme;
        var light = theme.LightColor;
        var dark = theme.DarkColor;
        if (ThemeService.CurrentTheme is ColorTheme.RainbowStatic or ColorTheme.RainbowDynamic)
        {
            ShowEchoCave();
            return;
        }

        ThemeService.CurrentTheme = ColorTheme.RainbowDynamic;
        HintService.Hint("你上当了。十秒后还给你。", HintType.Info);

        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(10)
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            theme.LightColor = light;
            theme.DarkColor = dark;
        };
        timer.Start();
    }
}
