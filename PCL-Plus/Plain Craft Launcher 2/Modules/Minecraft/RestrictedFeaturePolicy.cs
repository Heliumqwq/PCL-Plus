using PCL.Core.App.Region;

namespace PCL;

/// <summary>
///     地域功能限制策略。
///     PCL+ 恢复了 PCL 原版的完整功能（客户端下载、安装、整合包导入等），
///     因此不再按地区阻断功能，仅保留类型与接口以兼容既有调用点。
/// </summary>
internal static class RestrictedFeaturePolicy
{
    internal static RegionAssessment Assess() => RegionPolicy.Evaluate(RegionPolicy.ReadWindowsSignals());

    internal static bool IsRestricted => false;

    internal static bool Check(string feature, bool showHint = true) => true;

    internal static void ThrowIfRestricted(string feature)
    {
    }
}
