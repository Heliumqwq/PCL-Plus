using System.Collections.Generic;

namespace PCL;

/// <summary>下载弹窗处理的资源种类。</summary>
public enum ResourceKind
{
    Mod,
    ResourcePack,
    Shader
}

/// <summary>资源下载方式。</summary>
public enum ResourceInstallMode
{
    InstallToVersion,
    InstallWithDependencies,
    SaveAs
}

public sealed record ResourceInstallOption(ResourceInstallMode Mode, string Label);

public sealed record ResourceVersionChoice(
    string Name,
    string GameVersion,
    string Loaders,
    bool CanInstall,
    string DisabledReason);

/// <summary>
///     模组 / 材质包 / 光影下载弹窗与版本选择的纯逻辑（便于离线测试）。
/// </summary>
public static class ModResourceInstallFlow
{
    public const string NoModLoaderReason = "该版本没有mod加载器，不能安装mod";
    public const string ModMismatchReason = "该版本与模组要求的游戏版本或加载器不匹配，不能安装mod";

    public static IReadOnlyList<ResourceInstallOption> GetOptions(ResourceKind kind) => kind switch
    {
        ResourceKind.Mod =>
        [
            new(ResourceInstallMode.InstallToVersion, "1. 下载 mod 至指定版本的 mod 文件夹（选择游戏版本）"),
            new(ResourceInstallMode.InstallWithDependencies, "2. 一键下载该 mod 和前置 mod 至指定版本的 mod 文件夹（自动解析所有前置）"),
            new(ResourceInstallMode.SaveAs, "3. 下载 mod 本体另存为文件（打开系统另存为窗口）")
        ],
        ResourceKind.ResourcePack =>
        [
            new(ResourceInstallMode.InstallToVersion, "1. 下载材质包至指定版本的材质包文件夹（选择游戏版本）"),
            new(ResourceInstallMode.SaveAs, "2. 下载材质包本体另存为文件（打开系统另存为窗口）")
        ],
        ResourceKind.Shader =>
        [
            new(ResourceInstallMode.InstallToVersion, "1. 下载光影至指定版本的光影文件夹（选择游戏版本）"),
            new(ResourceInstallMode.SaveAs, "2. 下载光影本体另存为文件（打开系统另存为窗口）")
        ],
        _ => []
    };

    public static string GetModeTitle(ResourceKind kind) => kind switch
    {
        ResourceKind.Mod => "下载模组",
        ResourceKind.ResourcePack => "下载材质包",
        ResourceKind.Shader => "下载光影",
        _ => "下载资源"
    };

    public static string GetVersionPickerTitle(ResourceKind kind, bool withDependencies) => kind switch
    {
        ResourceKind.Mod => withDependencies
            ? "选择要安装到的游戏版本（自动解析全部前置）"
            : "选择要安装到的游戏版本（下载 mod）",
        ResourceKind.ResourcePack => "选择要安装到的游戏版本（下载材质包）",
        ResourceKind.Shader => "选择要安装到的游戏版本（下载光影）",
        _ => "选择游戏版本"
    };

    public static ResourceVersionChoice BuildVersionChoice(ResourceKind kind, string name, string gameVersion,
        string loaders, bool hasModLoader, bool modSuitable)
    {
        if (kind != ResourceKind.Mod)
            return new ResourceVersionChoice(name, gameVersion, loaders, true, "");
        if (!hasModLoader)
            return new ResourceVersionChoice(name, gameVersion, loaders, false, NoModLoaderReason);
        if (!modSuitable)
            return new ResourceVersionChoice(name, gameVersion, loaders, false, ModMismatchReason);
        return new ResourceVersionChoice(name, gameVersion, loaders, true, "");
    }
}
