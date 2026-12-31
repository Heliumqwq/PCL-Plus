using System;

namespace PCL;

/// <summary>
///     今日人品消息生成：当人品值为 67 时输出固定彩蛋内容，其余情况沿用原有好 / 差文案。
///     纯 BCL，不依赖 WPF，便于离线测试。
/// </summary>
public static class ModDailyLuck
{
    public const int SpecialLuckValue = 67;
    public const string SpecialMessage = "!?67676767676767?!";

    /// <summary>
    ///     根据人品值生成提示内容。text 回调按本地化键与参数返回格式化后的文案。
    /// </summary>
    public static string BuildMessage(int luckValue, string rating, Func<string, object?[], string> text)
    {
        if (luckValue == SpecialLuckValue) return SpecialMessage;
        var key = luckValue >= 60 ? "Tools.Test.Luck.MessageGood" : "Tools.Test.Luck.MessageBad";
        return text(key, [luckValue, rating]);
    }
}
