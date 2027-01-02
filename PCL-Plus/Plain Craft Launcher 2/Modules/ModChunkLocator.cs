using System;

namespace PCL;

/// <summary>坐标定位结果：区块、区块内坐标、区域文件与主世界 / 下界对应坐标。</summary>
public readonly record struct ChunkLocationResult(
    int X, int Z, int ChunkX, int ChunkZ,
    int LocalX, int LocalZ,
    int RegionX, int RegionZ, string RegionFile,
    int RegionOffsetX, int RegionOffsetZ,
    int MinBlockX, int MaxBlockX, int MinBlockZ, int MaxBlockZ,
    double CenterX, double CenterZ,
    int NetherX, int NetherZ,
    int OverworldX, int OverworldZ);

/// <summary>
///     Minecraft 坐标与区块定位（纯 BCL，可离线测试）：
///     区块按 16×16、区域文件按 32×32 区块计算，负数坐标按向下取整处理。
/// </summary>
public static class ModChunkLocator
{
    private const int ChunkSize = 16;
    private const int RegionChunks = 32;

    private static int FloorDiv(int value, int divisor) => (int)Math.Floor(value / (double)divisor);

    private static int FloorMod(int value, int divisor)
    {
        var mod = value % divisor;
        return mod < 0 ? mod + divisor : mod;
    }

    public static int ChunkX(int blockX) => FloorDiv(blockX, ChunkSize);
    public static int ChunkZ(int blockZ) => FloorDiv(blockZ, ChunkSize);
    public static int LocalX(int blockX) => FloorMod(blockX, ChunkSize);
    public static int LocalZ(int blockZ) => FloorMod(blockZ, ChunkSize);
    public static int RegionX(int chunkX) => FloorDiv(chunkX, RegionChunks);
    public static int RegionZ(int chunkZ) => FloorDiv(chunkZ, RegionChunks);
    public static int RegionOffsetX(int chunkX) => FloorMod(chunkX, RegionChunks);
    public static int RegionOffsetZ(int chunkZ) => FloorMod(chunkZ, RegionChunks);

    public static string RegionFile(int chunkX, int chunkZ) => $"r.{RegionX(chunkX)}.{RegionZ(chunkZ)}.mca";

    /// <summary>主世界坐标换算为下界对应坐标（按 1:8 缩放并向下取整）。</summary>
    public static int NetherFromOverworld(int overworldCoord) => (int)Math.Floor(overworldCoord / 8.0);

    /// <summary>下界坐标换算为主世界对应坐标（按 1:8 放大）。</summary>
    public static int OverworldFromNether(int netherCoord) => netherCoord * 8;

    public static double Distance2D(double x1, double z1, double x2, double z2)
    {
        var dx = x2 - x1;
        var dz = z2 - z1;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    public static double Distance3D(double x1, double y1, double z1, double x2, double y2, double z2)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var dz = z2 - z1;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    public static ChunkLocationResult Locate(int x, int z)
    {
        var cx = ChunkX(x);
        var cz = ChunkZ(z);
        var rx = RegionX(cx);
        var rz = RegionZ(cz);
        return new ChunkLocationResult(
            x, z, cx, cz,
            LocalX(x), LocalZ(z),
            rx, rz, RegionFile(cx, cz),
            RegionOffsetX(cx), RegionOffsetZ(cz),
            cx * ChunkSize, cx * ChunkSize + ChunkSize - 1,
            cz * ChunkSize, cz * ChunkSize + ChunkSize - 1,
            cx * ChunkSize + ChunkSize / 2.0, cz * ChunkSize + ChunkSize / 2.0,
            NetherFromOverworld(x), NetherFromOverworld(z),
            OverworldFromNether(x), OverworldFromNether(z));
    }

    public static string Format(int x, int y, int z)
    {
        var r = Locate(x, z);
        return
            $"坐标：X={r.X}，Y={y}，Z={r.Z}\n" +
            $"所在区块：({r.ChunkX}, {r.ChunkZ})，区块内坐标：({r.LocalX}, {r.LocalZ})\n" +
            $"区域文件：{r.RegionFile}（区域 ({r.RegionX}, {r.RegionZ})，区域内区块偏移 ({r.RegionOffsetX}, {r.RegionOffsetZ})）\n" +
            $"区块范围：X [{r.MinBlockX}, {r.MaxBlockX}]，Z [{r.MinBlockZ}, {r.MaxBlockZ}]；区块中心：({r.CenterX:0.#}, {r.CenterZ:0.#})\n" +
            $"主世界 ↔ 下界：当前按主世界 (X={r.X}, Z={r.Z}) 换算为下界 ({r.NetherX}, {r.NetherZ})；按下界 (X={r.X}, Z={r.Z}) 换算为主世界 ({r.OverworldX}, {r.OverworldZ})\n" +
            $"距原点：水平 {Distance2D(0, 0, r.X, r.Z):0.##} 格，三维 {Distance3D(0, 0, 0, r.X, y, r.Z):0.##} 格";
    }
}
