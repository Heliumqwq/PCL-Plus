using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace PCL;

/// <summary>
///     极简 NBT 读取器，用于解析 servers.dat 与 level.dat 等未压缩或 gzip 压缩的 NBT 文件。
/// </summary>
public static class ModNbt
{
    /// <summary>
    ///     读取 NBT 文件的根复合标签。自动识别 gzip 压缩。
    /// </summary>
    public static Dictionary<string, object?>? ReadFile(string path)
    {
        using var raw = File.OpenRead(path);
        return IsGzip(raw) ? ReadGzip(path) : Read(raw);
    }

    /// <summary>
    ///     读取 gzip 压缩的 NBT 文件。
    /// </summary>
    public static Dictionary<string, object?>? ReadGzip(string path)
    {
        using var file = File.OpenRead(path);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        return Read(gzip);
    }

    private static bool IsGzip(Stream stream)
    {
        if (!stream.CanSeek || !stream.CanRead) return false;
        var position = stream.Position;
        var header = new byte[2];
        var read = stream.Read(header, 0, 2);
        stream.Position = position;
        return read == 2 && header[0] == 0x1F && header[1] == 0x8B;
    }

    /// <summary>
    ///     从流中读取根复合标签。
    /// </summary>
    public static Dictionary<string, object?>? Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, true);
        // 不能用 Position/Length 判空：GZipStream 等非可寻址流会抛 NotSupportedException
        byte type;
        try
        {
            type = reader.ReadByte();
        }
        catch (EndOfStreamException)
        {
            return null;
        }

        if (type != 10) return null;
        ReadString(reader); // 根标签名
        return ReadCompound(reader);
    }

    private static string ReadString(BinaryReader reader)
    {
        var length = ReadUInt16(reader);
        return Encoding.UTF8.GetString(reader.ReadBytes(length));
    }

    private static object? ReadPayload(BinaryReader reader, byte type) => type switch
    {
        1 => reader.ReadByte(),
        2 => ReadInt16(reader),
        3 => ReadInt32(reader),
        4 => ReadInt64(reader),
        5 => ReadSingleBig(reader),
        6 => ReadDoubleBig(reader),
        7 => reader.ReadBytes(ReadInt32(reader)),
        8 => ReadString(reader),
        9 => ReadList(reader),
        10 => ReadCompound(reader),
        11 => ReadIntArray(reader),
        12 => ReadLongArray(reader),
        _ => null
    };

    private static List<object?> ReadList(BinaryReader reader)
    {
        var itemType = reader.ReadByte();
        var count = ReadInt32(reader);
        // 防御损坏文件：负数或异常巨大的长度直接判为非法
        if (count < 0 || count > 1_000_000) throw new InvalidDataException("NBT 列表长度异常");
        var list = new List<object?>(Math.Min(count, 65536));
        for (var i = 0; i < count; i++) list.Add(ReadPayload(reader, itemType));
        return list;
    }

    private static Dictionary<string, object?> ReadCompound(BinaryReader reader)
    {
        var compound = new Dictionary<string, object?>(StringComparer.Ordinal);
        while (true)
        {
            var type = reader.ReadByte();
            if (type == 0) break;
            var name = ReadString(reader);
            compound[name] = ReadPayload(reader, type);
        }

        return compound;
    }

    private static int[] ReadIntArray(BinaryReader reader)
    {
        var length = ReadInt32(reader);
        var array = new int[Math.Max(0, Math.Min(length, 1 << 20))];
        for (var i = 0; i < array.Length; i++) array[i] = ReadInt32(reader);
        return array;
    }

    private static long[] ReadLongArray(BinaryReader reader)
    {
        var length = ReadInt32(reader);
        var array = new long[Math.Max(0, Math.Min(length, 1 << 20))];
        for (var i = 0; i < array.Length; i++) array[i] = ReadInt64(reader);
        return array;
    }

    private static ushort ReadUInt16(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(2);
        if (bytes.Length < 2) return 0;
        return (ushort)((bytes[0] << 8) | bytes[1]);
    }

    private static short ReadInt16(BinaryReader reader) => (short)ReadUInt16(reader);

    private static float ReadSingleBig(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(4);
        if (bytes.Length < 4) return 0f;
        return System.Buffers.Binary.BinaryPrimitives.ReadSingleBigEndian(bytes);
    }

    private static double ReadDoubleBig(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(8);
        if (bytes.Length < 8) return 0d;
        return System.Buffers.Binary.BinaryPrimitives.ReadDoubleBigEndian(bytes);
    }

    private static int ReadInt32(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(4);
        if (bytes.Length < 4) return 0;
        return (bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3];
    }

    private static long ReadInt64(BinaryReader reader)
    {
        var high = (long)ReadInt32(reader);
        var low = (uint)ReadInt32(reader);
        return (high << 32) | low;
    }

    #region 取值助手

    public static Dictionary<string, object?>? GetCompound(this Dictionary<string, object?>? node, string key) =>
        node?.GetValueOrDefault(key) as Dictionary<string, object?>;

    public static string? GetString(this Dictionary<string, object?>? node, string key) =>
        node?.GetValueOrDefault(key) as string;

    public static long GetLong(this Dictionary<string, object?>? node, string key, long fallback = 0) =>
        node?.GetValueOrDefault(key) is long value ? value : fallback;

    public static int GetInt(this Dictionary<string, object?>? node, string key, int fallback = 0) =>
        node?.GetValueOrDefault(key) is int value ? value : fallback;

    public static byte GetByte(this Dictionary<string, object?>? node, string key, byte fallback = 0) =>
        node?.GetValueOrDefault(key) is byte value ? value : fallback;

    #endregion
}
