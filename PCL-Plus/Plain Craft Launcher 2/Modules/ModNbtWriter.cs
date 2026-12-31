using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace PCL;

/// <summary>
///     NBT 写回器：把 ModNbt 读取出的对象树重新序列化为大端 NBT，可选 gzip 压缩。
///     用于开发者编辑 level.dat、playerdata、servers.dat 等文件（保存前由调用方做好备份）。
/// </summary>
public static class ModNbtWriter
{
    public static bool IsGzipFile(string path)
    {
        using var stream = File.OpenRead(path);
        var header = new byte[2];
        var read = stream.Read(header, 0, 2);
        return read == 2 && header[0] == 0x1F && header[1] == 0x8B;
    }

    /// <summary>把根复合标签写入文件。</summary>
    public static void WriteFile(string path, Dictionary<string, object?> root, bool gzip)
    {
        var temp = path + ".pcltmp";
        try
        {
            using (var file = File.Create(temp))
            {
                if (gzip)
                {
                    using var gz = new GZipStream(file, CompressionLevel.Optimal, leaveOpen: true);
                    WriteCompoundRoot(gz, root);
                }
                else
                {
                    WriteCompoundRoot(file, root);
                }
            }

            // 原子替换：先写临时文件，成功后再覆盖目标
            if (File.Exists(path)) File.Replace(temp, path, null, true);
            else File.Move(temp, path);
        }
        catch
        {
            // 写入或替换失败时清理临时文件，避免在原文件旁留下残留
            try
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            catch
            {
                // 忽略清理失败
            }

            throw;
        }
    }

    public static byte[] ToBytes(Dictionary<string, object?> root, bool gzip)
    {
        using var ms = new MemoryStream();
        if (gzip)
        {
            using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                WriteCompoundRoot(gz, root);
        }
        else
        {
            WriteCompoundRoot(ms, root);
        }

        return ms.ToArray();
    }

    public static Dictionary<string, object?>? RoundTrip(Dictionary<string, object?> root)
    {
        var bytes = ToBytes(root, false);
        using var ms = new MemoryStream(bytes);
        return ModNbt.Read(ms);
    }

    private static void WriteCompoundRoot(Stream stream, Dictionary<string, object?> root)
    {
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write((byte)10); // TAG_Compound
        WriteString(writer, "");
        WriteCompoundPayload(writer, root);
    }

    private static void WriteString(BinaryWriter writer, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value ?? "");
        if (bytes.Length > ushort.MaxValue) throw new InvalidDataException("NBT 字符串超过 65535 字节");
        writer.Write((byte)(bytes.Length >> 8));
        writer.Write((byte)(bytes.Length & 0xFF));
        writer.Write(bytes);
    }

    private static void WriteIntBig(BinaryWriter writer, int value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(buffer, value);
        writer.Write(buffer);
    }

    private static void WriteLongBig(BinaryWriter writer, long value)
    {
        Span<byte> buffer = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(buffer, value);
        writer.Write(buffer);
    }

    private static void WriteShortBig(BinaryWriter writer, short value)
    {
        writer.Write((byte)((value >> 8) & 0xFF));
        writer.Write((byte)(value & 0xFF));
    }

    private static void WriteFloatBig(BinaryWriter writer, float value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteSingleBigEndian(buffer, value);
        writer.Write(buffer);
    }

    private static void WriteDoubleBig(BinaryWriter writer, double value)
    {
        Span<byte> buffer = stackalloc byte[8];
        BinaryPrimitives.WriteDoubleBigEndian(buffer, value);
        writer.Write(buffer);
    }

    private static byte _TagType(object? value) => value switch
    {
        byte => 1,
        short => 2,
        int => 3,
        long => 4,
        float => 5,
        double => 6,
        byte[] => 7,
        string => 8,
        List<object?> => 9,
        Dictionary<string, object?> => 10,
        int[] => 11,
        long[] => 12,
        null => 0,
        _ => throw new InvalidDataException("无法写入的 NBT 值类型：" + value.GetType().Name)
    };

    private static void WriteCompoundPayload(BinaryWriter writer, Dictionary<string, object?> compound)
    {
        foreach (var (key, value) in compound)
        {
            if (value is null) continue;
            var type = _TagType(value);
            writer.Write(type);
            WriteString(writer, key);
            WritePayload(writer, value, type);
        }

        writer.Write((byte)0); // TAG_End
    }

    private static void WriteListPayload(BinaryWriter writer, List<object?> list)
    {
        var elementType = (byte)0;
        foreach (var item in list)
            if (item is not null)
            {
                elementType = _TagType(item);
                break;
            }

        writer.Write(elementType);
        WriteIntBig(writer, list.Count);
        if (elementType == 0) return;
        foreach (var item in list)
        {
            if (item is null)
            {
                // 空元素按默认值写入，避免类型不匹配
                switch (elementType)
                {
                    case 1: writer.Write((byte)0); break;
                    case 2: WriteShortBig(writer, 0); break;
                    case 3: WriteIntBig(writer, 0); break;
                    case 4: WriteLongBig(writer, 0); break;
                    case 5: WriteFloatBig(writer, 0); break;
                    case 6: WriteDoubleBig(writer, 0); break;
                    case 8: WriteString(writer, ""); break;
                    case 9:
                        writer.Write((byte)0);
                        WriteIntBig(writer, 0);
                        break;
                    case 10: writer.Write((byte)0); break;
                    default: throw new InvalidDataException("NBT 列表包含空元素，无法写入");
                }

                continue;
            }

            var actual = _TagType(item);
            if (actual != elementType)
            {
                // 混合类型列表不是标准 NBT，尽量转换为第一个元素的类型
                if (elementType == 8) WriteString(writer, item.ToString() ?? "");
                else if (elementType == 3 && item is IConvertible c) WriteIntBig(writer, c.ToInt32(null));
                else if (elementType == 4 && item is IConvertible c2) WriteLongBig(writer, c2.ToInt64(null));
                else if (elementType == 5 && item is IConvertible c3) WriteFloatBig(writer, c3.ToSingle(null));
                else if (elementType == 6 && item is IConvertible c4) WriteDoubleBig(writer, c4.ToDouble(null));
                else if (elementType == 1 && item is IConvertible c5) writer.Write(c5.ToByte(null));
                else if (elementType == 10 && item is Dictionary<string, object?> dc) WriteCompoundPayload(writer, dc);
                else throw new InvalidDataException("NBT 列表元素类型不一致");
            }
            else
            {
                WritePayload(writer, item, elementType);
            }
        }
    }

    private static void WritePayload(BinaryWriter writer, object value, byte type)
    {
        switch (type)
        {
            case 1:
                writer.Write((byte)value);
                break;
            case 2:
                WriteShortBig(writer, (short)value);
                break;
            case 3:
                WriteIntBig(writer, (int)value);
                break;
            case 4:
                WriteLongBig(writer, (long)value);
                break;
            case 5:
                WriteFloatBig(writer, (float)value);
                break;
            case 6:
                WriteDoubleBig(writer, (double)value);
                break;
            case 7:
            {
                var bytes = (byte[])value;
                WriteIntBig(writer, bytes.Length);
                writer.Write(bytes);
                break;
            }
            case 8:
                WriteString(writer, (string)value);
                break;
            case 9:
                WriteListPayload(writer, (List<object?>)value);
                break;
            case 10:
                WriteCompoundPayload(writer, (Dictionary<string, object?>)value);
                break;
            case 11:
            {
                var ints = (int[])value;
                WriteIntBig(writer, ints.Length);
                foreach (var i in ints) WriteIntBig(writer, i);
                break;
            }
            case 12:
            {
                var longs = (long[])value;
                WriteIntBig(writer, longs.Length);
                foreach (var l in longs) WriteLongBig(writer, l);
                break;
            }
            default:
                throw new InvalidDataException("未知的 NBT 标签类型：" + type);
        }
    }
}
