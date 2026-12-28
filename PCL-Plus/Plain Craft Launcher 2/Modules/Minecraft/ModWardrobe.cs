using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using PCL.Core.Minecraft.Profile.Models;

namespace PCL;

/// <summary>一套本地保存的皮肤 + 披风搭配。</summary>
public sealed record WardrobeOutfit(string Id, string Name, string SkinFile, string? CapeFile, bool Slim,
    DateTime Created, string Note)
{
    [JsonIgnore] public bool SkinExists => File.Exists(SkinFile);
    [JsonIgnore] public bool CapeExists => CapeFile is not null && File.Exists(CapeFile);
}

public sealed record WardrobeResult(bool Success, string Message, WardrobeOutfit? Outfit);

/// <summary>
///     皮肤衣柜：把多套皮肤与披风搭配（含 Steve / Alex 体型）保存到 PCL\Wardrobe，
///     一键应用到当前离线账号（皮肤写入 PCL\CustomSkin，披风写入 PCL\CustomCape）。
/// </summary>
public static class ModWardrobe
{
    public static string Root => Path.Combine(ModBase.exePath, "PCL", "Wardrobe");
    private static string IndexPath => Path.Combine(Root, "outfits.json");

    private sealed class IndexData
    {
        public List<WardrobeOutfit> Outfits { get; set; } = [];
    }

    public static List<WardrobeOutfit> LoadAll()
    {
        try
        {
            Directory.CreateDirectory(Root);
            if (!File.Exists(IndexPath)) return [];
            var data = JsonSerializer.Deserialize<IndexData>(File.ReadAllText(IndexPath));
            return data?.Outfits.Where(o => File.Exists(o.SkinFile)).ToList() ?? [];
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 读取衣柜失败", ModBase.LogLevel.Debug);
            return [];
        }
    }

    private static void SaveAll(IEnumerable<WardrobeOutfit> outfits)
    {
        Directory.CreateDirectory(Root);
        var temp = IndexPath + ".pcltmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new IndexData { Outfits = outfits.ToList() },
            new JsonSerializerOptions { WriteIndented = true }));
        if (File.Exists(IndexPath)) File.Replace(temp, IndexPath, IndexPath + ".bak");
        else File.Move(temp, IndexPath);
    }

    /// <summary>新建搭配：把源皮肤与披风复制到衣柜目录，避免原文件移动或删除后失效。</summary>
    public static WardrobeResult Add(string name, string skinPath, string? capePath, bool slim, string note = "")
    {
        try
        {
            var skinError = ValidateSkin(skinPath);
            if (skinError is not null) return new WardrobeResult(false, skinError, null);
            if (!string.IsNullOrWhiteSpace(capePath))
            {
                var capeError = ValidateCape(capePath);
                if (capeError is not null) return new WardrobeResult(false, capeError, null);
            }

            Directory.CreateDirectory(Path.Combine(Root, "Skins"));
            Directory.CreateDirectory(Path.Combine(Root, "Capes"));
            var id = "outfit-" + Guid.NewGuid().ToString("N")[..10];
            var skinTarget = Path.Combine(Root, "Skins", id + ".png");
            File.Copy(skinPath, skinTarget, true);
            string? capeTarget = null;
            if (!string.IsNullOrWhiteSpace(capePath))
            {
                capeTarget = Path.Combine(Root, "Capes", id + ".png");
                File.Copy(capePath!, capeTarget, true);
            }

            var outfit = new WardrobeOutfit(id, string.IsNullOrWhiteSpace(name) ? "未命名搭配" : name.Trim(),
                skinTarget, capeTarget, slim, DateTime.Now, note ?? "");
            var items = LoadAll();
            items.Add(outfit);
            SaveAll(items);
            return new WardrobeResult(true, "已保存搭配：" + outfit.Name, outfit);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 保存搭配失败", ModBase.LogLevel.Debug);
            return new WardrobeResult(false, "保存失败：" + ex.Message, null);
        }
    }

    public static WardrobeResult Update(WardrobeOutfit outfit)
    {
        try
        {
            var items = LoadAll();
            var index = items.FindIndex(o => o.Id == outfit.Id);
            if (index < 0) return new WardrobeResult(false, "找不到该搭配。", null);
            items[index] = outfit;
            SaveAll(items);
            return new WardrobeResult(true, "已更新搭配：" + outfit.Name, outfit);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 更新搭配失败", ModBase.LogLevel.Debug);
            return new WardrobeResult(false, "更新失败：" + ex.Message, null);
        }
    }

    /// <summary>更新选中搭配的名称、体型与实际皮肤/披风文件；文件变化时复制到衣柜并清理旧文件。</summary>
    public static WardrobeResult UpdateFiles(WardrobeOutfit outfit, string name, string skinPath,
        string? capePath, bool slim)
    {
        try
        {
            var skinError = ValidateSkin(skinPath);
            if (skinError is not null) return new WardrobeResult(false, skinError, null);
            if (!string.IsNullOrWhiteSpace(capePath))
            {
                var capeError = ValidateCape(capePath);
                if (capeError is not null) return new WardrobeResult(false, capeError, null);
            }

            var items = LoadAll();
            var index = items.FindIndex(o => o.Id == outfit.Id);
            if (index < 0) return new WardrobeResult(false, "找不到该搭配。", null);
            var old = items[index];
            var newSkin = old.SkinFile;
            var newCape = old.CapeFile;
            if (!Path.GetFullPath(skinPath).Equals(Path.GetFullPath(old.SkinFile), StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(Path.Combine(Root, "Skins"));
                newSkin = Path.Combine(Root, "Skins", old.Id + "-" + Guid.NewGuid().ToString("N")[..6] + ".png");
                File.Copy(skinPath, newSkin, true);
            }

            var capeChanged = !string.Equals(capePath, old.CapeFile, StringComparison.OrdinalIgnoreCase);
            if (capeChanged)
            {
                if (string.IsNullOrWhiteSpace(capePath)) newCape = null;
                else
                {
                    Directory.CreateDirectory(Path.Combine(Root, "Capes"));
                    newCape = Path.Combine(Root, "Capes", old.Id + "-" + Guid.NewGuid().ToString("N")[..6] + ".png");
                    File.Copy(capePath!, newCape, true);
                }
            }

            var updated = old with { Name = string.IsNullOrWhiteSpace(name) ? "未命名搭配" : name.Trim(), SkinFile = newSkin, CapeFile = newCape, Slim = slim };
            items[index] = updated;
            SaveAll(items);
            // 仅在索引成功保存后清理被替换的旧文件；清理失败不影响已保存的新搭配
            if (!string.Equals(old.SkinFile, newSkin, StringComparison.OrdinalIgnoreCase) && File.Exists(old.SkinFile))
            {
                try { File.Delete(old.SkinFile); }
                catch (Exception ex) { ModBase.Log(ex, "[Wardrobe] 清理旧皮肤文件失败", ModBase.LogLevel.Debug); }
            }

            if (capeChanged && old.CapeFile is not null && File.Exists(old.CapeFile) &&
                !string.Equals(old.CapeFile, newCape, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(old.CapeFile); }
                catch (Exception ex) { ModBase.Log(ex, "[Wardrobe] 清理旧披风文件失败", ModBase.LogLevel.Debug); }
            }

            return new WardrobeResult(true, "已更新搭配：" + updated.Name, updated);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 更新搭配文件失败", ModBase.LogLevel.Debug);
            return new WardrobeResult(false, "更新失败：" + ex.Message, null);
        }
    }

    public static bool Remove(WardrobeOutfit outfit)
    {
        try
        {
            SaveAll(LoadAll().Where(o => o.Id != outfit.Id));
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 删除搭配失败", ModBase.LogLevel.Debug);
            return false;
        }

        // 索引已更新成功，旧文件清理失败只记录日志，避免误报删除失败
        try
        {
            if (File.Exists(outfit.SkinFile)) File.Delete(outfit.SkinFile);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 清理旧皮肤文件失败", ModBase.LogLevel.Debug);
        }

        try
        {
            if (outfit.CapeFile is not null && File.Exists(outfit.CapeFile)) File.Delete(outfit.CapeFile);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 清理旧披风文件失败", ModBase.LogLevel.Debug);
        }

        return true;
    }

    /// <summary>把搭配应用到离线账号：覆盖该 UUID 的本地皮肤与披风文件。</summary>
    public static WardrobeResult ApplyToProfile(WardrobeOutfit outfit, McProfile? profile)
    {
        if (profile is null || profile.ProfileType != ProfileType.Offline)
            return new WardrobeResult(false, "只能应用到离线账号。", null);
        try
        {
            if (!File.Exists(outfit.SkinFile)) return new WardrobeResult(false, "该搭配的皮肤文件已丢失。", null);
            var skinFolder = Path.Combine(ModBase.exePath, "PCL", "CustomSkin");
            Directory.CreateDirectory(skinFolder);
            CopyIfDifferent(outfit.SkinFile, Path.Combine(skinFolder, profile.Uuid + ".png"));
            var capeFolder = ModCapeLibrary.ActiveRoot;
            var capeTarget = Path.Combine(capeFolder, profile.Uuid + ".png");
            if (outfit.CapeExists)
            {
                Directory.CreateDirectory(capeFolder);
                CopyIfDifferent(outfit.CapeFile!, capeTarget);
                File.WriteAllText(Path.Combine(capeFolder, profile.Uuid + ".json"),
                    JsonSerializer.Serialize(new { Id = outfit.Id, Name = outfit.Name, BuiltIn = false }));
            }
            else if (File.Exists(capeTarget))
            {
                File.Delete(capeTarget);
                var meta = Path.Combine(capeFolder, profile.Uuid + ".json");
                if (File.Exists(meta)) File.Delete(meta);
            }

            return new WardrobeResult(true,
                $"已为「{profile.UserName}」应用搭配「{outfit.Name}」" + (outfit.CapeExists ? "（含披风）" : "（无披风）") + "。", outfit);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 应用搭配失败", ModBase.LogLevel.Debug);
            return new WardrobeResult(false, "应用失败：" + ex.Message, null);
        }
    }

    private static void CopyIfDifferent(string source, string target)
    {
        if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) return;
        File.Copy(source, target, true);
    }

    public static string? ValidateSkin(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "找不到皮肤文件。";
        try
        {
            using var image = Image.FromFile(path);
            if (image.RawFormat.Guid != System.Drawing.Imaging.ImageFormat.Png.Guid) return "皮肤必须是 PNG 格式。";
            if (image.Width != 64 || (image.Height != 32 && image.Height != 64))
                return $"皮肤尺寸应为 64×32 或 64×64，当前 {image.Width}×{image.Height}。";
            if (new FileInfo(path).Length > 1024 * 1024) return "皮肤文件过大（上限 1 MB）。";
            return null;
        }
        catch (Exception ex)
        {
            return "读取皮肤失败：" + ex.Message;
        }
    }

    public static string? ValidateCape(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "找不到披风文件。";
        try
        {
            using var image = Image.FromFile(path);
            if (image.RawFormat.Guid != System.Drawing.Imaging.ImageFormat.Png.Guid) return "披风必须是 PNG 格式。";
            if (image.Width != 64 || (image.Height != 32 && image.Height != 64))
                return $"披风尺寸应为 64×32 或 64×64，当前 {image.Width}×{image.Height}。";
            if (new FileInfo(path).Length > 512 * 1024) return "披风文件过大（上限 512 KB）。";
            return null;
        }
        catch (Exception ex)
        {
            return "读取披风失败：" + ex.Message;
        }
    }
}
