using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PCL;

/// <summary>
///     options.txt 的读写助手：按行保留原有顺序与未知键，只改动指定项。
///     注意：文件必须以不带 BOM 的 UTF-8 写出，否则游戏可能读不到第一行。
/// </summary>
public static class ModOptions
{
    /// <summary>
    ///     按行读取 options.txt，返回键值表（保持原始顺序）。文件不存在时返回空表。
    /// </summary>
    public static List<KeyValuePair<string, string>> ReadLines(string path)
    {
        var result = new List<KeyValuePair<string, string>>();
        if (!File.Exists(path)) return result;

        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            var index = line.IndexOf(':');
            if (index <= 0)
            {
                result.Add(new KeyValuePair<string, string>(line, ""));
                continue;
            }

            result.Add(new KeyValuePair<string, string>(line[..index], line[(index + 1)..]));
        }

        return result;
    }

    /// <summary>
    ///     读取单个键的值；不存在时返回 <paramref name="fallback" />。
    /// </summary>
    public static string Get(IReadOnlyList<KeyValuePair<string, string>> lines, string key, string fallback = "")
    {
        foreach (var pair in lines)
            if (string.Equals(pair.Key, key, StringComparison.Ordinal))
                return pair.Value;
        return fallback;
    }

    /// <summary>
    ///     设置键值：已存在则原地替换（保持位置），不存在则追加到末尾。
    /// </summary>
    public static void Set(List<KeyValuePair<string, string>> lines, string key, string value)
    {
        for (var i = 0; i < lines.Count; i++)
            if (string.Equals(lines[i].Key, key, StringComparison.Ordinal))
            {
                lines[i] = new KeyValuePair<string, string>(key, value);
                return;
            }

        lines.Add(new KeyValuePair<string, string>(key, value));
    }

    /// <summary>
    ///     删除某个键（用于「恢复默认」）。
    /// </summary>
    public static bool Remove(List<KeyValuePair<string, string>> lines, string key)
    {
        var removed = false;
        for (var i = lines.Count - 1; i >= 0; i--)
            if (string.Equals(lines[i].Key, key, StringComparison.Ordinal))
            {
                lines.RemoveAt(i);
                removed = true;
            }

        return removed;
    }

    /// <summary>
    ///     写出 options.txt。无值的行原样保留，且不带 BOM。
    /// </summary>
    public static void Save(string path, IReadOnlyList<KeyValuePair<string, string>> lines)
    {
        var builder = new StringBuilder();
        foreach (var pair in lines)
        {
            if (pair.Key.Length == 0) continue;
            builder.Append(pair.Key);
            if (pair.Value.Length > 0 || pair.Key.Contains(':')) builder.Append(':').Append(pair.Value);
            builder.Append('\n');
        }

        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
    }
}
