using System;
using System.Collections.Generic;
using System.IO;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Utils;

namespace PCL;

/// <summary>
///     PCL+ 远程更新源：包装 <see cref="ModSelfUpdate" /> 以接入原版更新检查/自动更新流程。
///     默认使用 GitHub Releases API，也可通过配置改为自托管 JSON 清单地址。
/// </summary>
public sealed class UpdatesPclPlusModel : IUpdateSource
{
    private readonly object _sync = new();
    private UpdateCheckResult? _cache;
    private DateTime _cacheTimeUtc;

    public UpdatesPclPlusModel()
    {
        SourceName = "PCL+ 远程更新源";
    }

    public string SourceName { get; set; }

    public bool IsAvailable()
    {
        return ModSelfUpdate.ValidateSourceUrl(GetSourceUrl(), out _);
    }

    public bool RefreshCache()
    {
        lock (_sync)
        {
            _cache = null;
            _cacheTimeUtc = DateTime.MinValue;
        }

        return true;
    }

    private static string GetSourceUrl()
    {
        var url = Config.Update.UpdateSourceUrl;
        return string.IsNullOrWhiteSpace(url) ? ModSelfUpdate.DefaultSourceUrl : url.Trim();
    }

    private UpdateCheckResult GetCheckResult(bool force)
    {
        lock (_sync)
        {
            if (!force && _cache is not null && DateTime.UtcNow - _cacheTimeUtc < TimeSpan.FromMinutes(1))
                return _cache;
        }

        try
        {
            var result = ModSelfUpdate.CheckAsync(GetSourceUrl(), ModBase.versionBaseName)
                .GetAwaiter().GetResult();
            lock (_sync)
            {
                _cache = result;
                _cacheTimeUtc = DateTime.UtcNow;
            }

            return result;
        }
        catch (Exception ex)
        {
            throw new Exception("检查更新失败：" + ex.Message, ex);
        }
    }

    public VersionDataModel GetLatestVersion(UpdateChannel channel, UpdateArch arch)
    {
        var result = GetCheckResult(false);
        if (result.Info is null) throw new Exception(result.Message);
        return new VersionDataModel
        {
            VersionName = result.Info.Version,
            VersionCode = 0,
            Sha256 = result.Info.Sha256,
            Source = SourceName,
            Changelog = result.Info.Notes
        };
    }

    public bool IsLatest(UpdateChannel channel, UpdateArch arch, SemVer currentVersion, int currentVersionCode)
    {
        var latest = GetLatestVersion(channel, arch);
        try
        {
            return currentVersion >= SemVer.Parse(latest.VersionName);
        }
        catch
        {
            return ModSelfUpdate.CompareVersions(ModBase.versionBaseName, latest.VersionName) >= 0;
        }
    }

    public VersionAnnouncementDataModel GetAnnouncementList()
    {
        // 不在启动时用更新日志打扰用户，更新说明只在更新页展示
        return new VersionAnnouncementDataModel { Content = [] };
    }

    public List<ModLoader.LoaderBase> GetDownloadLoader(UpdateChannel channel, UpdateArch arch, string output)
    {
        var task = new ModLoader.LoaderTask<int, int>(Lang.Text("Update.Task.DownloadFile"), loaderTask =>
        {
            var result = GetCheckResult(false);
            var info = result.Info ?? throw new Exception(result.Message);
            var cacheDir = Path.Combine(ModBase.exePath, "PCL", "Update");
            Directory.CreateDirectory(cacheDir);
            var downloaded = ModSelfUpdate
                .DownloadAsync(info, cacheDir, new LoaderProgress(loaderTask))
                .GetAwaiter().GetResult();
            var outputDir = Path.GetDirectoryName(Path.GetFullPath(output));
            if (!string.IsNullOrEmpty(outputDir)) Directory.CreateDirectory(outputDir);
            if (!string.Equals(Path.GetFullPath(downloaded), Path.GetFullPath(output),
                    StringComparison.OrdinalIgnoreCase))
                File.Copy(downloaded, output, true);
        });
        return [task];
    }

    private sealed class LoaderProgress(ModLoader.LoaderTask<int, int> task) : IProgress<SelfUpdateProgress>
    {
        public void Report(SelfUpdateProgress value)
        {
            task.Progress = Math.Clamp(value.Percent / 100d, 0d, 1d);
        }
    }
}
