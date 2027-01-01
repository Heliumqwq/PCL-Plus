using System;
using System.Collections.Generic;
using System.Linq;

namespace PCL;

/// <summary>Java 版旧式 48 位随机数，用于复现史莱姆区块与结构散布。</summary>
public sealed class SeedJavaRandom
{
    private const long Multiplier = 0x5DEECE66DL;
    private const long Addend = 0xBL;
    private const long Mask = (1L << 48) - 1;
    private long _seed;

    public SeedJavaRandom(long seed)
    {
        _seed = (seed ^ Multiplier) & Mask;
    }

    public int Next(int bits)
    {
        _seed = (_seed * Multiplier + Addend) & Mask;
        return (int)((ulong)_seed >> (48 - bits));
    }

    public int NextInt(int bound)
    {
        if (bound <= 0) throw new ArgumentOutOfRangeException(nameof(bound));
        if ((bound & -bound) == bound) return (int)((long)bound * Next(31) >> 31);
        int bits, val;
        do
        {
            bits = Next(31);
            val = bits % bound;
        } while (bits - val + (bound - 1) < 0);
        return val;
    }

    public long NextLong() => ((long)Next(32) << 32) + Next(32);
    public double NextDouble() => (((long)Next(26) << 27) + Next(27)) / (double)(1L << 53);
}

public enum SeedDimension
{
    Overworld = 0,
    Nether = 1,
    End = 2
}

/// <summary>结构类型及其散布规则。Region 为区块对齐前的散布边长（方块）。</summary>
public sealed class SeedStructureType
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Mark { get; init; } = "";
    public uint Color { get; init; }
    public int Region { get; init; } = 512;
    public long Salt { get; init; }
    /// <summary>位掩码：1 主世界，2 下界，4 末地。</summary>
    public int Dimensions { get; init; } = 1;
    public bool OuterEndOnly { get; init; }
}

public sealed record SeedStructure(string TypeId, string Name, string Mark, uint Color, int X, int Z);

public static class ModSeedMap
{
    public static readonly SeedStructureType[] Structures =
    [
        new() { Id = "village", Name = "村庄", Mark = "村", Color = 0xFFE8B84B, Region = 512, Salt = 10387312L },
        new() { Id = "outpost", Name = "掠夺者前哨站", Mark = "哨", Color = 0xFFB05A9A, Region = 512, Salt = 165745296L },
        new() { Id = "desert_temple", Name = "沙漠神殿", Mark = "沙", Color = 0xFFE0A040, Region = 512, Salt = 14357617L },
        new() { Id = "jungle_temple", Name = "丛林神庙", Mark = "丛", Color = 0xFF3F9B55, Region = 512, Salt = 14357619L },
        new() { Id = "witch_hut", Name = "女巫小屋", Mark = "巫", Color = 0xFF9B6BCB, Region = 512, Salt = 14357620L },
        new() { Id = "igloo", Name = "雪屋", Mark = "雪", Color = 0xFF8FD4F0, Region = 512, Salt = 14357618L },
        new() { Id = "monument", Name = "海底神殿", Mark = "海", Color = 0xFF3D8FB8, Region = 512, Salt = 10387313L },
        new() { Id = "mansion", Name = "林地府邸", Mark = "府", Color = 0xFF8B5A3C, Region = 1280, Salt = 10387319L },
        new() { Id = "ruined_portal", Name = "废弃传送门", Mark = "门", Color = 0xFFC56BD8, Region = 512, Salt = 34222645L, Dimensions = 3 },
        new() { Id = "ocean_ruins", Name = "海底废墟", Mark = "废", Color = 0xFF58A9A0, Region = 384, Salt = 14357621L },
        new() { Id = "shipwreck", Name = "沉船", Mark = "船", Color = 0xFFB68A5C, Region = 384, Salt = 165745295L },
        new() { Id = "buried_treasure", Name = "埋藏的宝藏", Mark = "宝", Color = 0xFFE6D24A, Region = 256, Salt = 10387320L },
        new() { Id = "nether_fortress", Name = "下界要塞", Mark = "堡", Color = 0xFFC0392B, Region = 432, Salt = 30084232L, Dimensions = 2 },
        new() { Id = "bastion", Name = "堡垒遗迹", Mark = "垒", Color = 0xFF8E6F9E, Region = 432, Salt = 30084233L, Dimensions = 2 },
        new() { Id = "end_city", Name = "末地城", Mark = "城", Color = 0xFFD9A7E0, Region = 256, Salt = 10387313L, Dimensions = 4, OuterEndOnly = true }
    ];

    public static SeedStructureType? FindStructureType(string id) =>
        Structures.FirstOrDefault(s => s.Id == id);

    /// <summary>把种子文本转为 Java 版使用的 long：纯数字直接解析，其他文本按 Java String.hashCode 折叠。</summary>
    public static bool TryParseSeed(string text, out long seed)
    {
        text = (text ?? "").Trim();
        seed = 0;
        if (text.Length == 0) return false;
        if (long.TryParse(text, out seed)) return true;
        unchecked
        {
            var hash = 0;
            foreach (var c in text) hash = 31 * hash + c;
            seed = (long)hash;
            return true;
        }
    }

    public static string SeedToText(long seed) => seed.ToString();

    private static int FloorDiv(int a, int b)
    {
        var q = a / b;
        return a % b != 0 && (a ^ b) < 0 ? q - 1 : q;
    }

    private static int FloorMod(int a, int b) => a - FloorDiv(a, b) * b;

    /// <summary>复现 Java 版史莱姆区块判定。</summary>
    public static bool IsSlimeChunk(long worldSeed, int chunkX, int chunkZ)
    {
        unchecked
        {
            var s = worldSeed + (long)chunkX * chunkX * 4987142L + (long)chunkX * 5947611L +
                    (long)chunkZ * chunkZ * 4392871L + (long)chunkZ * 389711L ^ 987234911L;
            return new SeedJavaRandom(s).NextInt(10) == 0;
        }
    }

    /// <summary>估算世界出生点（与 Java 版出生点搜索的偏移范围一致，位于原点附近）。</summary>
    public static (int X, int Z) GetSpawn(long worldSeed)
    {
        var random = new SeedJavaRandom(worldSeed);
        return (random.NextInt(128) - 64, random.NextInt(128) - 64);
    }

    /// <summary>按 Java 版要塞环生成前 3 环（19 座）要塞位置。</summary>
    public static List<(int X, int Z)> GetStrongholds(long worldSeed)
    {
        var list = new List<(int X, int Z)>();
        var random = new SeedJavaRandom(worldSeed);
        int[] counts = [3, 6, 10];
        for (var ring = 0; ring < counts.Length; ring++)
        {
            var angle = random.NextDouble() * Math.PI * 2;
            var min = 1408 + ring * 3072;
            for (var i = 0; i < counts[ring]; i++)
            {
                var dist = min + (random.NextDouble() - 0.5) * 2 * 1280 / 2;
                angle += Math.PI * 2 / counts[ring] + (random.NextDouble() - 0.5) * 0.12;
                list.Add((-(int)Math.Round(Math.Cos(angle) * dist), -(int)Math.Round(Math.Sin(angle) * dist)));
            }
        }

        return list;
    }

    private static bool StructureAllowed(SeedStructureType type, SeedDimension dim, int x, int z)
    {
        var bit = 1 << (int)dim;
        if ((type.Dimensions & bit) == 0) return false;
        if (type.OuterEndOnly && Math.Sqrt((double)x * x + (double)z * z) < 1100) return false;
        return true;
    }

    /// <summary>计算指定结构在某个散布区域内的候选位置。区域大小按方块计。</summary>
    public static (int X, int Z) StructurePosition(SeedStructureType type, long worldSeed, int regionX, int regionZ)
    {
        unchecked
        {
            var random = new SeedJavaRandom(worldSeed + regionX * 341873128712L + regionZ * 132897987541L + type.Salt);
            var span = Math.Max(64, type.Region - 96);
            var x = regionX * type.Region + 48 + random.NextInt(span);
            var z = regionZ * type.Region + 48 + random.NextInt(span);
            return (x, z);
        }
    }

    /// <summary>枚举中心附近（方块半径 radius）内的某种结构。</summary>
    public static List<SeedStructure> GetStructures(long worldSeed, SeedStructureType type, SeedDimension dim,
        int centerX, int centerZ, int radius)
    {
        var result = new List<SeedStructure>();
        if ((type.Dimensions & (1 << (int)dim)) == 0) return result;
        int r = Math.Max(type.Region, radius);
        var minRX = FloorDiv(centerX - r, type.Region);
        var maxRX = FloorDiv(centerX + r, type.Region);
        var minRZ = FloorDiv(centerZ - r, type.Region);
        var maxRZ = FloorDiv(centerZ + r, type.Region);
        // 防御：极端范围限制区域数量
        if ((long)(maxRX - minRX + 1) * (maxRZ - minRZ + 1) > 20000) return result;
        for (var rx = minRX; rx <= maxRX; rx++)
        for (var rz = minRZ; rz <= maxRZ; rz++)
        {
            var (x, z) = StructurePosition(type, worldSeed, rx, rz);
            if ((long)(x - centerX) * (x - centerX) + (long)(z - centerZ) * (z - centerZ) > (long)r * r) continue;
            if (!StructureAllowed(type, dim, x, z)) continue;
            result.Add(new SeedStructure(type.Id, type.Name, type.Mark, type.Color, x, z));
        }

        return result;
    }

    /// <summary>查找距中心最近的某种结构，按距离升序返回。</summary>
    /// <summary>主世界与下界坐标换算（1:8），同维度或涉及末地时按原坐标向下取整返回。</summary>
    public static (int X, int Z) ConvertCoordinates(double x, double z, SeedDimension from, SeedDimension to)
    {
        var scale = 1.0;
        if (from == SeedDimension.Overworld && to == SeedDimension.Nether) scale = 1.0 / 8.0;
        else if (from == SeedDimension.Nether && to == SeedDimension.Overworld) scale = 8.0;
        return ((int)Math.Floor(x * scale), (int)Math.Floor(z * scale));
    }

    /// <summary>计算两点间的水平直线距离、曼哈顿距离与坐标差。</summary>
    public static (double Distance, double Manhattan, double DeltaX, double DeltaZ) MeasureDistance(
        double x1, double z1, double x2, double z2)
    {
        var dx = x2 - x1;
        var dz = z2 - z1;
        return (Math.Sqrt(dx * dx + dz * dz), Math.Abs(dx) + Math.Abs(dz), dx, dz);
    }

    /// <summary>生成在指定维度传送到对应坐标的指令（Java 版 /execute in ... run tp）。</summary>
    public static string BuildTpCommand(int x, int z, SeedDimension dimension)
    {
        var dim = dimension switch
        {
            SeedDimension.Nether => "minecraft:the_nether",
            SeedDimension.End => "minecraft:the_end",
            _ => "minecraft:overworld"
        };
        return $"/execute in {dim} run tp @s {x} ~ {z}";
    }

    public static List<(SeedStructure Structure, double Distance)> FindNearest(long worldSeed, string typeId,
        SeedDimension dim, int centerX, int centerZ, int count = 5)
    {
        var output = new List<(SeedStructure, double)>();
        if (typeId == "slime")
        {
            if (dim != SeedDimension.Overworld) return output;
            var cx = FloorDiv(centerX, 16);
            var cz = FloorDiv(centerZ, 16);
            for (var r = 0; r <= 200 && output.Count < count; r++)
            {
                for (var dx = -r; dx <= r; dx++)
                for (var dz = -r; dz <= r; dz++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r) continue;
                    if (!IsSlimeChunk(worldSeed, cx + dx, cz + dz)) continue;
                    var x = (cx + dx) * 16 + 8;
                    var z = (cz + dz) * 16 + 8;
                    var d = Math.Sqrt((double)(x - centerX) * (x - centerX) + (double)(z - centerZ) * (z - centerZ));
                    output.Add((new SeedStructure("slime", "史莱姆区块", "粘", 0xFF5FD35F, x, z), d));
                }

                if (r > 0) output.Sort((a, b) => a.Item2.CompareTo(b.Item2));
            }

            return output.Take(count).ToList();
        }

        if (typeId == "spawn")
        {
            var (sx, sz) = GetSpawn(worldSeed);
            var dist = Math.Sqrt((double)(sx - centerX) * (sx - centerX) + (double)(sz - centerZ) * (sz - centerZ));
            return [(new SeedStructure("spawn", "世界出生点", "生", 0xFF4CD964, sx, sz), dist)];
        }

        if (typeId == "stronghold")
        {
            if (dim != SeedDimension.Overworld) return output;
            return GetStrongholds(worldSeed)
                .Select(p => (new SeedStructure("stronghold", "要塞", "要", 0xFF37C6B0, p.X, p.Z),
                    Math.Sqrt((double)(p.X - centerX) * (p.X - centerX) + (double)(p.Z - centerZ) * (p.Z - centerZ))))
                .OrderBy(p => p.Item2).Take(count).ToList();
        }

        var type = FindStructureType(typeId);
        if (type is null) return output;
        var radius = type.Region * 12;
        var candidates = new List<(SeedStructure, double)>();
        while (radius <= type.Region * 240)
        {
            candidates = GetStructures(worldSeed, type, dim, centerX, centerZ, radius)
                .Select(s => (s, Math.Sqrt((double)(s.X - centerX) * (s.X - centerX) + (double)(s.Z - centerZ) * (s.Z - centerZ))))
                .OrderBy(p => p.Item2).Take(count).ToList();
            if (candidates.Count >= count && candidates[^1].Item2 <= radius * 0.75) break;
            if (candidates.Count >= count && radius >= type.Region * 24) break;
            radius += type.Region * 6;
            if (type.OuterEndOnly && centerX == 0 && centerZ == 0 && radius > 3000) break;
        }

        return candidates;
    }

    #region 生物群系

    public sealed record BiomeInfo(string Id, string Name, uint Color);

    private static readonly Dictionary<string, BiomeInfo> Biomes = new()
    {
        ["ocean"] = new("ocean", "海洋", 0xFF3B6EA8),
        ["deep_ocean"] = new("deep_ocean", "深海", 0xFF284F86),
        ["frozen_ocean"] = new("frozen_ocean", "冻洋", 0xFF4A77A8),
        ["warm_ocean"] = new("warm_ocean", "暖水海洋", 0xFF3F9FBF),
        ["beach"] = new("beach", "沙滩", 0xFFE4D9A0),
        ["river"] = new("river", "河流", 0xFF4B86CC),
        ["plains"] = new("plains", "平原", 0xFF8DB655),
        ["sunflower_plains"] = new("sunflower_plains", "向日葵平原", 0xFFA6C64E),
        ["forest"] = new("forest", "森林", 0xFF5A9A45),
        ["birch_forest"] = new("birch_forest", "桦木森林", 0xFF7DAF5E),
        ["taiga"] = new("taiga", "针叶林", 0xFF4E8068),
        ["snowy_taiga"] = new("snowy_taiga", "积雪针叶林", 0xFF8FB3B8),
        ["snowy_plains"] = new("snowy_plains", "雪原", 0xFFE8F1F4),
        ["ice_spikes"] = new("ice_spikes", "冰刺之地", 0xFFCFE9F5),
        ["desert"] = new("desert", "沙漠", 0xFFE6CE82),
        ["badlands"] = new("badlands", "恶地", 0xFFC46B3B),
        ["savanna"] = new("savanna", "热带草原", 0xFFB6A64F),
        ["jungle"] = new("jungle", "丛林", 0xFF3D8B35),
        ["bamboo_jungle"] = new("bamboo_jungle", "竹林", 0xFF6DA641),
        ["swamp"] = new("swamp", "沼泽", 0xFF536B3C),
        ["mangrove_swamp"] = new("mangrove_swamp", "红树林沼泽", 0xFF5E7F4A),
        ["meadow"] = new("meadow", "草甸", 0xFF7FB85D),
        ["cherry_grove"] = new("cherry_grove", "樱花树林", 0xFFE8A6C2),
        ["stony_peaks"] = new("stony_peaks", "裸岩山峰", 0xFF989898),
        ["jagged_peaks"] = new("jagged_peaks", "尖峭山峰", 0xFFC9D3DB),
        ["snowy_slopes"] = new("snowy_slopes", "积雪山坡", 0xFFDCE8EC),
        ["mushroom_fields"] = new("mushroom_fields", "蘑菇岛", 0xFF9B7FA6),
        ["nether_wastes"] = new("nether_wastes", "下界荒地", 0xFF6E2A2A),
        ["crimson_forest"] = new("crimson_forest", "绯红森林", 0xFF9B2B3C),
        ["warped_forest"] = new("warped_forest", "诡异森林", 0xFF2F8A82),
        ["soul_sand_valley"] = new("soul_sand_valley", "灵魂沙峡谷", 0xFF5A4738),
        ["basalt_deltas"] = new("basalt_deltas", "玄武岩三角洲", 0xFF55545E),
        ["the_end"] = new("the_end", "末地", 0xFFDBDE9F),
        ["end_highlands"] = new("end_highlands", "末地高地", 0xFFC8C77A),
        ["end_midlands"] = new("end_midlands", "末地内陆", 0xFFDBDE9F),
        ["end_barrens"] = new("end_barrens", "末地荒地", 0xFF9E9C8C),
        ["small_end_islands"] = new("small_end_islands", "末地小型岛屿", 0xFFB5B08A)
    };

    public static BiomeInfo GetBiome(long seed, SeedDimension dim, int x, int z)
    {
        if (dim == SeedDimension.Nether) return _NetherBiome(seed, x, z);
        if (dim == SeedDimension.End) return _EndBiome(seed, x, z);
        return _OverworldBiome(seed, x, z);
    }

    private static double _Hash(int x, int z, long seed, int salt)
    {
        unchecked
        {
            ulong h = (ulong)seed + 0x9E3779B97F4A7C15UL * (ulong)(salt + 1);
            h ^= (ulong)(uint)x * 0xBF58476D1CE4E5B9UL;
            h = (h << 31) | (h >> 33);
            h *= 0x94D049BB133111EBUL;
            h ^= (ulong)(uint)z * 0xD6E8FEB86659FD93UL;
            h ^= h >> 30;
            h *= 0xBF58476D1CE4E5B9UL;
            h ^= h >> 27;
            h *= 0x94D049BB133111EBUL;
            h ^= h >> 31;
            return (h >> 11) * (1.0 / 9007199254740992.0) * 2.0 - 1.0;
        }
    }

    private static double _Smooth(double t) => t * t * t * (t * (t * 6 - 15) + 10);

    private static double _ValueNoise(long seed, double x, double z, int salt)
    {
        var x0 = (int)Math.Floor(x);
        var z0 = (int)Math.Floor(z);
        var fx = _Smooth(x - x0);
        var fz = _Smooth(z - z0);
        var a = _Hash(x0, z0, seed, salt);
        var b = _Hash(x0 + 1, z0, seed, salt);
        var c = _Hash(x0, z0 + 1, seed, salt);
        var d = _Hash(x0 + 1, z0 + 1, seed, salt);
        return a + (b - a) * fx + (c - a) * fz + (a - b - c + d) * fx * fz;
    }

    private static double _Fbm(long seed, double x, double z, double scale, int octaves, int salt)
    {
        double total = 0, amp = 1, norm = 0, freq = 1.0 / scale;
        for (var i = 0; i < octaves; i++)
        {
            total += _ValueNoise(seed, x * freq, z * freq, salt + i * 17) * amp;
            norm += amp;
            amp *= 0.5;
            freq *= 2.03;
        }

        return total / norm;
    }

    private static BiomeInfo _OverworldBiome(long seed, int x, int z)
    {
        var cont = _Fbm(seed, x, z, 1500, 4, 1) + 0.25 * _Fbm(seed, x, z, 620, 2, 41);
        var temp = _Fbm(seed, x, z, 1250, 3, 101) + 0.18 * _Fbm(seed, x, z, 360, 2, 111);
        var humid = _Fbm(seed, x, z, 1050, 3, 201) + 0.18 * _Fbm(seed, x, z, 320, 2, 211);
        var ridge = _Fbm(seed, x, z, 420, 3, 301);
        var weird = _Fbm(seed, x, z, 700, 2, 401);

        // 蘑菇岛：罕见、孤立的陆地
        if (weird > 0.62 && cont > 0.05 && cont < 0.42 && temp > 0.05) return Biomes["mushroom_fields"];

        // 海洋
        if (cont < -0.26)
        {
            if (temp < -0.36) return Biomes["frozen_ocean"];
            if (temp > 0.4) return Biomes["warm_ocean"];
            return cont < -0.45 ? Biomes["deep_ocean"] : Biomes["ocean"];
        }

        // 河流：陆地之间蜿蜒的细带
        var river = Math.Abs(_Fbm(seed, x, z, 820, 2, 501));
        if (river < 0.022 && cont < 0.28) return Biomes["river"];

        if (cont < -0.17) return Biomes["beach"];

        // 山地
        if (ridge > 0.34)
        {
            if (ridge > 0.52) return temp < -0.12 ? Biomes["jagged_peaks"] : Biomes["stony_peaks"];
            return temp < -0.08 ? Biomes["snowy_slopes"] : Biomes["meadow"];
        }

        if (ridge > 0.24 && weird > 0.1)
            return temp < -0.1 ? Biomes["snowy_slopes"] : weird > 0.32 ? Biomes["cherry_grove"] : Biomes["meadow"];

        if (temp < -0.38)
        {
            if (weird > 0.42) return Biomes["ice_spikes"];
            return humid > 0.0 ? Biomes["snowy_taiga"] : Biomes["snowy_plains"];
        }

        if (temp < -0.12)
        {
            if (humid > 0.25) return Biomes["taiga"];
            if (humid > -0.05) return Biomes["birch_forest"];
            return Biomes["plains"];
        }

        // 温和带
        if (temp < 0.2)
        {
            if (humid > 0.33 && cont < 0.12) return Biomes["swamp"];
            if (humid > 0.2) return Biomes["forest"];
            if (humid < -0.18) return Biomes["plains"];
            return humid > 0.08 ? Biomes["birch_forest"] : Biomes["plains"];
        }

        // 温暖带
        if (humid > 0.36)
            return weird > 0.18 ? Biomes["bamboo_jungle"] : Biomes["jungle"];
        if (humid > 0.12)
            return temp > 0.38 ? Biomes["savanna"] : Biomes["forest"];
        if (temp > 0.36)
            return weird > 0.25 ? Biomes["badlands"] : Biomes["desert"];
        return humid < -0.1 ? Biomes["savanna"] : Biomes["plains"];
    }

    private static BiomeInfo _NetherBiome(long seed, int x, int z)
    {
        var a = _Fbm(seed, x, z, 420, 2, 701);
        var b = _Fbm(seed, x, z, 460, 2, 801);
        var c = _Fbm(seed, x, z, 520, 2, 901);
        var d = _Fbm(seed, x, z, 360, 2, 1001);
        if (d > 0.4) return Biomes["basalt_deltas"];
        if (c > 0.34) return Biomes["soul_sand_valley"];
        if (a > 0.3) return Biomes["crimson_forest"];
        if (b > 0.3) return Biomes["warped_forest"];
        return Biomes["nether_wastes"];
    }

    private static BiomeInfo _EndBiome(long seed, int x, int z)
    {
        var dist = Math.Sqrt((double)x * x + (double)z * z);
        var n = _Fbm(seed, x, z, 280, 3, 1101);
        var m = _Fbm(seed, x, z, 520, 2, 1201);
        if (dist < 130)
        {
            // 主岛：中心高地向边缘内陆过渡
            return m > 0.05 ? Biomes["end_highlands"] : Biomes["end_midlands"];
        }

        if (n > 0.28) return Biomes["end_highlands"];
        if (n > -0.08) return Biomes["end_midlands"];
        if (n > -0.3) return Biomes["small_end_islands"];
        return Biomes["end_barrens"];
    }

    #endregion
}
