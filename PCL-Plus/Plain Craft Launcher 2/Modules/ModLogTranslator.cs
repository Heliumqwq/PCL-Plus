using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PCL;

public sealed record LogExplanation(string Id, string Title, string Meaning, string Suggestion);

public sealed record LogExplanationHit(LogExplanation Explanation, int Count, string Example);

/// <summary>
///     游戏日志内置翻译器：不联网、不需要 API Key。
///     先按常见日志句式整句翻译，再用我的世界中文社区常用术语表逐词替换，技术标识符、路径与堆栈保持原样。
/// </summary>
public static class ModLogTranslator
{
    private static readonly RegexOptions Opt = RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private sealed record Rule(Regex Pattern, string Replacement);

    private static readonly Rule[] Rules = _BuildRules();

    private static Rule R(string pattern, string replacement) => new(new Regex(pattern, Opt), replacement);

    private static Rule[] _BuildRules()
    {
        return
        [
            R(@"^ModLauncher running: args (.*)$", "ModLauncher 正在启动，参数：$1"),
            R(@"^ModLauncher going over entropy.*$", "ModLauncher 正在初始化随机熵源……"),
            R(@"^Loading Minecraft ([\w.\-]+) with (Fabric|Quilt) Loader ([\w.\-+]+).*$", "正在加载 Minecraft $1（$2 加载器 $3）"),
            R(@"^Loading (\d+) mods?:?$", "正在加载 $1 个模组："),
            R(@"^Loading (\d+) mods: (.*)$", "正在加载 $1 个模组：$2"),
            R(@"^Loading Modpack:? (.*)$", "正在加载整合包：$1"),
            R(@"^Fabric Loader ([\w.\-+]+) successfully initialized.*$", "Fabric 加载器 $1 初始化成功"),
            R(@"^\[FabricLoader\] Loading (\d+) mods? (.*)$", "[FabricLoader] 正在加载 $1 个模组 $2"),
            R(@"^Forge mod loading, version ([\w.\-+]+), for MC ([\w.\-+]+).*$", "Forge 模组加载中，版本 $1，对应 Minecraft $2"),
            R(@"^NeoForge mod loading, version ([\w.\-+]+), for MC ([\w.\-+]+).*$", "NeoForge 模组加载中，版本 $1，对应 Minecraft $2"),
            R(@"^Setting user: (.*)$", "设置玩家：$1"),
            R(@"^Environment: (.*)$", "运行环境：$1"),
            R(@"^LWJGL version: (.*)$", "LWJGL 版本：$1"),
            R(@"^Backend library: (.*)$", "后端库：$1"),
            R(@"^OpenAL initialized!?$", "OpenAL 音频已初始化"),
            R(@"^OpenAL initialized, (.*)$", "OpenAL 音频已初始化，$1"),
            R(@"^Sound engine started$", "音效引擎已启动"),
            R(@"^Starting up SoundSystem\.{0,3}$", "正在启动音效系统……"),
            R(@"^Created: (\d+)x(\d+)x(\d+) .*atlas.*$", "已创建贴图集：$1×$2×$3"),
            R(@"^Narrator library for (.*) successfully loaded$", "旁白库（$1）加载成功"),
            R(@"^Using narrator: (.*)$", "使用旁白：$1"),
            R(@"^Stopping!$", "正在停止游戏！"),
            R(@"^Stopping server$", "正在关闭服务器"),
            R(@"^Stopping worker threads took (.*)$", "正在停止工作线程，耗时 $1"),
            R(@"^Saving worlds$", "正在保存世界"),
            R(@"^Saving chunks for level '([^']*)'\s*(.*)$", "正在保存区块：世界“$1” $2"),
            R(@"^Saved the game$", "游戏已保存"),
            R(@"^Saving and pausing game\.{0,3}$", "正在保存并暂停游戏……"),
            R(@"^Loaded (\d+) advancements$", "已加载 $1 项进度"),
            R(@"^Loaded (\d+) recipes?$", "已加载 $1 个配方"),
            R(@"^Preparing spawn area: (\d+)%$", "正在准备出生点区域：$1%"),
            R(@"^Preparing start region for dimension (.*)$", "正在为维度 $1 准备初始区域"),
            R(@"^Time elapsed: (\d+) ms$", "耗时：$1 毫秒"),
            R(@"^Done \((\d+(?:\.\d+)?)s\)! For help, type ""(.*)""$", "启动完成（$1 秒）！输入 “$2” 查看帮助"),
            R(@"^Started server on (.*)$", "服务器已启动：$1"),
            R(@"^Connecting to (.*)$", "正在连接到 $1"),
            R(@"^Connected to (.*)$", "已连接到 $1"),
            R(@"^Disconnected from (.*)$", "已从 $1 断开连接"),
            R(@"^Can't keep up! (?:Is the server overloaded\? )?Running (\d+) ms or (\d+) ticks behind$", "游戏运行跟不上实时速度（可能是服务器或电脑负载过高）：已落后 $1 毫秒或 $2 个游戏刻"),
            R(@"^Crash report saved to (.*)$", "崩溃报告已保存到：$1"),
            R(@"^This crash report has been saved to: (.*)$", "崩溃报告已保存到：$1"),
            R(@"^Minecraft ran into a problem! Report saved to: (.*)$", "Minecraft 遇到问题并崩溃！崩溃报告已保存到：$1"),
            R(@"^Failed to load texture (.*)$", "加载贴图失败：$1"),
            R(@"^Unable to load texture (.*)$", "无法加载贴图：$1"),
            R(@"^Error loading texture (.*)$", "加载贴图出错：$1"),
            R(@"^Missing texture (.*)$", "缺少贴图：$1"),
            R(@"^Failed to load (.*)$", "加载 $1 失败"),
            R(@"^Unable to load (.*)$", "无法加载 $1"),
            R(@"^Failed to create (.*)$", "创建 $1 失败"),
            R(@"^Failed to initialize (.*)$", "初始化 $1 失败"),
            R(@"^Failed to read (.*)$", "读取 $1 失败"),
            R(@"^Failed to write (.*)$", "写入 $1 失败"),
            R(@"^Failed to load mod (.*)$", "加载模组失败：$1"),
            R(@"^Error loading mod (.*)$", "加载模组出错：$1"),
            R(@"^Missing or unsupported mandatory dependencies:?$", "缺少必需的前置模组，或前置版本不受支持："),
            R(@"^Incompatible mods found!?$", "发现不兼容的模组！"),
            R(@"^Duplicate mods found!?$", "发现重复安装的模组！"),
            R(@"^Mixin apply failed (.*)$", "Mixin 注入失败：$1"),
            R(@"^Mixin transformation of (.*) failed$", "对 $1 的 Mixin 转换失败"),
            R(@"^Error loading class (.*)$", "加载类出错：$1"),
            R(@"^Could not execute entrypoint stage '([^']*)' due to errors, provided by '([^']*)'!?$", "无法执行入口阶段“$1”（由 $2 提供），原因如下："),
            R(@"^Failed to create mod instance\. ModID: (.*), class (.*)$", "创建模组实例失败。ModID：$1，类：$2"),
            R(@"^The game crashed whilst (.*)$", "游戏崩溃，原因：$1"),
            R(@"^Exception in thread ""(.*)"" (.*)$", "线程“$1”发生异常：$2"),
            R(@"^\.{3} (\d+) more$", "……还有 $1 项（省略）"),
            R(@"^Suppressing duplicate .*$", "已抑制重复日志"),
            R(@"^Started (.*) in (.*)$", "已启动 $1，耗时 $2"),
            R(@"^Loaded (.*) in (.*)$", "已加载 $1，耗时 $2"),
            R(@"^GLFW error (\d+): (.*)$", "GLFW 窗口/输入库错误 $1：$2"),
            R(@"^\[LWJGL\] (.*)$", "[LWJGL] $1"),
            R(@"^Setting (.*) to (.*)$", "正在把 $1 设置为 $2")
        ];
    }

    private static readonly Dictionary<string, string> ExceptionNames = new(StringComparer.Ordinal)
    {
        ["NullPointerException"] = "空指针异常",
        ["OutOfMemoryError"] = "内存溢出错误",
        ["NoClassDefFoundError"] = "找不到类定义错误",
        ["ClassNotFoundException"] = "找不到类异常",
        ["IllegalStateException"] = "非法状态异常",
        ["IllegalArgumentException"] = "非法参数异常",
        ["IllegalAccessException"] = "非法访问异常",
        ["IOException"] = "输入输出异常",
        ["FileNotFoundException"] = "文件未找到异常",
        ["SocketTimeoutException"] = "连接超时异常",
        ["UnknownHostException"] = "未知主机异常",
        ["ConnectException"] = "连接被拒绝异常",
        ["ConcurrentModificationException"] = "并发修改异常",
        ["StackOverflowError"] = "栈溢出错误",
        ["UnsatisfiedLinkError"] = "本地库链接错误",
        ["NoSuchMethodError"] = "找不到方法错误",
        ["NoSuchFieldError"] = "找不到字段错误",
        ["AbstractMethodError"] = "抽象方法未实现错误",
        ["VerifyError"] = "字节码校验错误",
        ["UnsupportedClassVersionError"] = "不支持的类版本错误",
        ["ClassCastException"] = "类型转换异常",
        ["ArrayIndexOutOfBoundsException"] = "数组下标越界异常",
        ["IndexOutOfBoundsException"] = "下标越界异常",
        ["NumberFormatException"] = "数字格式异常",
        ["InterruptedException"] = "线程中断异常",
        ["InvocationTargetException"] = "调用目标异常",
        ["ExceptionInInitializerError"] = "静态初始化异常",
        ["NoSuchElementException"] = "找不到元素异常",
        ["UnsupportedOperationException"] = "不支持的操作异常",
        ["SecurityException"] = "安全异常",
        ["RuntimeException"] = "运行时异常",
        ["Exception"] = "异常",
        ["Error"] = "错误",
        ["Throwable"] = "可抛出对象"
    };

    /// <summary>我的世界中文社区常用术语表（键为英文原词，大小写不敏感）。</summary>
    private static readonly Dictionary<string, string> Glossary = _BuildGlossary();

    private static Dictionary<string, string> _BuildGlossary()
    {
        var g = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Add(string en, string zh) => g[en] = zh;

        // 游戏核心
        Add("minecraft", "Minecraft");
        Add("overworld", "主世界"); Add("the nether", "下界"); Add("nether", "下界"); Add("the end", "末地"); Add("end", "末地");
        Add("dimension", "维度"); Add("dimensions", "维度"); Add("biome", "生物群系"); Add("biomes", "生物群系");
        Add("world", "世界"); Add("worlds", "世界"); Add("level", "世界"); Add("seed", "种子");
        Add("chunk", "区块"); Add("chunks", "区块"); Add("region", "区域"); Add("regions", "区域");
        Add("block", "方块"); Add("blocks", "方块"); Add("block state", "方块状态"); Add("block entity", "方块实体");
        Add("item", "物品"); Add("items", "物品"); Add("entity", "实体"); Add("entities", "实体");
        Add("mob", "生物"); Add("mobs", "生物"); Add("player", "玩家"); Add("players", "玩家");
        Add("server", "服务器"); Add("client", "客户端"); Add("integrated server", "内置服务端"); Add("dedicated server", "专用服务端");
        Add("singleplayer", "单人游戏"); Add("multiplayer", "多人游戏"); Add("lan", "局域网");
        Add("tick", "游戏刻"); Add("ticks", "游戏刻"); Add("world gen", "世界生成"); Add("worldgen", "世界生成");
        Add("terrain", "地形"); Add("structure", "结构"); Add("structures", "结构"); Add("loot table", "战利品表");
        Add("advancement", "进度"); Add("advancements", "进度"); Add("recipe", "配方"); Add("recipes", "配方");
        Add("tag", "标签"); Add("tags", "标签"); Add("data pack", "数据包"); Add("datapack", "数据包");
        Add("resource pack", "资源包"); Add("resourcepacks", "资源包"); Add("shader", "光影"); Add("shaders", "光影");
        Add("shader pack", "光影包"); Add("texture", "贴图"); Add("textures", "贴图"); Add("texture atlas", "贴图集");
        Add("sprite", "精灵图"); Add("model", "模型"); Add("models", "模型"); Add("rendering", "渲染"); Add("render", "渲染");
        Add("renderer", "渲染器"); Add("render thread", "渲染线程"); Add("sound", "音效"); Add("sounds", "音效");
        Add("sound engine", "音效引擎"); Add("redstone", "红石"); Add("piston", "活塞"); Add("command", "命令"); Add("commands", "命令");
        Add("gamerule", "游戏规则"); Add("scoreboard", "计分板"); Add("boss bar", "Boss 栏");

        // 模组与加载器
        Add("mod", "模组"); Add("mods", "模组"); Add("mod id", "模组 ID"); Add("modid", "模组 ID"); Add("mod file", "模组文件");
        Add("modpack", "整合包"); Add("mod packs", "整合包"); Add("mod loader", "模组加载器"); Add("loader", "加载器");
        Add("fabric", "Fabric"); Add("quilt", "Quilt"); Add("forge", "Forge"); Add("neoforge", "NeoForge");
        Add("dependency", "前置"); Add("dependencies", "前置"); Add("required dependency", "必需前置"); Add("optional dependency", "可选前置");
        Add("missing", "缺少"); Add("missing dependency", "缺少前置"); Add("unsupported", "不受支持"); Add("mandatory", "必需的");
        Add("duplicate", "重复"); Add("duplicated", "重复"); Add("incompatible", "不兼容"); Add("incompatibility", "不兼容");
        Add("conflict", "冲突"); Add("conflicts", "冲突"); Add("mixin", "Mixin 注入"); Add("mixin apply", "Mixin 注入");
        Add("mod launcher", "ModLauncher 模组启动器"); Add("modlauncher", "ModLauncher 模组启动器");
        Add("entrypoint", "入口点"); Add("mod instance", "模组实例"); Add("mod loading", "模组加载"); Add("jar", "jar 文件");
        Add("jar file", "jar 文件"); Add("coremod", "核心模组"); Add("access transformer", "访问转换器"); Add("access widener", "访问放宽器");

        // 程序与异常
        Add("failed", "失败"); Add("fail", "失败"); Add("failure", "失败"); Add("error", "错误"); Add("errors", "错误");
        Add("warning", "警告"); Add("warnings", "警告"); Add("warn", "警告"); Add("fatal", "致命错误"); Add("debug", "调试");
        Add("info", "信息"); Add("exception", "异常"); Add("stack trace", "堆栈跟踪"); Add("caused by", "原因");
        Add("unable", "无法"); Add("could not", "无法"); Add("cannot", "无法"); Add("can't", "无法"); Add("can not", "无法");
        Add("failed to", "无法"); Add("not found", "未找到"); Add("not supported", "不受支持"); Add("invalid", "无效的");
        Add("corrupt", "损坏"); Add("corrupted", "已损坏"); Add("crash", "崩溃"); Add("crashed", "已崩溃"); Add("crashing", "崩溃");
        Add("crash report", "崩溃报告"); Add("loading", "加载"); Add("load", "加载"); Add("loaded", "已加载"); Add("launch", "启动");
        Add("launching", "正在启动"); Add("started", "已启动"); Add("starting", "正在启动"); Add("stopping", "正在停止");
        Add("stopped", "已停止"); Add("saving", "正在保存"); Add("saved", "已保存"); Add("reading", "正在读取"); Add("writing", "正在写入");
        Add("initializing", "正在初始化"); Add("initialized", "已初始化"); Add("initialization", "初始化"); Add("ready", "就绪");
        Add("timeout", "超时"); Add("timed out", "超时"); Add("connection", "连接"); Add("connect", "连接"); Add("connected", "已连接");
        Add("disconnected", "已断开连接"); Add("network", "网络"); Add("download", "下载"); Add("downloading", "正在下载");
        Add("downloaded", "已下载"); Add("upload", "上传"); Add("install", "安装"); Add("installing", "正在安装"); Add("installed", "已安装");
        Add("update", "更新"); Add("updating", "正在更新"); Add("version", "版本"); Add("java", "Java"); Add("thread", "线程");
        Add("main", "主线程"); Add("worker", "工作线程"); Add("main thread", "主线程"); Add("class", "类"); Add("method", "方法");
        Add("field", "字段"); Add("package", "包"); Add("null", "空值"); Add("null pointer", "空指针"); Add("memory", "内存");
        Add("out of memory", "内存不足"); Add("heap", "堆内存"); Add("openal", "OpenAL 音频库"); Add("glfw", "GLFW 窗口库");
        Add("lwjgl", "LWJGL"); Add("opengl", "OpenGL"); Add("vulkan", "Vulkan"); Add("nvidia", "NVIDIA 显卡"); Add("amd", "AMD 显卡");
        Add("intel", "Intel 显卡"); Add("driver", "驱动"); Add("graphics", "图形"); Add("gpu", "显卡"); Add("monitor", "显示器");
        Add("display", "显示"); Add("window", "窗口"); Add("fullscreen", "全屏"); Add("resolution", "分辨率"); Add("mouse", "鼠标");
        Add("keyboard", "键盘"); Add("key", "按键"); Add("auth", "登录验证"); Add("authentication", "登录验证"); Add("session", "会话");
        Add("token", "令牌"); Add("login", "登录"); Add("account", "账号"); Add("profile", "档案"); Add("skin", "皮肤");
        Add("autosave", "自动保存"); Add("backup", "备份"); Add("backups", "备份"); Add("file", "文件"); Add("files", "文件");
        Add("directory", "目录"); Add("folder", "文件夹"); Add("path", "路径"); Add("config", "配置"); Add("configuration", "配置");
        Add("option", "选项"); Add("options", "选项"); Add("setting", "设置"); Add("settings", "设置"); Add("language", "语言");
        Add("translation", "翻译"); Add("resource", "资源"); Add("assets", "资源文件"); Add("data", "数据"); Add("plugin", "插件");
        Add("plugins", "插件"); Add("ai", "AI"); Add("weather", "天气"); Add("rain", "下雨"); Add("thunder", "雷暴");
        Add("day", "白天"); Add("night", "夜晚"); Add("light", "光照"); Add("lighting", "光照"); Add("light engine", "光照引擎");
        Add("spawn", "生成"); Add("spawning", "生成中"); Add("despawn", "清除"); Add("teleport", "传送"); Add("damage", "伤害");
        Add("health", "生命值"); Add("hunger", "饥饿值"); Add("experience", "经验"); Add("enchantment", "附魔"); Add("potion", "药水");
        // 常见连接词与动词，帮助未命中整句规则的日志也能读懂
        Add("or", "或"); Add("and", "且"); Add("not", "未"); Add("with", "与"); Add("from", "来自"); Add("into", "到");
        Add("keep up", "跟上"); Add("behind", "落后"); Add("running", "运行中"); Add("overloaded", "负载过高");
        Add("space", "空间"); Add("invoke", "调用"); Add("invoked", "调用"); Add("calling", "调用"); Add("method", "方法");
        Add("texture", "贴图"); Add("unable to", "无法"); Add("failed to load", "加载失败"); Add("failed to create", "创建失败");
        Add("failed to initialize", "初始化失败"); Add("failed to start", "启动失败"); Add("failed to read", "读取失败");
        Add("failed to write", "写入失败"); Add("failed to find", "未找到"); Add("failed to resolve", "解析失败");
        Add("failed to parse", "解析失败"); Add("detected", "检测到"); Add("unsupported", "不受支持"); Add("missing", "缺少");
        Add("loading", "加载中"); Add("finished", "已完成"); Add("complete", "完成"); Add("completed", "已完成"); Add("successfully", "成功");
        Add("success", "成功"); Add("available", "可用"); Add("unavailable", "不可用"); Add("enabled", "已启用"); Add("disabled", "已禁用");
        Add("waiting", "等待"); Add("waiting for", "等待"); Add("ignoring", "忽略"); Add("skipping", "跳过"); Add("skipped", "已跳过");
        Add("attempting", "正在尝试"); Add("attempt", "尝试"); Add("retry", "重试"); Add("retrying", "正在重试"); Add("shutdown", "关闭");
        Add("shutting down", "正在关闭"); Add("closing", "正在关闭"); Add("closed", "已关闭"); Add("opening", "正在打开"); Add("opened", "已打开");
        return g;
    }

    private static Regex? _glossaryRegex;

    private static Regex GlossaryRegex => _glossaryRegex ??= new Regex(
        "(?<![A-Za-z0-9_])(?:" + string.Join("|", Glossary.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape)) +
        ")(?![A-Za-z0-9_])", Opt);

    // 技术标识符、路径、URL、资源命名空间、引号内标识符等保持原样，避免把类名/文件名翻坏
    private static readonly Regex ProtectedRegex = new(
        @"https?://\S+|[A-Za-z]:\\[^\s""']+|(?:[A-Za-z0-9_$.\-]+[\\/])+[A-Za-z0-9_$.\-]+|(?:[a-z_][\w$]*\.){2,}[A-Za-z_$][\w$]*|[A-Za-z_$][\w$]*(?:\.[A-Za-z_$][\w$]*)+\([^)]*\)|[A-Za-z0-9_\-]+\.(?:jar|json|json5|log|txt|zip|toml|png|jpg|class|properties|mcmeta|mcfunction|nbt|dat|mca|yml|yaml)|[a-z0-9_\-]+:[a-z0-9_/.\-]+",
        Opt);

    private static readonly Regex PrefixRegex = new(
        @"^(?<time>\[\d{2}:\d{2}:\d{2}(?:\.\d+)?\])\s+(?<thread>\[[^\]]+\]):?\s*(?<rest>.*)$", RegexOptions.Compiled);

    private static readonly Regex LoggerPrefixRegex = new(@"^(?<logger>\[[^\]]+\]:?)\s*(?<msg>.*)$", RegexOptions.Compiled);

    private static readonly Regex ExceptionRegex = new(@"^([A-Za-z_$][\w.$]*?(?:Exception|Error|Throwable))(?::\s*(.*))?$", RegexOptions.Compiled);

    /// <summary>把一行日志翻译为中文；堆栈帧、空行等无需翻译的内容返回 false。</summary>
    public static bool TryTranslateLine(string line, out string translated)
    {
        translated = line;
        if (string.IsNullOrWhiteSpace(line)) return false;
        var trimmed = line.TrimStart();
        // 堆栈帧与 “... N more” 保持原样，只对省略行做轻量翻译
        if (trimmed.StartsWith("at ", StringComparison.Ordinal) && trimmed.Contains('(')) return false;

        var match = PrefixRegex.Match(line);
        if (match.Success)
        {
            var time = match.Groups["time"].Value;
            var thread = _TranslateThread(match.Groups["thread"].Value);
            var rest = match.Groups["rest"].Value;
            var logger = "";
            var loggerMatch = LoggerPrefixRegex.Match(rest);
            if (loggerMatch.Success)
            {
                logger = loggerMatch.Groups["logger"].Value + " ";
                rest = loggerMatch.Groups["msg"].Value;
            }

            var body = _TranslateMessage(rest, 0);
            translated = $"{time} {thread} {logger}{body}";
            return true;
        }

        var simple = _TranslateMessage(line, 0);
        translated = simple;
        return !string.Equals(simple, line, StringComparison.Ordinal);
    }

    private static string _TranslateThread(string bracket)
    {
        var inner = bracket.Trim('[', ']');
        var slash = inner.LastIndexOf('/');
        var name = slash >= 0 ? inner[..slash] : inner;
        var level = slash >= 0 ? inner[(slash + 1)..] : "";
        var levelZh = level.ToUpperInvariant() switch
        {
            "INFO" => "信息",
            "WARN" => "警告",
            "WARNING" => "警告",
            "ERROR" => "错误",
            "FATAL" => "致命错误",
            "DEBUG" => "调试",
            "TRACE" => "追踪",
            _ => ""
        };
        var nameZh = name.ToLowerInvariant() switch
        {
            "main" => "主线程",
            "render thread" => "渲染线程",
            "server thread" => "服务端线程",
            "client thread" => "客户端线程",
            _ when name.StartsWith("Worker", StringComparison.OrdinalIgnoreCase) => "工作线程" + name[6..],
            _ when name.StartsWith("Netty", StringComparison.OrdinalIgnoreCase) => "网络线程 " + name,
            _ when name.StartsWith("IO-Worker", StringComparison.OrdinalIgnoreCase) => "IO 线程" + name[9..],
            _ when name.StartsWith("ForkJoinPool", StringComparison.OrdinalIgnoreCase) => "并行线程池 " + name[12..],
            _ => name
        };
        return levelZh.Length > 0 ? $"[{nameZh}/{levelZh}]" : $"[{nameZh}]";
    }

    private static string _TranslateMessage(string message, int depth)
    {
        if (string.IsNullOrWhiteSpace(message)) return message;
        var text = message;

        // 递归翻译 Caused by
        if (depth < 3 && text.StartsWith("Caused by: ", StringComparison.OrdinalIgnoreCase))
            return "原因：" + _TranslateMessage(text[11..].Trim(), depth + 1);

        // Exception in thread "xxx" java.lang.XxxException: tail
        var threadEx = Regex.Match(text,
            "^Exception in thread \"([^\"]*)\" ([A-Za-z_$][\\w.$]*?(?:Exception|Error|Throwable))(?::\\s*(.*))?$");
        if (threadEx.Success)
        {
            var fullName = threadEx.Groups[2].Value;
            var shortName = fullName[(fullName.LastIndexOf('.') + 1)..];
            var tail = threadEx.Groups[3].Success ? threadEx.Groups[3].Value.Trim() : "";
            var zhName = ExceptionNames.GetValueOrDefault(shortName, shortName);
            return $"线程“{threadEx.Groups[1].Value}”发生异常：{zhName}（{shortName}）" +
                   (tail.Length > 0 ? "：" + _GenericTranslate(tail, depth) : "");
        }

        // 异常行：java.lang.NullPointerException: xxx
        var ex = ExceptionRegex.Match(text.Trim());
        if (ex.Success)
        {
            var fullName = ex.Groups[1].Value;
            var shortName = fullName[(fullName.LastIndexOf('.') + 1)..];
            var tail = ex.Groups[2].Success ? ex.Groups[2].Value.Trim() : "";
            var zhName = ExceptionNames.GetValueOrDefault(shortName, shortName);
            if (tail.Length == 0) return $"{zhName}（{fullName}）";
            if (ExceptionNames.ContainsKey(shortName))
                return $"{zhName}（{shortName}）：{_GenericTranslate(tail, depth)}";
            return text;
        }

        // 整句规则
        foreach (var rule in Rules)
        {
            if (!rule.Pattern.IsMatch(text)) continue;
            var result = rule.Pattern.Replace(text, rule.Replacement, 1);
            // 规则替换后可能仍含技术性英文，这里不再二次套规则，只做一次术语替换（保护标识符）
            return _GenericTranslate(result, depth);
        }

        return _GenericTranslate(text, depth);
    }

    private static string _GenericTranslate(string text, int depth)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var sb = new StringBuilder(text.Length + 16);
        var pos = 0;
        foreach (Match m in ProtectedRegex.Matches(text))
        {
            if (m.Index > pos) sb.Append(_TranslateSegment(text[pos..m.Index]));
            sb.Append(m.Value);
            pos = m.Index + m.Length;
        }

        if (pos < text.Length) sb.Append(_TranslateSegment(text[pos..]));
        return sb.ToString();
    }

    private static readonly Regex CjkSpaceRegex = new(@"(?<=[\u4e00-\u9fff，。；：！？])\s+(?=[\u4e00-\u9fff，。；：！？])", RegexOptions.Compiled);

    private static string _TranslateSegment(string segment)
    {
        if (segment.Length == 0) return segment;
        var translated = GlossaryRegex.Replace(segment, m => Glossary.TryGetValue(m.Value, out var zh) ? zh : m.Value);
        // 去掉中文词之间多余的空格，让 “无法 加载 贴图” 合并为 “无法加载贴图”，同时保留与英文标识符之间的间隔
        return CjkSpaceRegex.Replace(translated, "");
    }

    /// <summary>翻译整段日志，返回与原文等长的行数组（无法翻译的行保持原文）。</summary>
    public static string[] TranslateLines(IReadOnlyList<string> lines)
    {
        var result = new string[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            result[i] = TryTranslateLine(lines[i], out var translated) ? translated : lines[i];
        }

        return result;
    }

    #region 常见日志释义

    private static readonly (LogExplanation Info, Regex Pattern)[] ExplanationRules = _BuildExplanationRules();

    private static (LogExplanation, Regex) E(string id, string title, string pattern, string meaning, string suggestion) =>
        (new LogExplanation(id, title, meaning, suggestion), new Regex(pattern, Opt));

    private static (LogExplanation, Regex)[] _BuildExplanationRules()
    {
        return
        [
            E("oom", "内存不足（OutOfMemoryError / Java heap space）", @"OutOfMemoryError|Java heap space|GC overhead limit exceeded|Direct buffer memory",
                "游戏分配的堆内存不够用，常见于整合包模组多、区块视距高、光影或贴图分辨率高的情况。",
                "在实例设置里调高内存分配（建议 4–8 GB，不要超过物理内存的 70%），降低视距/模拟距离，或减少大型模组与高分辨率资源包。"),
            E("glfw", "GLFW 窗口/OpenGL 初始化失败", @"GLFW error|WGL: The driver does not appear to support OpenGL|Pixel format not accelerated|Failed to create window|GLXBadFBConfig",
                "显卡驱动不支持游戏需要的 OpenGL 版本，或远程桌面/虚拟机/旧显卡没有可用的硬件加速。",
                "更新显卡驱动；不要用远程桌面或核显兼容模式启动；必要时安装 Mesa/软件渲染，或换用支持 OpenGL 3.2+ 的显卡。"),
            E("missing_dep", "缺少必需前置模组", @"Missing or unsupported mandatory dependencies|Missing dependency|requires .* which is missing|Depends on .* which is missing|Unknown dependency|Mod .* requires",
                "某个模组依赖的前置模组没有安装，或已安装的前置版本不符合要求，模组加载阶段因此中断。",
                "在「实例工具 → 检查依赖缺失」或「模组依赖」中查看缺失项，下载对应版本的必需前置；注意前置本身也要匹配游戏版本与加载器。"),
            E("incompatible", "模组不兼容（Incompatible mods found）", @"Incompatible mods found|Mod .* is incompatible with|breaks .*|incompatible with",
                "Fabric/Quilt 加载器发现两个模组互相声明不兼容，或模组声明不兼容当前游戏/加载器版本。",
                "按报错列出的模组对，移除其中一个或换成兼容版本；可先在「模组依赖」页查看自动检测结果。"),
            E("duplicate", "重复安装模组（Duplicate mods）", @"Duplicate mods found|Duplicate mod|duplicate modid|already registered|two mods with the same id",
                "同一 ModID 出现了多个 jar（常见于更新模组后旧版本没删），或两个不同模组注册了相同的物品/方块 ID。",
                "打开 mods 目录，每个模组只保留一个与当前游戏版本匹配的 jar；若报错指向两个不同模组，则属于 ID 冲突，需移除其中一个。"),
            E("mixin", "Mixin 注入失败", @"Mixin apply failed|Mixin transformation of .* failed|MixinApplyError|Critical injection failure|InvalidInjectionException|NoSuchMethodError.*mixin|mixin.*failed",
                "Mixin 是模组改写游戏代码的机制。目标方法签名变化（版本不匹配）或两个模组修改同一处代码时，注入就会失败。",
                "确认模组与游戏版本、加载器版本匹配；若同时装了多个优化/渲染类模组，尝试逐个禁用定位冲突方；查看报错中的 mixin 名称可找到对应模组。"),
            E("npe", "空指针异常（NullPointerException）", @"NullPointerException",
                "代码访问了尚未初始化（为 null）的对象。模组兼容问题、配置损坏或渲染环境异常时常伴随它出现。",
                "查看后续堆栈中第一个属于模组或游戏的类名，通常指向问题源头；若在启动阶段，尝试重置配置或二分排查最近新增的模组。"),
            E("noclass", "找不到类（NoClassDefFoundError / ClassNotFoundException）", @"NoClassDefFoundError|ClassNotFoundException",
                "运行时引用了不存在的类：常见于缺少前置库、模组文件损坏、版本不匹配，或把仅服务端/仅客户端模组装错了边。",
                "检查缺失前置是否安装；重新下载报错的模组 jar；确认没有把服务端专用模组装进客户端；必要时清理重复的库 jar。"),
            E("classver", "Java 版本不匹配（UnsupportedClassVersionError）", @"UnsupportedClassVersionError|has been compiled by a more recent version of the Java Runtime|requires Java \d+",
                "当前使用的 Java 版本低于游戏或模组要求的版本（例如 1.21 需要 Java 21，旧版本需要 Java 8/17）。",
                "在实例设置的 Java 选择中换成对应版本：1.17–1.20.4 用 Java 17，1.20.5+ 用 Java 21，1.16.5 及更早一般用 Java 8。"),
            E("keepup", "游戏卡顿/运行跟不上（Can't keep up!）", @"Can't keep up!|Running \d+ ms or \d+ ticks behind|server overloaded",
                "游戏刻耗时超过 50 毫秒，世界运行速度落后于现实时间。通常是 CPU 单核性能不足、区块加载过重、实体或红石机器太多。",
                "降低视距与模拟距离，减少大型红石/刷怪装置；安装 Lithium 等优化模组；检查是否有模组在循环报错或疯狂生成实体。"),
            E("worldcorrupt", "存档或区块损坏", @"Region file .* (?:is )?corrupt|Chunk .* is corrupt|Failed to load chunk|Level format|Corrupt NBT|Invalid chunk|Unknown block state|world.*corrupt",
                "存档的 region 文件或 level.dat 读取失败，可能由异常退出、磁盘写入中断、跨版本降级打开存档引起。",
                "先备份整个存档；尝试用游戏自带的「安全模式」或存档修复工具；若是刚降级过版本，请换回原版本启动。"),
            E("datafix", "数据修复器（DataFixer）报错", @"DataFixer|DataFix|Missing data fixer|Unknown data version",
                "游戏尝试把旧版本存档/数据升级到当前版本时失败，常见于跨多个大版本升级或使用快照打开正式版存档。",
                "不要用降级版本直接打开高版本存档；用原版本进入并重新保存，或借助结构方块导出建筑。"),
            E("auth", "登录验证失败（Authentication）", @"AuthenticationException|Failed to authenticate|Invalid session|Invalid token|Authlib|Yggdrasil|401 Unauthorized",
                "正版账号的登录令牌失效、被其他启动器挤下线，或验证服务器暂时不可用。",
                "在启动器里重新登录正版账号；第三方验证服玩家检查验证服务器地址；登录失败不影响已创建的离线档案。"),
            E("network", "网络连接失败/超时", @"ConnectException|SocketTimeoutException|UnknownHostException|Connection timed out|Connection reset|Failed to connect|Unable to connect|SSLHandshakeException|Network is unreachable",
                "客户端无法连接到服务器、下载源或验证服务器：可能是网络波动、DNS 解析失败、防火墙拦截，或对方服务器离线。",
                "检查网络与代理设置；尝试更换下载源；确认服务器地址与端口正确；离线账户无法加入正版验证服。"),
            E("download", "资源或依赖下载失败", @"Failed to download|Download failed|Failed to fetch|Hash mismatch|SHA-1|Could not download",
                "启动器或游戏在下载资源、库文件、前置模组时失败，常见于网络不稳定、镜像源缺少文件或磁盘空间不足。",
                "在「设置 → 下载」里切换下载源后重试；检查磁盘剩余空间；若伴随 SHA-1 校验失败，可删除对应的损坏文件让启动器重新下载。"),
            E("missingfile", "找不到文件（FileNotFoundException）", @"FileNotFoundException|NoSuchFileException|The system cannot find the file specified|Could not find or load main class",
                "启动所需的文件缺失：可能是游戏本体/库文件不完整、手动删除了配置，或 Java 路径配置错误。",
                "在实例设置中重新校验/补全游戏文件；检查 Java 路径是否有效；不要手动删除 versions 或 libraries 中的文件。"),
            E("mixinconflict", "模组之间功能冲突", @"Conflicting mods|Mod conflict|Two mods are trying to|Duplicate registration|already registered",
                "多个模组修改了同一个注册项、界面或核心逻辑，导致后加载的模组注册失败。",
                "根据日志里的 ModID 定位两个冲突模组，移除其中一个或寻找兼容补丁；优先保留维护活跃的版本。"),
            E("opengl", "OpenGL 渲染错误", @"OpenGL error|GL_INVALID|Shader compilation failed|Failed to compile shader|Program link failed|Framebuffer",
                "显卡驱动或光影包在编译着色器/创建帧缓冲时出错，通常发生在加载光影、资源包或渲染优化模组时。",
                "更新显卡驱动；关闭或更换光影包；若使用 OptiFine/Sodium/Iris 等渲染模组，确认它们之间版本互相兼容。"),
            E("crashreport", "游戏崩溃并生成崩溃报告", @"Crash report saved to|This crash report has been saved to|Minecraft ran into a problem|The game crashed whilst",
                "游戏捕获到致命错误并写入了 crash-reports 目录下的报告。真正的根因通常在该报告开头的 Description 与下方的 Caused by 堆栈里。",
                "打开崩溃报告，从第一个 Caused by 和第一个非原版的堆栈帧查起；也可以在「实例工具 → 崩溃报告」中读取摘要。"),
            E("modload", "模组加载失败", @"Failed to load mod|Error loading mod|Failed to create mod instance|Could not execute entrypoint|Unable to launch",
                "某个模组在构造或入口阶段抛出异常，加载器因此中止启动。报错里通常会给出 ModID 与类名。",
                "找到报错中的 ModID，确认它与游戏版本/加载器匹配，并补齐前置；仍失败时暂时移除该模组，二分定位问题。"),
            E("noaudio", "音频设备初始化失败", @"OpenAL.*(?:error|failed)|Failed to initialize.*(?:sound|audio)|No audio devices|ALSA",
                "OpenAL 找不到可用的音频输出设备，或音频驱动被其他程序占用。大多数情况下不影响进入游戏，但会没有声音。",
                "检查系统默认播放设备与耳机/音箱连接；更新声卡驱动；关闭占用独占音频的程序后重启游戏。"),
            E("timeout_watchdog", "服务器/客户端看门狗超时", @"Watchdog|Server thread.*took too long|A single server tick took|Timed out waiting for|server has not responded",
                "主线程或服务端线程在一个游戏刻内卡住过久（常见于死循环、大型机器、模组计算量过大或磁盘 I/O 卡顿）。",
                "定位卡住时正在加载的区块或机器；降低模拟距离；检查是否有模组在循环里报错；查看完整堆栈锁定具体模组。"),
            E("structure", "结构或战利品表加载失败", @"Structure .* (?:failed|invalid)|Failed to load structure|Loot table .* (?:failed|not found)|Missing loot table|Unknown structure",
                "数据包或模组注册的结构、战利品表文件格式有误，或资源命名空间拼写错误。",
                "检查最近安装的数据包/模组是否支持当前游戏版本；用「实例工具」的 JSON 校验查找格式错误。"),
            E("recipe", "配方加载失败", @"Parsing error loading recipe|Failed to load recipe|Recipe .* (?:invalid|failed)|Unknown recipe",
                "数据包或模组中的配方 JSON 格式不符合当前版本要求，通常由数据包过期或手动修改出错引起。",
                "移除最近加入的数据包或更新其版本；查看报错中给出的配方文件名，修正或删除对应 JSON。"),
            E("java", "Java 虚拟机无法启动", @"Error: could not create the Java Virtual Machine|Error occurred during initialization of VM|Invalid maximum heap size|Unrecognized VM option|Could not reserve enough space",
                "启动参数（尤其是内存或 JVM 参数）不被当前 Java 版本接受，或系统无法保留所请求的内存。",
                "在实例设置里把内存恢复为自动分配，清空自定义 JVM 参数；确认 Java 位数与系统一致（64 位），并关闭占用大量内存的程序。"),
            E("lowmemory", "本机内存不足/交换空间告急", @"There is insufficient memory for the Java Runtime Environment|Native memory allocation.*failed|paging file is too small|out of system memory",
                "系统可用物理内存或页面文件不足，JVM 无法再申请内存（即使游戏内堆内存设置并不高）。",
                "关闭浏览器等占内存的程序；降低分配给游戏的内存；Windows 下适当增大虚拟内存（页面文件）。")
        ];
    }

    public static LogExplanation? Explain(string line)
    {
        foreach (var (info, pattern) in ExplanationRules)
            if (pattern.IsMatch(line))
                return info;
        return null;
    }

    /// <summary>扫描整份日志，汇总命中的常见日志含义（按出现次数降序）。</summary>
    public static List<LogExplanationHit> ExplainLog(IReadOnlyList<string> lines)
    {
        var counts = new Dictionary<string, int>();
        var examples = new Dictionary<string, string>();
        var infos = ExplanationRules.ToDictionary(r => r.Item1.Id, r => r.Item1);
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            foreach (var (info, pattern) in ExplanationRules)
            {
                if (!pattern.IsMatch(line)) continue;
                counts[info.Id] = counts.GetValueOrDefault(info.Id) + 1;
                if (!examples.ContainsKey(info.Id))
                    examples[info.Id] = line.Trim().Length > 180 ? line.Trim()[..180] + "…" : line.Trim();
                break; // 一行只归入最具体的第一条解释，避免重复计数
            }
        }

        return counts.OrderByDescending(kv => kv.Value)
            .Select(kv => new LogExplanationHit(infos[kv.Key], kv.Value, examples[kv.Key]))
            .ToList();
    }

    #endregion
}
