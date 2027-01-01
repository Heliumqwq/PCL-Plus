using System;

namespace PCL;

/// <summary>
///     更多本地小彩蛋：节日祝福与随机隐藏消息，不访问网络、不修改游戏与配置。
/// </summary>
public static class ModMoreEasterEggs
{
    private static readonly string[] Secrets =
    [
        "彩蛋：Ctrl+Shift+E 可以召唤这条消息。",
        "你发现了一个彩蛋：PCL+ 里真的藏着不少东西。",
        "彩蛋提示：关于页的 PCL 标志可以点很多次。",
        "彩蛋提示：百宝箱里有回声洞和一个「千万别点」按钮。",
        "今日人品 1、67 和 99 都有特别文案。",
        "节日当天启动启动器，可能会收到一句祝福。",
        "彩蛋：插件站里的插件未经审核，导入前一定要看清楚警告。",
        "彩蛋：工具页左栏可以找到插件添加的新功能。",
        "彩蛋：圣诞帽只在 12 月 24、25 日出现。",
        "彩蛋：10 月 20 日不要急着下载 Minecraft 本体。",
        "彩蛋：更新页的按钮尺寸已经恢复成原版啦。",
        "彩蛋：如果你看到这里，说明你真的在认真找彩蛋。"
    ];

    private static int _secretIndex;

    /// <summary>返回指定日期的节日彩蛋文案；非节日返回 null。</summary>
    public static string? GetFestivalMessage(DateTime date) => (date.Month, date.Day) switch
    {
        (1, 1) => "元旦快乐！新的一年，愿你在新世界里挖到第一块钻石。",
        (4, 1) => "愚人节快乐！今天启动器没有偷偷改你的配置（大概）。",
        (6, 1) => "儿童节快乐！保持好奇心，别忘了备份存档。",
        (10, 31) => "万圣节快乐！今晚的苦力怕会来敲门要糖吗？",
        _ => null
    };

    public static int SecretCount => Secrets.Length;

    public static string GetSecretMessage(int index)
    {
        if (Secrets.Length == 0) return "";
        var normalized = ((index % Secrets.Length) + Secrets.Length) % Secrets.Length;
        return Secrets[normalized];
    }

    /// <summary>依次返回下一条隐藏彩蛋消息，便于快捷键反复触发。</summary>
    public static string NextSecretMessage()
    {
        var message = GetSecretMessage(_secretIndex);
        _secretIndex = (_secretIndex + 1) % Math.Max(1, Secrets.Length);
        return message;
    }
}
