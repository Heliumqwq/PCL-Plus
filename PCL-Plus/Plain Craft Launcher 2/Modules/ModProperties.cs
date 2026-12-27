using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PCL;

/// <summary>
///     server.properties 的读写助手：以 '=' 分隔，保留注释与顺序，只改动指定键。
/// </summary>
public static class ModProperties
{
    /// <summary>
    ///     按行读取 properties 文件。注释行与空行以 Key 为原文、Value 为空的形式保留。
    /// </summary>
    public static List<KeyValuePair<string, string>> ReadLines(string path)
    {
        var result = new List<KeyValuePair<string, string>>();
        if (!File.Exists(path)) return result;

        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (line.Length == 0 || line.TrimStart().StartsWith('#') || line.TrimStart().StartsWith('!'))
            {
                result.Add(new KeyValuePair<string, string>(line, ""));
                continue;
            }

            var index = line.IndexOf('=');
            if (index <= 0)
            {
                result.Add(new KeyValuePair<string, string>(line, ""));
                continue;
            }

            result.Add(new KeyValuePair<string, string>(line[..index].Trim(), line[(index + 1)..]));
        }

        return result;
    }

    public static string Get(IReadOnlyList<KeyValuePair<string, string>> lines, string key, string fallback = "")
    {
        foreach (var pair in lines)
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                return pair.Value;
        return fallback;
    }

    /// <summary>
    ///     设置键值：已存在则原地替换，不存在则追加到末尾。
    /// </summary>
    public static void Set(List<KeyValuePair<string, string>> lines, string key, string value)
    {
        for (var i = 0; i < lines.Count; i++)
            if (string.Equals(lines[i].Key, key, StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = new KeyValuePair<string, string>(key, value);
                return;
            }

        lines.Add(new KeyValuePair<string, string>(key, value));
    }

    /// <summary>
    ///     写出 properties 文件（注释行原样保留，无 BOM）。
    /// </summary>
    public static void Save(string path, IReadOnlyList<KeyValuePair<string, string>> lines)
    {
        var builder = new StringBuilder();
        foreach (var pair in lines)
        {
            // 注释/空行原样写回；键值对一律写成 key=value（空值即 key=）
            var isComment = pair.Key.Length == 0 ||
                            pair.Key.TrimStart().StartsWith('#') ||
                            pair.Key.TrimStart().StartsWith('!');
            if (isComment) builder.Append(pair.Key);
            else builder.Append(pair.Key).Append('=').Append(pair.Value);
            builder.Append('\n');
        }

        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
    }
}
