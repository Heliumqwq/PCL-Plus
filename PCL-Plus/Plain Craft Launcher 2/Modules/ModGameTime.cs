using System;

namespace PCL;

/// <summary>
///     Minecraft 游戏内时刻与月相换算（纯 BCL，可离线测试）：
///     1 游戏日 = 24000 刻，0 刻对应游戏内 06:00 日出，6000 刻正午，12000 刻日落，18000 刻午夜。
/// </summary>
public static class ModGameTime
{
    public const int TicksPerDay = 24000;
    public const int BedMinTick = 12542;
    public const int BedMaxTick = 23460;

    private static readonly string[] MoonPhaseNames =
    [
        "满月", "亏凸月", "下弦月", "残月", "新月", "娥眉月", "上弦月", "盈凸月"
    ];

    /// <summary>把游戏刻归一化到 0–23999。</summary>
    public static int NormalizeTicks(long ticks) => (int)(((ticks % TicksPerDay) + TicksPerDay) % TicksPerDay);

    /// <summary>把天数归一化到 0–7（月相周期为 8 天）。</summary>
    public static int MoonPhase(long day) => (int)(((day % 8) + 8) % 8);

    public static string MoonPhaseName(long day) => MoonPhaseNames[MoonPhase(day)];

    /// <summary>按 0 刻 = 06:00 换算为 24 小时制时钟文本（HH:MM）。</summary>
    public static string FormatClock(long ticks)
    {
        var normalized = NormalizeTicks(ticks);
        var minutes = (360 + normalized * 3 / 50) % 1440;
        return $"{minutes / 60:00}:{minutes % 60:00}";
    }

    /// <summary>返回游戏内时段描述（日出 / 白天 / 日落 / 夜晚 / 午夜 / 黎明前）。</summary>
    public static string GetPeriod(long ticks)
    {
        var t = NormalizeTicks(ticks);
        return t switch
        {
            < 1000 => "日出",
            < 11500 => "白天",
            < 13000 => "日落",
            < 17500 => "夜晚",
            < 19000 => "午夜",
            _ => "黎明前"
        };
    }

    /// <summary>距离下一个目标刻（0–23999）还有多少刻；正好在目标刻时返回 0。</summary>
    public static int TicksUntil(long ticks, int targetTick)
    {
        var t = NormalizeTicks(ticks);
        var target = NormalizeTicks(targetTick);
        return (target - t + TicksPerDay) % TicksPerDay;
    }

    public static bool IsBedTime(long ticks)
    {
        var t = NormalizeTicks(ticks);
        return t >= BedMinTick && t <= BedMaxTick;
    }

    public static string Format(long ticks, long day)
    {
        var t = NormalizeTicks(ticks);
        var phase = MoonPhase(day);
        var toSunrise = TicksUntil(t, 0);
        var toSunset = TicksUntil(t, 12000);
        return
            $"游戏内时刻：{FormatClock(t)}（{GetPeriod(t)}）\n" +
            $"当前游戏刻：{t} / 24000（约 {t / 20.0:0.##} 秒）\n" +
            $"月相：第 {day} 天 · {MoonPhaseName(day)}（月相 {phase} / 8）\n" +
            $"距下一次日出（0 刻）：{toSunrise} 刻（约 {toSunrise / 20.0:0.##} 秒）；距下一次日落（12000 刻）：{toSunset} 刻（约 {toSunset / 20.0:0.##} 秒）\n" +
            $"可睡觉时段：{BedMinTick}–{BedMaxTick} 刻（约 {FormatClock(BedMinTick)}–{FormatClock(BedMaxTick)}），当前{(IsBedTime(t) ? "可以" : "不可以")}睡觉";
    }
}
