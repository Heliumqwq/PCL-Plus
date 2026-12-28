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
    private const int MaxDepth = 256;
    private const int MaxByteArrayLength = 64 * 1024 * 1024;
    private const int MaxArrayLength = 4 * 1024 * 1024;
    private const int MaxCompoundEntries = 1_000_000;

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
        return ReadCompound(reader, 0);
    }

    private static string ReadString(BinaryReader reader)
    {
        var length = ReadUInt16(reader);
        var bytes = length == 0 ? [] : reader.ReadBytes(length);
        if (bytes.Length != length) throw new InvalidDataException("NBT 字符串数据不完整");
        return Encoding.UTF8.GetString(bytes);
    }

    private static object? ReadPayload(BinaryReader reader, byte type, int depth)
    {
        if (depth > MaxDepth) throw new InvalidDataException("NBT 嵌套深度过大");
        return type switch
        {
            1 => reader.ReadByte(),
            2 => ReadInt16(reader),
            3 => ReadInt32(reader),
            4 => ReadInt64(reader),
            5 => ReadSingleBig(reader),
            6 => ReadDoubleBig(reader),
            7 => ReadByteArray(reader),
            8 => ReadString(reader),
            9 => ReadList(reader, depth + 1),
            10 => ReadCompound(reader, depth + 1),
            11 => ReadIntArray(reader),
            12 => ReadLongArray(reader),
            _ => throw new InvalidDataException($"未知的 NBT 标签类型：{type}")
        };
    }

    private static byte[] ReadByteArray(BinaryReader reader)
    {
        var length = ReadInt32(reader);
        if (length < 0 || length > MaxByteArrayLength)
            throw new InvalidDataException($"NBT 字节数组长度异常：{length}");
        if (length == 0) return [];
        var bytes = reader.ReadBytes(length);
        if (bytes.Length != length) throw new InvalidDataException("NBT 字节数组数据不完整");
        return bytes;
    }

    private static List<object?> ReadList(BinaryReader reader, int depth)
    {
        var itemType = reader.ReadByte();
        var count = ReadInt32(reader);
        // 防御损坏文件：负数或异常巨大的长度直接判为非法
        if (count < 0 || count > 1_000_000) throw new InvalidDataException("NBT 列表长度异常");
        if (itemType > 12 || (itemType == 0 && count > 0))
            throw new InvalidDataException($"NBT 列表元素类型异常：{itemType}");
        if (depth > MaxDepth) throw new InvalidDataException("NBT 嵌套深度过大");
        var list = new List<object?>(Math.Min(count, 65536));
        for (var i = 0; i < count; i++) list.Add(ReadPayload(reader, itemType, depth));
        return list;
    }

    private static Dictionary<string, object?> ReadCompound(BinaryReader reader, int depth)
    {
        if (depth > MaxDepth) throw new InvalidDataException("NBT 嵌套深度过大");
        var compound = new Dictionary<string, object?>(StringComparer.Ordinal);
        while (true)
        {
            var type = reader.ReadByte();
            if (type == 0) break;
            if (type > 12) throw new InvalidDataException($"未知的 NBT 标签类型：{type}");
            if (compound.Count >= MaxCompoundEntries) throw new InvalidDataException("NBT 标签数量异常");
            var name = ReadString(reader);
            compound[name] = ReadPayload(reader, type, depth);
        }

        return compound;
    }

    private static int[] ReadIntArray(BinaryReader reader)
    {
        var length = ReadInt32(reader);
        if (length < 0 || length > MaxArrayLength)
            throw new InvalidDataException($"NBT 整型数组长度异常：{length}");
        var array = new int[length];
        for (var i = 0; i < length; i++) array[i] = ReadInt32(reader);
        return array;
    }

    private static long[] ReadLongArray(BinaryReader reader)
    {
        var length = ReadInt32(reader);
        if (length < 0 || length > MaxArrayLength)
            throw new InvalidDataException($"NBT 长整型数组长度异常：{length}");
        var array = new long[length];
        for (var i = 0; i < length; i++) array[i] = ReadInt64(reader);
        return array;
    }

    private static ushort ReadUInt16(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(2);
        if (bytes.Length < 2) throw new EndOfStreamException("NBT 数据不完整");
        return (ushort)((bytes[0] << 8) | bytes[1]);
    }

    private static short ReadInt16(BinaryReader reader) => (short)ReadUInt16(reader);

    private static float ReadSingleBig(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(4);
        if (bytes.Length < 4) throw new EndOfStreamException("NBT 数据不完整");
        return System.Buffers.Binary.BinaryPrimitives.ReadSingleBigEndian(bytes);
    }

    private static double ReadDoubleBig(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(8);
        if (bytes.Length < 8) throw new EndOfStreamException("NBT 数据不完整");
        return System.Buffers.Binary.BinaryPrimitives.ReadDoubleBigEndian(bytes);
    }

    private static int ReadInt32(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(4);
        if (bytes.Length < 4) throw new EndOfStreamException("NBT 数据不完整");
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
