using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace PCL;

/// <summary>
///     存档区域文件（.mca）只读解析，为存档预览生成各维度的地表高度图。
/// </summary>
public sealed class SavePreviewMap
{
    public string WorldName { get; set; } = "";
    public string VersionName { get; set; } = "";
    public string DimensionName { get; set; } = "";
    public long Seed { get; set; }
    public int SpawnX { get; set; }
    public int SpawnZ { get; set; }

    public int OriginX { get; set; }
    public int OriginZ { get; set; }
    public int Step { get; set; } = 2;
    public int Cols { get; set; }
    public int Rows { get; set; }
    /// <summary>每列最高非空气方块的世界 Y 坐标；int.MinValue 表示该列没有数据。</summary>
    public int[,] TopY { get; set; } = new int[0, 0];
    /// <summary>每列最高方块在 Names 中的下标。</summary>
    public int[,] TopBlock { get; set; } = new int[0, 0];
    public List<string> Names { get; } = [];
    public int MinY { get; set; }
    public int MaxY { get; set; }
    public int CenterX { get; set; }
    public int CenterZ { get; set; }
    public int LoadedChunks { get; set; }
    public Dictionary<string, int> TopCounts { get; } = new(StringComparer.Ordinal);
    public int ValidColumns { get; set; }

    public bool HasColumn(int col, int row) =>
        col >= 0 && row >= 0 && col < Cols && row < Rows && TopY[row, col] != int.MinValue;

    public static List<(string Name, string Path)> ListWorlds(string indiePath)
    {
        var result = new List<(string, string)>();
        var folder = System.IO.Path.Combine(indiePath, "saves");
        if (!Directory.Exists(folder)) return result;
        foreach (var dir in Directory.GetDirectories(folder).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            if (File.Exists(System.IO.Path.Combine(dir, "level.dat")))
                result.Add((System.IO.Path.GetFileName(dir), dir));
        return result;
    }

    private static bool _IsAir(string name)
    {
        var n = name.StartsWith("minecraft:", StringComparison.OrdinalIgnoreCase) ? name[10..] : name;
        var bracket = n.IndexOf('[');
        if (bracket >= 0) n = n[..bracket];
        return n is "air" or "cave_air" or "void_air" or "structure_void";
    }

    private static int _ReadBigEndianInt(byte[] data, int offset) =>
        (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];

    private static int _ToInt(object? value) => value switch
    {
        // 区块 section 的 Y 是 TAG_Byte（有符号）：1.18+ 的负层（Y=-4..-1）存为 252..255，必须按 sbyte 解释，
        // 否则会被排到最顶层，地表高度变成 4000 多并全部显示深板岩
        byte b => unchecked((sbyte)b),
        sbyte sb => sb,
        short s => s,
        int i => i,
        long l => (int)l,
        _ => 0
    };

    private static byte[]? _ReadChunkPayload(string regionPath, int chunkX, int chunkZ)
    {
        var data = File.ReadAllBytes(regionPath);
        if (data.Length < 8192) return null;
        var index = (chunkX & 31) + (chunkZ & 31) * 32;
        var pos = index * 4;
        var offset = (data[pos] << 16) | (data[pos + 1] << 8) | data[pos + 2];
        var sectors = data[pos + 3];
        if (offset == 0 || sectors == 0) return null;
        var start = offset * 4096;
        if (start + 5 > data.Length) return null;
        var length = _ReadBigEndianInt(data, start);
        if (length < 1 || start + 4 + length > data.Length) return null;
        var compression = data[start + 4];
        var payloadLength = length - 1;
        if (payloadLength <= 0 || payloadLength > 64 * 1024 * 1024) return null;
        var payload = new byte[payloadLength];
        Buffer.BlockCopy(data, start + 5, payload, 0, payloadLength);
        try
        {
            using var input = new MemoryStream(payload);
            using var output = new MemoryStream();
            if (compression == 1)
            {
                using var gzip = new GZipStream(input, CompressionMode.Decompress);
                gzip.CopyTo(output);
                return output.ToArray();
            }

            if (compression == 2)
            {
                using var zlib = new ZLibStream(input, CompressionMode.Decompress);
                zlib.CopyTo(output);
                return output.ToArray();
            }

            return compression == 3 ? payload : null;
        }
        catch
        {
            return null; // 损坏区块直接跳过，不影响其他区块预览
        }
    }

    private sealed class ChunkSection
    {
        public int Y;
        public List<string> Palette = [];
        public long[]? Data;
        public int[]? Decoded;
    }

    private static int[] _DecodeSection(ChunkSection section, int dataVersion)
    {
        if (section.Decoded is not null) return section.Decoded;
        var output = new int[4096];
        var paletteCount = section.Palette.Count;
        if (paletteCount == 0 || section.Data is null || section.Data.Length == 0 || paletteCount == 1)
        {
            section.Decoded = output;
            return output;
        }

        var bits = Math.Max(4, (int)Math.Ceiling(Math.Log2(paletteCount)));
        var mask = (1UL << bits) - 1;
        var data = section.Data;
        if (dataVersion >= 2529)
        {
            // 1.16+：每个 long 内按固定宽度紧凑排列，不跨 long
            var perLong = 64 / bits;
            for (var i = 0; i < 4096; i++)
            {
                var word = i / perLong;
                if (word >= data.Length) break;
                var shift = (i % perLong) * bits;
                output[i] = (int)(((ulong)data[word] >> shift) & mask);
            }
        }
        else
        {
            // 1.15 及更早：连续位流，可跨 long
            for (var i = 0; i < 4096; i++)
            {
                var bitIndex = (long)i * bits;
                var word = (int)(bitIndex >> 6);
                var shift = (int)(bitIndex & 63);
                if (word >= data.Length) break;
                ulong value = (ulong)data[word] >> shift;
                if (shift + bits > 64 && word + 1 < data.Length) value |= (ulong)data[word + 1] << (64 - shift);
                output[i] = (int)(value & mask);
            }
        }

        section.Decoded = output;
        return output;
    }

    private static List<ChunkSection> _ReadSections(Dictionary<string, object?> root, int dataVersion)
    {
        var sections = new List<ChunkSection>();
        var level = root.GetCompound("Level");
        var list = (root.GetValueOrDefault("sections") ?? level?.GetValueOrDefault("Sections")) as List<object?>;
        if (list is null) return sections;
        foreach (var item in list)
        {
            if (item is not Dictionary<string, object?> sec) continue;
            var paletteList = (sec.GetCompound("block_states")?.GetValueOrDefault("palette") ?? sec.GetValueOrDefault("Palette")) as List<object?>;
            if (paletteList is null || paletteList.Count == 0) continue;
            var section = new ChunkSection { Y = _ToInt(sec.GetValueOrDefault("Y")) };
            foreach (var p in paletteList)
            {
                var name = (p as Dictionary<string, object?>)?.GetString("Name") ?? "minecraft:air";
                section.Palette.Add(name);
            }

            section.Data = (sec.GetCompound("block_states")?.GetValueOrDefault("data") ?? sec.GetValueOrDefault("BlockStates")) as long[];
            sections.Add(section);
        }

        return sections.OrderByDescending(s => s.Y).ToList();
    }

    /// <summary>
    ///     加载存档在指定维度的地表预览数据。
    /// </summary>
    public static SavePreviewMap Load(string worldPath, SeedDimension dim, int chunkRadius = 6)
    {
        var levelPath = System.IO.Path.Combine(worldPath, "level.dat");
        if (!File.Exists(levelPath)) throw new FileNotFoundException("存档缺少 level.dat");
        var root = ModNbt.ReadFile(levelPath) ?? throw new InvalidDataException("level.dat 不是有效的 NBT 文件");
        var data = root.GetCompound("Data") ?? throw new InvalidDataException("level.dat 缺少 Data 标签");

        var map = new SavePreviewMap
        {
            WorldName = System.IO.Path.GetFileName(worldPath.TrimEnd('\\', '/')),
            VersionName = data.GetCompound("Version")?.GetString("Name") ?? "未知版本",
            Seed = data.GetLong("Seed"),
            SpawnX = data.GetInt("SpawnX"),
            SpawnZ = data.GetInt("SpawnZ"),
            DimensionName = dim switch
            {
                SeedDimension.Nether => "下界",
                SeedDimension.End => "末地",
                _ => "主世界"
            }
        };

        var regionFolder = dim switch
        {
            SeedDimension.Nether => System.IO.Path.Combine(worldPath, "DIM-1", "region"),
            SeedDimension.End => System.IO.Path.Combine(worldPath, "DIM1", "region"),
            _ => System.IO.Path.Combine(worldPath, "region")
        };
        if (!Directory.Exists(regionFolder))
            throw new DirectoryNotFoundException($"该存档还没有生成「{map.DimensionName}」维度（缺少 {regionFolder}）");

        var centerChunkX = map.SpawnX >> 4;
        var centerChunkZ = map.SpawnZ >> 4;
        map.CenterX = map.SpawnX;
        map.CenterZ = map.SpawnZ;
        map.Step = 2;
        var chunksPerSide = chunkRadius * 2;
        map.OriginX = (centerChunkX - chunkRadius) * 16;
        map.OriginZ = (centerChunkZ - chunkRadius) * 16;
        map.Cols = chunksPerSide * 16 / map.Step;
        map.Rows = map.Cols;
        map.TopY = new int[map.Rows, map.Cols];
        map.TopBlock = new int[map.Rows, map.Cols];
        for (var r = 0; r < map.Rows; r++)
        for (var c = 0; c < map.Cols; c++)
        {
            map.TopY[r, c] = int.MinValue;
            map.TopBlock[r, c] = -1;
        }

        var nameToId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int Intern(string name)
        {
            if (nameToId.TryGetValue(name, out var id)) return id;
            id = map.Names.Count;
            map.Names.Add(name);
            nameToId[name] = id;
            return id;
        }

        var regionCache = new Dictionary<string, byte[]?>(StringComparer.OrdinalIgnoreCase);
        var minY = int.MaxValue;
        var maxY = int.MinValue;
        var loadedChunks = 0;
        var anyData = false;

        for (var chunkX = centerChunkX - chunkRadius; chunkX < centerChunkX + chunkRadius; chunkX++)
        for (var chunkZ = centerChunkZ - chunkRadius; chunkZ < centerChunkZ + chunkRadius; chunkZ++)
        {
            var regionX = chunkX >> 5;
            var regionZ = chunkZ >> 5;
            var regionName = $"r.{regionX}.{regionZ}.mca";
            var regionPath = System.IO.Path.Combine(regionFolder, regionName);
            if (!regionCache.TryGetValue(regionName, out var regionData))
            {
                regionData = null;
                if (File.Exists(regionPath)) regionData = File.ReadAllBytes(regionPath);
                regionCache[regionName] = regionData;
            }

            if (regionData is null) continue;
            try
            {
                var index = (chunkX & 31) + (chunkZ & 31) * 32;
                var pos = index * 4;
                var offset = (regionData[pos] << 16) | (regionData[pos + 1] << 8) | regionData[pos + 2];
                var sectors = regionData[pos + 3];
                if (offset == 0 || sectors == 0) continue;
                var start = offset * 4096;
                if (start + 5 > regionData.Length) continue;
                var length = _ReadBigEndianInt(regionData, start);
                if (length < 1 || start + 4 + length > regionData.Length) continue;
                var compression = regionData[start + 4];
                var payloadLength = length - 1;
                if (payloadLength <= 0 || payloadLength > 64 * 1024 * 1024) continue;
                var payload = new byte[payloadLength];
                Buffer.BlockCopy(regionData, start + 5, payload, 0, payloadLength);

                Dictionary<string, object?>? chunk;
                using (var input = new MemoryStream(payload))
                {
                    if (compression == 1)
                    {
                        using var gzip = new GZipStream(input, CompressionMode.Decompress);
                        chunk = ModNbt.Read(gzip);
                    }
                    else if (compression == 2)
                    {
                        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
                        chunk = ModNbt.Read(zlib);
                    }
                    else if (compression == 3)
                    {
                        input.Position = 0;
                        chunk = ModNbt.Read(input);
                    }
                    else
                    {
                        chunk = null;
                    }
                }

                if (chunk is null) continue;
                var dataVersion = chunk.GetInt("DataVersion", 3000);
                var sections = _ReadSections(chunk, dataVersion);
                if (sections.Count == 0) continue;

                // 单区块 16×16 列：自顶向下找第一个非空气方块
                var colY = new int[256];
                var colBlock = new int[256];
                Array.Fill(colY, int.MinValue);
                Array.Fill(colBlock, -1);
                var remaining = 256;
                foreach (var section in sections)
                {
                    if (remaining == 0) break;
                    // 下界跳过顶部基岩层（Y≥112），否则预览只能看到基岩天花板
                    if (dim == SeedDimension.Nether && section.Y >= 7) continue;
                    if (section.Palette.Count == 0) continue;
                    var ids = new int[section.Palette.Count];
                    for (var i = 0; i < section.Palette.Count; i++) ids[i] = _IsAir(section.Palette[i]) ? -1 : Intern(section.Palette[i]);
                    var decoded = _DecodeSection(section, dataVersion);
                    var baseY = section.Y * 16;
                    for (var ly = 15; ly >= 0; ly--)
                    for (var lz = 0; lz < 16; lz++)
                    for (var lx = 0; lx < 16; lx++)
                    {
                        var column = (lz << 4) | lx;
                        if (colY[column] != int.MinValue) continue;
                        var paletteIndex = decoded[(ly << 8) | (lz << 4) | lx];
                        if (paletteIndex < 0 || paletteIndex >= ids.Length) continue;
                        var id = ids[paletteIndex];
                        if (id < 0) continue;
                        colY[column] = baseY + ly;
                        colBlock[column] = id;
                        remaining--;
                    }
                }

                var chunkLoaded = false;
                for (var lz = 0; lz < 16; lz += map.Step)
                for (var lx = 0; lx < 16; lx += map.Step)
                {
                    var column = (lz << 4) | lx;
                    if (colY[column] == int.MinValue) continue;
                    var gx = (chunkX * 16 + lx - map.OriginX) / map.Step;
                    var gz = (chunkZ * 16 + lz - map.OriginZ) / map.Step;
                    if (gx < 0 || gz < 0 || gx >= map.Cols || gz >= map.Rows) continue;
                    map.TopY[gz, gx] = colY[column];
                    map.TopBlock[gz, gx] = colBlock[column];
                    minY = Math.Min(minY, colY[column]);
                    maxY = Math.Max(maxY, colY[column]);
                    anyData = true;
                    chunkLoaded = true;
                }

                if (chunkLoaded) loadedChunks++;
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, $"[SavePreview] 解析区块 {chunkX},{chunkZ} 失败", ModBase.LogLevel.Debug);
            }
        }

        if (!anyData) throw new InvalidDataException($"「{map.DimensionName}」附近没有可读取的已生成区块");

        map.LoadedChunks = loadedChunks;
        map.MinY = minY == int.MaxValue ? 0 : minY;
        map.MaxY = maxY == int.MinValue ? 0 : maxY;

        var counts = new Dictionary<int, int>();
        for (var r = 0; r < map.Rows; r++)
        for (var c = 0; c < map.Cols; c++)
        {
            if (map.TopY[r, c] == int.MinValue) continue;
            map.ValidColumns++;
            var id = map.TopBlock[r, c];
            counts[id] = counts.GetValueOrDefault(id) + 1;
        }

        foreach (var (id, count) in counts.OrderByDescending(kv => kv.Value))
        {
            var name = id >= 0 && id < map.Names.Count ? map.Names[id] : "unknown";
            var shortName = name.StartsWith("minecraft:", StringComparison.OrdinalIgnoreCase) ? name[10..] : name;
            map.TopCounts[shortName] = count;
        }

        return map;
    }
}
