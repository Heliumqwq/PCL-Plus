using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PCL;

/// <summary>
///     投影 / 结构文件解析（.litematic 与 Sponge .schem），供 2D / 3D 预览使用。
///     只读解析，不修改文件。
/// </summary>
public class SchematicVolume
{
    /// <summary>允许的最大体积（方块数），超过则拒绝加载，避免内存与渲染压力。</summary>
    public const long MaxVolume = 4_000_000;

    public string SourcePath { get; private set; } = "";
    public string Format { get; private set; } = "";
    public string Title { get; private set; } = "";
    public int SizeX { get; private set; }
    public int SizeY { get; private set; }
    public int SizeZ { get; private set; }
    public List<string> Palette { get; } = [];
    public int[] Blocks { get; private set; } = [];
    public int NonAirCount { get; private set; }
    public int RegionCount { get; private set; } = 1;

    public bool IsAirIndex(int index) => index < 0 || index >= Palette.Count || _IsAirName(Palette[index]);

    public int GetIndex(int x, int y, int z)
    {
        if (x < 0 || y < 0 || z < 0 || x >= SizeX || y >= SizeY || z >= SizeZ) return -1;
        return Blocks[(y * SizeZ + z) * SizeX + x];
    }

    public bool IsSolid(int x, int y, int z) => !IsAirIndex(GetIndex(x, y, z));

    public string GetBlockName(int x, int y, int z)
    {
        var index = GetIndex(x, y, z);
        return index >= 0 && index < Palette.Count ? Palette[index] : "minecraft:air";
    }

    private static bool _IsAirName(string name)
    {
        var n = name.StartsWith("minecraft:", StringComparison.OrdinalIgnoreCase) ? name[10..] : name;
        return n is "air" or "cave_air" or "void_air" or "structure_void";
    }

    /// <summary>
    ///     加载文件，自动按扩展名或内容识别 litematic / schem。
    /// </summary>
    public static SchematicVolume Load(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("文件不存在", path);
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var volume = extension switch
        {
            ".litematic" => LoadLitematic(path),
            ".schem" or ".schematic" => LoadSchem(path),
            _ => throw new NotSupportedException("仅支持 .litematic 与 .schem 文件")
        };
        volume.SourcePath = path;
        volume.Title = Path.GetFileNameWithoutExtension(path);
        return volume;
    }

    private static SchematicVolume LoadLitematic(string path)
    {
        var root = ModNbt.ReadFile(path) ?? throw new InvalidDataException("无法解析投影文件（不是有效的 NBT）");
        var regions = root.GetCompound("Regions");
        if (regions is null || regions.Count == 0) throw new InvalidDataException("投影里没有任何区域");

        // 第一遍：用 long 计算各区域规范化后的范围，避免极端坐标/尺寸造成 int 溢出
        var parsed = new List<(long Px, long Py, long Pz, int Sx, int Sy, int Sz, Dictionary<string, object?> Region)>();
        long minX = long.MaxValue;
        long minY = long.MaxValue;
        long minZ = long.MaxValue;
        long maxX = long.MinValue;
        long maxY = long.MinValue;
        long maxZ = long.MinValue;

        foreach (var (_, value) in regions)
        {
            if (value is not Dictionary<string, object?> region) continue;
            var size = region.GetCompound("Size");
            var position = region.GetCompound("Position");
            if (size is null) continue;
            long sx = size.GetInt("x");
            long sy = size.GetInt("y");
            long sz = size.GetInt("z");
            long px = position.GetInt("x");
            long py = position.GetInt("y");
            long pz = position.GetInt("z");
            if (sx < 0) { px += sx; sx = -sx; }
            if (sy < 0) { py += sy; sy = -sy; }
            if (sz < 0) { pz += sz; sz = -sz; }
            if (sx <= 0 || sy <= 0 || sz <= 0) continue;
            if (sx > MaxVolume || sy > MaxVolume || sz > MaxVolume)
                throw new InvalidDataException("投影区域尺寸异常（超过单区域上限）");

            parsed.Add((px, py, pz, (int)sx, (int)sy, (int)sz, region));
            minX = Math.Min(minX, px);
            minY = Math.Min(minY, py);
            minZ = Math.Min(minZ, pz);
            maxX = Math.Max(maxX, px + sx - 1);
            maxY = Math.Max(maxY, py + sy - 1);
            maxZ = Math.Max(maxZ, pz + sz - 1);
        }

        if (parsed.Count == 0) throw new InvalidDataException("投影区域尺寸无效");

        var spanX = maxX - minX + 1;
        var spanY = maxY - minY + 1;
        var spanZ = maxZ - minZ + 1;
        if (spanX <= 0 || spanY <= 0 || spanZ <= 0 || spanX > MaxVolume || spanY > MaxVolume || spanZ > MaxVolume
            || spanX * spanY > MaxVolume / spanZ)
            throw new InvalidDataException($"投影体积过大（{spanX}×{spanY}×{spanZ}），超过预览上限");
        var sizeX = (int)spanX;
        var sizeY = (int)spanY;
        var sizeZ = (int)spanZ;
        var volume = (long)sizeX * sizeY * sizeZ;

        var result = new SchematicVolume
        {
            Format = "Litematica",
            SizeX = sizeX,
            SizeY = sizeY,
            SizeZ = sizeZ,
            RegionCount = parsed.Count,
            Blocks = new int[volume]
        };
        Array.Fill(result.Blocks, -1);
        var paletteMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var (px, py, pz, sx, sy, sz, region) in parsed)
        {
            var regionPalette = new List<int>();
            if (region.GetValueOrDefault("BlockStatePalette") is List<object?> palette)
                foreach (var item in palette)
                {
                    var name = (item as Dictionary<string, object?>)?.GetString("Name") ?? "minecraft:air";
                    if (!paletteMap.TryGetValue(name, out var globalIndex))
                    {
                        globalIndex = result.Palette.Count;
                        result.Palette.Add(name);
                        paletteMap[name] = globalIndex;
                    }

                    regionPalette.Add(globalIndex);
                }

            if (regionPalette.Count == 0)
            {
                regionPalette.Add(0);
                if (result.Palette.Count == 0) result.Palette.Add("minecraft:air");
            }

            var states = region.GetValueOrDefault("BlockStates") as long[];
            var cellCount = (long)sx * sy * sz;
            if (cellCount <= 0 || cellCount > MaxVolume) continue;
            var offsetX = (int)(px - minX);
            var offsetY = (int)(py - minY);
            var offsetZ = (int)(pz - minZ);

            if (states is null || states.Length == 0)
            {
                // 只有一种方块时可能不写 BlockStates
                for (var y = 0; y < sy; y++)
                for (var z = 0; z < sz; z++)
                for (var x = 0; x < sx; x++)
                    result.Blocks[((offsetY + y) * sizeZ + offsetZ + z) * sizeX + offsetX + x] = regionPalette[0];
                continue;
            }

            var bits = Math.Max(2, (int)Math.Ceiling(Math.Log2(Math.Max(2, regionPalette.Count))));
            var mask = (1L << bits) - 1;
            for (long i = 0; i < cellCount; i++)
            {
                var bitIndex = i * bits;
                var word = (int)(bitIndex >> 6);
                var offset = (int)(bitIndex & 63);
                if (word >= states.Length) break;
                long value = states[word] >> offset;
                if (offset + bits > 64 && word + 1 < states.Length)
                    value |= states[word + 1] << (64 - offset);
                var paletteIndex = (int)(value & mask);
                if (paletteIndex >= regionPalette.Count) continue;

                var y = (int)(i / ((long)sx * sz));
                var rem = i % ((long)sx * sz);
                var z = (int)(rem / sx);
                var x = (int)(rem % sx);
                result.Blocks[((offsetY + y) * sizeZ + offsetZ + z) * sizeX + offsetX + x] = regionPalette[paletteIndex];
            }
        }

        result.NonAirCount = result.Blocks.Count(index => !result.IsAirIndex(index));
        return result;
    }

    private static SchematicVolume LoadSchem(string path)
    {
        var root = ModNbt.ReadFile(path) ?? throw new InvalidDataException("无法解析结构文件（不是有效的 NBT）");
        var schematic = root.GetCompound("Schematic") ?? root;
        // Sponge 结构的尺寸字段是 TAG_Short，不能直接用 GetInt（只认 int）
        static int ReadNum(Dictionary<string, object?>? node, string lower, string upper)
        {
            var value = node?.GetValueOrDefault(lower) ?? node?.GetValueOrDefault(upper);
            return value switch
            {
                short s => s,
                byte b => b,
                int i => i,
                long l => (int)l,
                _ => 0
            };
        }

        var width = ReadNum(schematic, "Width", "WIDTH");
        var height = ReadNum(schematic, "Height", "HEIGHT");
        var length = ReadNum(schematic, "Length", "LENGTH");
        if (width <= 0 || height <= 0 || length <= 0)
            throw new InvalidDataException("未能读取结构尺寸（格式可能不受支持）");

        var volume = (long)width * height * length;
        if (volume > MaxVolume) throw new InvalidDataException($"结构体积过大（{width}×{height}×{length}），超过预览上限");

        var result = new SchematicVolume
        {
            Format = "Sponge Schematic",
            SizeX = width,
            SizeY = height,
            SizeZ = length,
            Blocks = new int[volume]
        };
        Array.Fill(result.Blocks, -1);

        // 调色板：方块状态字符串 → 索引
        var paletteIndex = new Dictionary<int, int>();
        if (schematic.GetCompound("Palette") is { } palette)
            foreach (var (state, value) in palette)
            {
                if (value is not int index) continue;
                if (!paletteIndex.ContainsKey(index))
                    paletteIndex[index] = _PaletteIndex(result, state);
            }

        if (schematic.GetValueOrDefault("BlockData") is not byte[] blockData)
            throw new InvalidDataException("结构缺少 BlockData 字段");

        var cursor = 0;
        for (var i = 0; i < volume; i++)
        {
            var value = 0;
            var shift = 0;
            var complete = false;
            while (cursor < blockData.Length)
            {
                var b = blockData[cursor++];
                value |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                {
                    complete = true;
                    break;
                }

                shift += 7;
                if (shift > 35) throw new InvalidDataException("BlockData 编码异常");
            }

            if (!complete) throw new InvalidDataException("BlockData 数据不完整（文件可能已损坏）");

            var y = (int)(i / ((long)width * length));
            var rem = i % ((long)width * length);
            var z = (int)(rem / width);
            var x = (int)(rem % width);
            result.Blocks[(y * length + z) * width + x] = paletteIndex.GetValueOrDefault(value, -1);
        }

        result.NonAirCount = result.Blocks.Count(index => !result.IsAirIndex(index));
        return result;
    }

    private static int _PaletteIndex(SchematicVolume volume, string state)
    {
        // 只取方块名（去掉 [properties]），用于配色与显示
        var bracket = state.IndexOf('[');
        var name = bracket > 0 ? state[..bracket] : state;
        if (name.Length == 0) name = "minecraft:air";
        var existing = volume.Palette.FindIndex(p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase));
        if (existing >= 0) return existing;
        volume.Palette.Add(name);
        return volume.Palette.Count - 1;
    }

    /// <summary>
    ///     统计各方块数量，按数量从多到少排序。layer 为 null 时统计全部层。
    /// </summary>
    public List<(string Name, int Count)> GetStatistics(int? layer = null)
    {
        var counts = new Dictionary<int, int>();
        var total = 0;
        for (var y = 0; y < SizeY; y++)
        {
            if (layer.HasValue && y != layer.Value) continue;
            for (var i = 0; i < SizeX * SizeZ; i++)
            {
                var index = Blocks[y * SizeX * SizeZ + i];
                if (IsAirIndex(index)) continue;
                counts[index] = counts.GetValueOrDefault(index) + 1;
                total++;
            }
        }

        return counts.OrderByDescending(kv => kv.Value)
            .Select(kv => (Palette[kv.Key], kv.Value))
            .ToList();
    }

    /// <summary>统计某一层内非空气方块数量。</summary>
    public int GetLayerBlockCount(int layer)
    {
        if (layer < 0 || layer >= SizeY) return 0;
        var count = 0;
        for (var i = 0; i < SizeX * SizeZ; i++)
            if (!IsAirIndex(Blocks[layer * SizeX * SizeZ + i])) count++;
        return count;
    }

    #region 方块配色

    private static readonly Dictionary<string, uint> KnownColors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["stone"] = 0xFF7D7D7D, ["cobblestone"] = 0xFF6E6E6E, ["mossy_cobblestone"] = 0xFF5F6B4E,
        ["stone_bricks"] = 0xFF7A7A7A, ["granite"] = 0xFF9A6B5A, ["diorite"] = 0xFFBDBDBD,
        ["andesite"] = 0xFF888888, ["deepslate"] = 0xFF4A4A4E, ["cobbled_deepslate"] = 0xFF4C4C50,
        ["dirt"] = 0xFF866043, ["grass_block"] = 0xFF5D9B3A, ["podzol"] = 0xFF6A4B1E,
        ["coarse_dirt"] = 0xFF7A5336, ["mycelium"] = 0xFF6F6262, ["mud"] = 0xFF3C3539,
        ["sand"] = 0xFFDBD3A0, ["red_sand"] = 0xFFD3A04A, ["sandstone"] = 0xFFD8CE9C,
        ["red_sandstone"] = 0xFFB4601E, ["gravel"] = 0xFF817F7F, ["clay"] = 0xFF9AA3B2,
        ["oak_planks"] = 0xFFB08B52, ["spruce_planks"] = 0xFF735331, ["birch_planks"] = 0xFFC6B97A,
        ["jungle_planks"] = 0xFFA57B4E, ["acacia_planks"] = 0xFFAD5D32, ["dark_oak_planks"] = 0xFF472F19,
        ["mangrove_planks"] = 0xFF7A3B2E, ["cherry_planks"] = 0xFFE5B8AE, ["bamboo_planks"] = 0xFFC9A34E,
        ["crimson_planks"] = 0xFF6A3457, ["warped_planks"] = 0xFF2B6866,
        ["oak_log"] = 0xFF6B5333, ["spruce_log"] = 0xFF3E2C18, ["birch_log"] = 0xFFD8D3C8,
        ["oak_leaves"] = 0xFF3F7F2B, ["spruce_leaves"] = 0xFF3C5E46, ["birch_leaves"] = 0xFF6D9A4B,
        ["water"] = 0xFF2F6FD0, ["lava"] = 0xFFD45A12, ["ice"] = 0xFF8CB8F0, ["packed_ice"] = 0xFF9AB4E8,
        ["snow"] = 0xFFF2F8F8, ["snow_block"] = 0xFFF2F8F8, ["glass"] = 0xFFC8E8FF, ["tinted_glass"] = 0xFF3E3E46,
        ["bricks"] = 0xFF96503F, ["iron_block"] = 0xFFD8D8D8, ["gold_block"] = 0xFFF2D24B,
        ["diamond_block"] = 0xFF5FE0D8, ["emerald_block"] = 0xFF52D96C, ["lapis_block"] = 0xFF2A4FB5,
        ["redstone_block"] = 0xFFB02010, ["coal_block"] = 0xFF1A1A1A, ["copper_block"] = 0xFFC06B4E,
        ["obsidian"] = 0xFF1B1226, ["bedrock"] = 0xFF3A3A3A, ["netherrack"] = 0xFF6A2B2B,
        ["soul_sand"] = 0xFF5A4636, ["glowstone"] = 0xFFD9B36A, ["sea_lantern"] = 0xFFA7D7D2,
        ["prismarine"] = 0xFF63A79A, ["quartz_block"] = 0xFFECE6DD, ["terracotta"] = 0xFF9E5B43,
        ["end_stone"] = 0xFFDBDE9F, ["purpur_block"] = 0xFFA97CA9, ["hay_block"] = 0xFFC6A02C,
        ["bookshelf"] = 0xFF8A6A3F, ["crafting_table"] = 0xFF9B6B3E, ["furnace"] = 0xFF6E6E6E,
        ["iron_bars"] = 0xFF9C9C9C, ["chain"] = 0xFF4C5560, ["lantern"] = 0xFFFFC96B,
        ["torch"] = 0xFFFFC234, ["white_wool"] = 0xFFE9ECEC, ["red_wool"] = 0xFFA02722,
        ["blue_wool"] = 0xFF35399D, ["yellow_wool"] = 0xFFF8C627, ["green_wool"] = 0xFF546D1B,
        ["black_wool"] = 0xFF16181C, ["orange_wool"] = 0xFFF07613, ["lime_wool"] = 0xFF70B919,
        ["cyan_wool"] = 0xFF158991, ["purple_wool"] = 0xFF792AAC, ["pink_wool"] = 0xFFED8DAC,
        ["brown_wool"] = 0xFF724728, ["gray_wool"] = 0xFF3E4447, ["light_gray_wool"] = 0xFF8E8E86,
        ["magenta_wool"] = 0xFFBD44B3, ["light_blue_wool"] = 0xFF3AAFD9
    };

    private static readonly (string Key, uint Color)[] ColorWords =
    [
        ("light_blue", 0xFF3AAFD9), ("light_gray", 0xFF8E8E86), ("white", 0xFFE9ECEC),
        ("orange", 0xFFF07613), ("magenta", 0xFFBD44B3), ("yellow", 0xFFF8C627),
        ("lime", 0xFF70B919), ("pink", 0xFFED8DAC), ("gray", 0xFF3E4447),
        ("cyan", 0xFF158991), ("purple", 0xFF792AAC), ("blue", 0xFF35399D),
        ("brown", 0xFF724728), ("green", 0xFF546D1B), ("red", 0xFFA02722),
        ("black", 0xFF16181C)
    ];

    /// <summary>
    ///     根据方块名给出预览颜色（ARGB）。未知方块按名称哈希生成稳定颜色，保证同一方块总是同色。
    /// </summary>
    public static uint GetColorArgb(string blockName)
    {
        var name = blockName.StartsWith("minecraft:", StringComparison.OrdinalIgnoreCase) ? blockName[10..] : blockName;
        var bracket = name.IndexOf('[');
        if (bracket > 0) name = name[..bracket];

        if (KnownColors.TryGetValue(name, out var color)) return color;

        // 同类衍生方块：台阶、楼梯、墙、栅栏等，沿用基块颜色
        foreach (var (key, value) in KnownColors)
            if (name.StartsWith(key, StringComparison.OrdinalIgnoreCase) &&
                name.Length > key.Length && name[key.Length] == '_')
                return value;

        if (name.Contains("planks") || name.Contains("_log") || name.Contains("_wood"))
            return 0xFFA0794E;
        if (name.Contains("leaves"))
            return 0xFF4C8A34;
        if (name.Contains("glass"))
            return 0xFFC8E8FF;
        if (name.Contains("wool") || name.Contains("concrete") || name.Contains("terracotta") ||
            name.Contains("carpet") || name.Contains("stained"))
            foreach (var (key, value) in ColorWords)
                if (name.Contains(key, StringComparison.OrdinalIgnoreCase))
                    return value;
        if (name.Contains("brick"))
            return 0xFF96503F;
        if (name.EndsWith("_ore", StringComparison.OrdinalIgnoreCase))
            return 0xFF8A8A8A;
        if (name.Contains("dark_oak") || name.Contains("deepslate") || name.Contains("blackstone"))
            return 0xFF3F3A3D;

        // 哈希兜底：稳定、可区分
        var hash = 2166136261u;
        foreach (var c in name) hash = (hash ^ (uint)c) * 16777619u;
        var hue = (hash % 360) / 360.0;
        var (r, g, b) = _HsvToRgb(hue, 0.45, 0.72);
        return 0xFF000000u | (uint)(r << 16) | (uint)(g << 8) | (uint)b;
    }

    private static (int R, int G, int B) _HsvToRgb(double h, double s, double v)
    {
        var i = (int)(h * 6);
        var f = h * 6 - i;
        var p = v * (1 - s);
        var q = v * (1 - f * s);
        var t = v * (1 - (1 - f) * s);
        double r, g, b;
        switch (i % 6)
        {
            case 0: r = v; g = t; b = p; break;
            case 1: r = q; g = v; b = p; break;
            case 2: r = p; g = v; b = t; break;
            case 3: r = p; g = q; b = v; break;
            case 4: r = t; g = p; b = v; break;
            default: r = v; g = p; b = q; break;
        }

        return ((int)Math.Round(r * 255), (int)Math.Round(g * 255), (int)Math.Round(b * 255));
    }

    #endregion
}
