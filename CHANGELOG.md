# PCL+ 更新日志

> 基线：PCL 社区版（PCL CE）2.12.1　当前版本：PCL+ 1.23.2
>
> 完整功能差异清单见 [deliverables/PCL+ 全量差异清单.md](deliverables/PCL%2B%20全量差异清单.md)；
> 每个版本均可从 [GitHub Releases](https://github.com/Heliumqwq/PCL-Plus/releases) 下载成品，1.9.6 起同时附源码快照。

## v1.23.2（2027-01-02） — 方块挖掘时间计算（Wiki 公式）

- 百宝箱新增「方块挖掘时间计算」，严格按 Java 版 Wiki 挖掘公式逐级计算工具基础速度、附魔与状态倍率、环境惩罚、每 tick 进度与破坏时间。
- 离线测试 test9 扩充到 200 项全部通过；test3 47 项、test1 21 项、test5 48 项、test6 17 项、test7 67 项保持全部通过。


交付物：`dist/PCL+ 1.23.2.exe`（24.00 MB，SHA-256 `de07bddac5ec29b135eadf63f209c9b9db125da6c37b9d524270c7a57cfb8381`）；`sources/PCL+ 1.23.2-source.zip`（4690.6 KB，SHA-256 `544f7998b30ffaf9c8ce1cca58d352be2d0f71491a6622b72c864616b3877ac8`）。

## v1.23.1（2027-01-02） — 爆炸伤害计算（Wiki 公式）

- 百宝箱新增「爆炸伤害计算」，严格按 Java 版 Wiki 公式逐级计算爆炸物威力、距离、暴露度、难度、盔甲、附魔与抗性提升。
- 离线测试 test9 扩充到 183 项全部通过；test3 47 项、test1 21 项、test5 48 项、test6 17 项、test7 67 项保持全部通过。


交付物：`dist/PCL+ 1.23.1.exe`（23.99 MB，SHA-256 `7cb672f6f3f480dfe5ac410016a461bc6391e1a7317981902bfb0012f26a6dce`）；`sources/PCL+ 1.23.1-source.zip`（4687.5 KB，SHA-256 `7d372fe23683432dbd82e80d534542f0fc08b65610a2be3811ca8e33ea322e28`）。

## v1.23.0（2027-01-02） — 红石信号中继器与盔甲减伤计算

- 百宝箱新增「红石信号与中继器计算」与「盔甲减伤计算」。
- 离线测试 test9 扩充到 173 项全部通过；test3 47 项、test1 21 项、test5 48 项、test6 17 项、test7 67 项保持全部通过。


交付物：`dist/PCL+ 1.23.0.exe`（23.97 MB，SHA-256 `f6efbb47e60103f7266cf6a9ce034f13551c40934c001357775b86cb87479607`）；`sources/PCL+ 1.23.0-source.zip`（4683.7 KB，SHA-256 `e8a07b7c27979180d58be3c199bda000b431d79f1fed6c9fd831f6a4d241f39e`）。

## v1.22.9（2027-01-02） — 皮肤图片格式兼容与 128 皮肤开关

- 修复皮肤编辑与衣柜预览误判「不是 PNG」的问题，按图片内容读取并自动转换为真正的 PNG。
- 新增「兼容 128×128 皮肤」独立开关（默认关闭），开启后读取 128×128 皮肤自动缩放为 64×64。
- 离线测试 test3 47 项、test9 164 项、test1 21 项、test5 48 项、test6 17 项、test7 67 项全部通过。


交付物：`dist/PCL+ 1.22.9.exe`（23.96 MB，SHA-256 `153e72c181891579344bedc0e627ff24bc127c0d9a55f4e08395764c48e2242e`）；`sources/PCL+ 1.22.9-source.zip`（4681.7 KB，SHA-256 `b21455bf61e13d56711dff9c29a913a3a6fb8d81286e60745bb08f0142a5b74d`）。

## v1.22.8（2027-01-02） — 火把亮度防刷怪与装备耐久计算

- 百宝箱新增「火把亮度与防刷怪间距」与「装备耐久与经验修补计算」。
- 离线测试 test9 扩充到 164 项全部通过；test1 21 项、test5 48 项、test6 17 项、test7 67 项保持全部通过。


交付物：`dist/PCL+ 1.22.8.exe`（23.95 MB，SHA-256 `c2fbc8f3fda695490e33ad2ebe296333913253c7571abf799fefcb550a9359bf`）；`sources/PCL+ 1.22.8-source.zip`（4677.4 KB，SHA-256 `43db8ad2395d692d255d52052b8e50774e2561daeb65a8528c1fd05954a495f9`）。

## v1.22.7（2027-01-02） — 矿石分布查询与附魔台书架计算

- 百宝箱新增「矿石分布查询」与「附魔台书架计算」。
- 离线测试 test9 扩充到 153 项全部通过；test1 21 项、test5 48 项、test6 17 项、test7 67 项保持全部通过。


交付物：`dist/PCL+ 1.22.7.exe`（23.95 MB，SHA-256 `e4de8e959a19bf108919c68ca1e313869f911d356b7556a502ef8e9434b8b7f6`）；`sources/PCL+ 1.22.7-source.zip`（4675.0 KB，SHA-256 `eb053b10ba0a265ff56195a7a60cea5c3a5c00dea5c184d82db0377ff04ffbcc`）。

## v1.22.6（2027-01-02） — 像素圆生成与两点距离方向

- 百宝箱新增「像素圆生成」与「两点距离与方向」。
- 离线测试 test9 扩充到 144 项全部通过；test1 21 项、test5 48 项、test6 17 项、test7 67 项保持全部通过。


交付物：`dist/PCL+ 1.22.6.exe`（23.94 MB，SHA-256 `dd7a67a81829378a49181756c0f29ad8e7d667c0aa5f636b23d3785772c8d900`）；`sources/PCL+ 1.22.6-source.zip`（4672.8 KB，SHA-256 `73d4ce896aa759d257d080140da0d4cba7ae0f6b962d349f21de7b154474892a`）。

## v1.22.5（2027-01-02） — 下界传送门坐标与红石比较器信号

- 百宝箱新增「下界传送门坐标换算」与「红石比较器信号计算」。
- 离线测试 test9 扩充到 134 项全部通过；test1 21 项、test5 48 项、test6 17 项、test7 67 项保持全部通过。


交付物：`dist/PCL+ 1.22.5.exe`（23.93 MB，SHA-256 `57d7fce39e41fa211f0cb531035f3796a1a87fa7056ba1fe201ac527db10d2bd`）；`sources/PCL+ 1.22.5-source.zip`（4670.7 KB，SHA-256 `2af10348bf091d37ae89aba6837ccd7ecac6433f62cfb10a15ab5cfc5c6ed89e`）。

## v1.22.4（2027-01-02） — 信标与熔炉阵列计算

- 百宝箱新增「信标金字塔计算」与「熔炉阵列效率计算」。
- 离线测试 test9 扩充到 123 项全部通过；test1 21 项、test5 48 项、test6 17 项、test7 67 项保持全部通过。


交付物：`dist/PCL+ 1.22.4.exe`（23.93 MB，SHA-256 `0297f463b711d277b693df421e6a12d9797141af36ab5803ce570706adb32eff`）；`sources/PCL+ 1.22.4-source.zip`（4668.3 KB，SHA-256 `22931cd9fe298056f0f4cc795b6cd7cff0470d334d983748dfbd24038632be39`）。

## v1.22.3（2027-01-02） — 版本选择列表改为实例列表样式

- 下载资源时的游戏版本多选列表改为实例选择列表样式，显示实例图标、名称、描述与版本 / 加载器标签。
- 禁用版本置灰不可选并显示提示与「不可安装」标签。
- 离线测试 test1 21 项、test5 48 项、test6 17 项、test7 67 项、test9 111 项保持全部通过。


交付物：`dist/PCL+ 1.22.3.exe`（23.92 MB，SHA-256 `134526853da3f4defc2380b8560d09b8a3eb679c0a2c3d8cdc7881c324336400`）；`sources/PCL+ 1.22.3-source.zip`（4665.4 KB，SHA-256 `d0c6a45966a5f68e43ba94ad24abef07cac536233c7278c481f09f5463dda041`）。

## v1.22.2（2027-01-02） — 版本多选与世界数据包下载选项

- 资源下载版本选择支持多选，下载方式选项去掉序号。
- 世界与数据包加入下载方式弹窗，支持安装到指定版本目录或另存为文件。
- 离线测试 test9 扩充到 111 项全部通过；test1 21 项、test5 48 项、test6 17 项、test7 67 项保持全部通过。


交付物：`dist/PCL+ 1.22.2.exe`（23.92 MB，SHA-256 `b0289a136fed6b9e520f5222f3e10a82c75c1168484165176eb9e85597672ee7`）；`sources/PCL+ 1.22.2-source.zip`（4664.7 KB，SHA-256 `e3b8096f98970ca2da1f4ce0bd10f49dd9461c7d2269ead36cfd74ab5bbee30a`）。

## v1.22.1（2027-01-02） — 修复下载分类页面报错

- 修复下载页除 Minecraft 本体外，点击模组 / 整合包 / 数据包 / 资源包 / 光影 / 世界 / 收藏等分类时报错的问题。
- 修正 PageComp 多选按钮点击事件处理器签名与 MyButton.Click 委托不匹配。
- 离线测试 test1 21 项、test5 48 项、test6 17 项、test7 67 项、test9 106 项保持全部通过。


交付物：`dist/PCL+ 1.22.1.exe`（23.91 MB，SHA-256 `01b855c0484588c4ea4fd9332ef943170b399f76ee9a280f1df7da1ecd782258`）；`sources/PCL+ 1.22.1-source.zip`（4663.4 KB，SHA-256 `852ccf297d48bd705bf6b564bbbf437611a661a8cb8da9e29db225f8e3f82cb8`）。

## v1.22.0（2027-01-02） — 资源下载方式选择与前置解析

- 模组下载弹出三选项：安装到指定版本 mod 文件夹 / 一键下载本体与全部递归前置 / 另存为文件。
- 版本选择窗口将无 mod 加载器或不匹配的版本置灰禁用并显示提示；前置解析结果通过消息提示报告。
- 光影与材质包同样支持选择版本文件夹安装或另存为；离线测试 `test9` 106 项全部通过。


交付物：`dist/PCL+ 1.22.0.exe`（23.91 MB，SHA-256 `92d3cef768e0013f70fc9bb4e28c9b5ba148b9c288339913083822315eb6f686`）；`sources/PCL+ 1.22.0-source.zip`（4662.9 KB，SHA-256 `efb46db36c9a7c294a3762c8d2582174780c2ee8d15fa32f9c6d78c475ddb790`）。

## v1.21.9（2027-01-02） — 游戏内时刻与月相

- 百宝箱新增「游戏内时刻与月相」分类，查看 24 小时制游戏内时刻、时段、月相与距下一次日出 / 日落时间。
- 显示当前是否处于可睡觉时段。
- 离线测试 `test9` 97 项全部通过；`test1` 21 项、`test5` 48 项、`test6` 17 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.21.9.exe`（23.89 MB，SHA-256 `541a4768024e1d9d1da491d19e054ded68a02ae365b0250560dd936bb3bfc2ba`）；`sources/PCL+ 1.21.9-source.zip`（4657.9 KB，SHA-256 `dd58d56b22a6e66c4479bb2ba58aebb380c3e2663002877c6badbd9cffb6c1f9`）。

## v1.21.8（2027-01-02） — 坐标与区块定位

- 百宝箱新增「坐标与区块定位」分类，查看区块、区块内坐标、区域文件、区块范围与中心、主世界 ↔ 下界对应坐标与距原点距离。
- 负数坐标按 Minecraft 规则向下取整。
- 离线测试 `test9` 84 项全部通过；`test1` 21 项、`test5` 48 项、`test6` 17 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.21.8.exe`（23.89 MB，SHA-256 `76b842c1400f3daa09edfd0cbe0441ff08e7e5fe73f69a1de0bc476a7c19746a`）；`sources/PCL+ 1.21.8-source.zip`（4655.6 KB，SHA-256 `b87dd3bb8a07a56b5f0c7e2b1fb2c1e04be033136b61cf8fe91c4f68dc27fc74`）。

## v1.21.7（2027-01-02） — 药水配方查找

- 百宝箱新增「药水配方查找」分类，按五类展示所有药水酿造配方并支持名称 / 原料搜索。
- 每条配方展示基础药水、原料、效果、时长、红石延长 / 萤石粉强化、发酵蛛眼转化与说明。
- 离线测试 `test9` 72 项全部通过；`test1` 21 项、`test5` 48 项、`test6` 17 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.21.7.exe`（23.88 MB，SHA-256 `10bedc719136a0566d0c8fbbb51f6f99b4f1ab90b588afc8b8472c088a903103`）；`sources/PCL+ 1.21.7-source.zip`（4653.1 KB，SHA-256 `ea1e40ddf4324712cc2b7aaf1a7dc89637bc000be63ed4d99448abfb1933b54c`）。

## v1.21.6（2027-01-01） — 插件站与更多彩蛋

- 上线 PCL+ 插件站（静态页面 + 示例插件 + 插件源索引），官网与启动器新增入口并提示插件未经审核。
- 新增节日启动祝福、Ctrl+Shift+E 隐藏彩蛋、今日人品 1 / 99 特殊文案与关于页连点彩蛋新节点。
- 离线测试 `test6` 17 项全部通过；`test1` 21 项、`test5` 48 项、`test7` 67 项、`test9` 62 项保持全部通过。


交付物：`dist/PCL+ 1.21.6.exe`（23.86 MB，SHA-256 `9cc2db65ea5094979f17241529d8c0ee5d753888223a5c0041ec1fc6523c3c39`）；`sources/PCL+ 1.21.6-source.zip`（4648.3 KB，SHA-256 `6b10fcbdaca2ffae42df6ed1a1e55087eed2c7a956acd44ac3638f8d30ea492e`）。

## v1.21.5（2027-01-01） — 插件扩展与界面统一

- 功能名称移除「+」后缀；修复皮肤编辑图标缺失。
- 插件可添加新功能入口与贴图；每次导入弹出第三方插件警告，点击确定后导入并加载。
- PCL+ 相关跳转改为 PCL+ 官方仓库 / Releases / Issues；更新页按钮恢复原版长宽。
- 离线测试 `test1` 21 项全部通过；`test5` 48 项、`test7` 67 项、`test9` 62 项保持全部通过。


交付物：`dist/PCL+ 1.21.5.exe`（23.86 MB，SHA-256 `c39451ed0026f60027990921a21c5a85dbae13b8bae6dda7d3c4a2733c32a2ff`）；`sources/PCL+ 1.21.5-source.zip`（4645.1 KB，SHA-256 `8c332bdfb60ca8c598b880825c56bd6d29582d49249fb44d1fa12a0e41a263b1`）。

## v1.21.4（2027-01-01） — 酿造台换算与随机配方

- 百宝箱新增酿造台换算（批次 / 烈焰粉 / 耗时）。
- 配方查询 新增随机配方按钮。
- 离线测试 `test9` 62 项全部通过；`test5` 48 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.21.4.exe`（23.84 MB，SHA-256 `7383e8585d83b31bd30ae0db10ea19860cd67e6ab185a8929412c772e748367a`）；`sources/PCL+ 1.21.4-source.zip`（4636.8 KB，SHA-256 `acbf7bf4395a611b44420762cd4f05735a01ac782177da893f176e3d7f44b74b`）。

## v1.21.3（2027-01-01） — 结构传送命令复制与熔炉燃料换算

- 种子查找器结构查找新增复制传送命令（按维度批量生成 /execute in ... run tp）。
- 百宝箱新增熔炉燃料换算（常见燃料可烧炼物品总数与组数）。
- 离线测试 `test9` 55 项全部通过；`test5` 48 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.21.3.exe`（23.83 MB，SHA-256 `bde35bab49cdd41c704b26d321ef54d10dbf5ca39ea2261152a72cdc964b8141`）；`sources/PCL+ 1.21.3-source.zip`（4635.6 KB，SHA-256 `0618b401e6aec7ec98ecef085088a9244af9d8cc8ccc88cb81e7943969fa5bc8`）。

## v1.21.2（2027-01-01） — 坐标距离计算与校验摘要导出

- 种子查找器新增坐标距离计算（直线 / 曼哈顿 / ΔX / ΔZ 与复制）。
- 版本打包 校验后新增「导出摘要 TXT」。
- 离线测试 `test5` 48 项全部通过；`test9` 45 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.21.2.exe`（23.83 MB，SHA-256 `ea3c6a4a1972e1bdbc5f481d332849fa81d6307b84698819e2a2acd7ff0e266e`）；`sources/PCL+ 1.21.2-source.zip`（4634.3 KB，SHA-256 `b1f1faa3084cd1c05f8d4e4b600e166fc46f40a9db6a0858e12ea44eefc0f237`）。

## v1.21.1（2027-01-01） — 游戏刻时间换算与校验目录快捷打开

- 百宝箱新增游戏刻时间换算（刻 ↔ 秒 / 分钟 / 游戏日）。
- 版本打包 校验后新增「打开所在目录」。版本号改为末位递增、满十进一。
- 离线测试 `test9` 45 项全部通过；`test5` 44 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.21.1.exe`（23.82 MB，SHA-256 `f6beeede480ff06c8a0f0bdc1d899d2651aaedffd14fc7c4e966478d9cc9e6d4`）；`sources/PCL+ 1.21.1-source.zip`（4633.0 KB，SHA-256 `2c7f4576aeddb1547bfd229f7210d0640cdb9d9c627b2c5a30dae7b20f508732`）。

## v1.21.0（2027-01-01） — 实用换算与导出

- 百宝箱新增物品数量换算（组 / 潜影盒 / 大箱子）。
- 种子查找器结构查找新增导出 TXT；版本打包 预估显示 Java 检测路径。
- 离线测试 `test9` 33 项全部通过；`test5` 44 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.21.0.exe`（23.82 MB，SHA-256 `e59e1a6f12c406b3702fb18306db2d1aed133ec050d21b06d398b70be6408faa`）；`sources/PCL+ 1.21.0-source.zip`（4631.8 KB，SHA-256 `80594dafc44a43b15d7c3a9ec5cb56a5ab8024aee582c600d4909e9083aaae61`）。

## v1.20.0（2027-01-01） — 快捷操作补充

- 版本打包 新增组件快捷选择：全选组件 / 仅游戏本体 / 清空勾选。
- 百宝箱经验换算新增累计经验反推等级；配方查询 新增清空按钮。
- 离线测试 `test9` 23 项、`test5` 44 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.20.0.exe`（23.81 MB，SHA-256 `c39761a74e371e9998175824b14da7e14409b8e2e8b9d863532d63a8597e3b15`）；`sources/PCL+ 1.20.0-source.zip`（4630.0 KB，SHA-256 `a6c9d56eda829f693aff038c4915ef437c514d98befec1824d946878d5902860`）。

## v1.19.0（2027-01-01） — 小功能补充（经验换算、复制查找结果）

- 百宝箱新增「经验等级换算」，按 Java 版公式换算累计经验、升级所需经验并生成 /xp 指令。
- 种子查找器结构查找新增「复制查找结果」按钮。
- 新增离线测试 `test9` 23 项全部通过；`test5` 44 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.19.0.exe`（23.81 MB，SHA-256 `fd2d643a55d28d62d175f279cc9a8c6d92ba69954ab4638cb54973a09637570b`）；`sources/PCL+ 1.19.0-source.zip`（4628.9 KB，SHA-256 `babbaac04c1828333c916ba5c5dc17798fb2af7cfae234ccaf0aefcfa3ee25a2`）。

## v1.18.0（2027-01-01） — 界面视觉统一（贴近原版 PCL）

- 版本打包 改用 PCL 原生 MyCheckBox / MyTextBox，组件列表纵向排列。
- 自定义页面按钮统一为原版规范（高 35、最小宽 140、内边距 13,0），更新页按钮与列宽同步调整。
- 离线测试 `test5` 44 项、`test7` 67 项保持全部通过。


交付物：`dist/PCL+ 1.18.0.exe`（23.80 MB，SHA-256 `354100d9ee5f084df09e7a5ebd32ce8005053736e1c38e7db7da7cbce1d16af6`）；`sources/PCL+ 1.18.0-source.zip`（4626.8 KB，SHA-256 `83938e0103b90f9133a01597997983c5fe33017c21677eee2cab0076fad8d38d`）。

## v1.17.0（2027-01-01） — 细节扩充（传送命令、配方导出、校验摘要）

- 种子查找器坐标换算新增「复制传送命令」，按目标维度生成 /execute in ... run tp @s X ~ Z 指令。
- 配方查询 新增「导出 TXT」，可把当前合成树或配方 / 材料用途列表保存为 UTF-8 文本文件。
- 版本打包 校验结果新增「复制校验摘要」；全部复用现有页面，不新增侧栏入口。
- 离线测试 `test5` 44 项、`test7` 67 项断言全部通过。

交付物：`dist/PCL+ 1.17.0.exe`（23.80 MB，SHA-256 `88dd5453510efde95d79451ecfa3afcb2009e4f879565eb38b9af53b097b5bd4`）；`sources/PCL+ 1.17.0-source.zip`（4626.3 KB，SHA-256 `547ab63193a9b3705240f6bb4edfc86e00fa67d1908fa470e2e7f32205f23ffe`）。

## v1.16.0（2027-01-01） — 实用工具扩充（版本包校验解包、坐标换算）

- 版本打包 新增「校验与解包已有版本包」：只读校验版本包 EXE 的负载 SHA-256 与清单，查看版本 / 组件 / 文件数，并可解包还原为独立游戏目录。
- 种子查找器新增「坐标换算（主世界 ↔ 下界）」：按 1:8 换算 X / Z 坐标，负数向下取整，支持一键复制结果。
- 两项功能均复用现有页面与分类，不新增侧栏入口，保持界面简洁。
- 离线测试 `test5` 41 项、`test7` 67 项断言全部通过。

交付物：`dist/PCL+ 1.16.0.exe`（23.80 MB，SHA-256 `da30a2c93db265d0f9d9ac5e125d446d10ffe94042bd747c654b0838d0aa2fa8`）；`sources/PCL+ 1.16.0-source.zip`（4624.9 KB，SHA-256 `deba3aaa08951be89821f1dde0796598d6c643bfa7ccf2ff3fe84e51a3e82abe`）。

## v1.15.0（2026-12-31） — 版本打包（独立单 EXE）

- 在「游戏与实例」分类新增「版本打包」：自由勾选游戏本体、Mod、材质包、光影包、配置文件、存档与 Java 运行时，打包为独立单 EXE。
- 自动解析版本继承、依赖库、资源索引与本地库路径映射；支持体积预估、实时进度、取消、完成反馈与 `.exe.log` 日志。
- 产物运行时校验 SHA-256 并解压到本地缓存后直接启动游戏，无需安装 .NET 等运行库。
- 离线测试 `test7` 61 项断言全部通过。

交付物：`dist/PCL+ 1.15.0.exe`（23.79 MB，SHA-256 `2951c0ed7e356335af720adb92d3f359c172460d3435725ca2ce2fa93fe77755`）；`sources/PCL+ 1.15.0-source.zip`（4621.7 KB，SHA-256 `cfb6197ee9f4202a150d6b389b00d8232911a942c1cefcfb5628d1d6618ae36e`）。

## v1.14.0（2026-12-31） — 配方查询 扩充：材料用途反查与复制结果

- 新增「查材料用途」：按材料 ID、中文名或 #标签反查会消耗该材料的全部配方，标签自动展开为具体物品，结果可继续展开合成树。
- 新增「复制结果」：一键复制当前合成树或配方 / 材料用途列表。
- 归入现有「建造与探索」分类与配方查询 页面，不新增侧栏入口。
- 离线测试 `test5` 扩充至 36 项断言全部通过。

交付物：`dist/PCL+ 1.14.0.exe`（23.73 MB，SHA-256 `a62fc6518e1aa5a37ff891022b76b610c6a1f86024730e35cb062acbcc6c1d22`）；`sources/PCL+ 1.14.0-source.zip`（4600.4 KB，SHA-256 `c5857f67339163af71e05822a264d80a1bcbd805b01fab28ec5a51ec6d4b0c2f`）。

## v1.13.2（2026-12-31） — 今日人品 67 彩蛋与宣传片永久锁定

- 今日人品值恰好为 67 时，提示框输出固定内容 `!?67676767676767?!`；其余数值沿用原有好 / 差文案与评分分支。
- 新增纯 BCL 模块 `ModDailyLuck`，`PageToolsTest.Jrrp()` 统一通过它生成提示内容。
- 宣传片相关全部配置、文案、素材与版本内容永久锁定（只读 + 拒绝写入 / 删除 + 哈希锁定清单与校验脚本），不再更新。
- 离线测试 `test6` 9 项断言全部通过。

交付物：`dist/PCL+ 1.13.2.exe`（23.72 MB，SHA-256 `83727819437d5ad525d62492d5b66f89dd2442f08d2eb92b48f6de596890d559`）；`sources/PCL+ 1.13.2-source.zip`（4599.1 KB，SHA-256 `57c9f00f9eab0da70edd7ef47724fe88749b24e5b1432daf9b280474719ee90f`）。

## v1.13.1（2026-12-31） — 稳定性与边界修复

- 种子地图：非主世界查询史莱姆区块立即返回；结构枚举按位掩码过滤维度，末地城仅外岛。
- 基岩版检测与 Java 安装包验证：超时终止进程后等待异步输出读取任务结束。
- 配方 / 回放 / 模组依赖图 / 蓝图兼容性：jar / zip 元数据条目限制大小（配方 16 MB，其余 4 MB），超大条目跳过。
- 回放库扫描目录枚举失败不再中断整体扫描；NBT 写回失败清理 `.pcltmp` 并保留原文件；截图背景文件名清理末尾点与空格。
- 离线测试 `test5` 28 项断言全部通过。

交付物：`dist/PCL+ 1.13.1.exe`（23.72 MB，SHA-256 `f58c1cc74dc3f14255b3039e39948a7d7929a0fa04bb470d3dd2090b237d647e`）；`sources/PCL+ 1.13.1-source.zip`（4597.8 KB，SHA-256 `df07fa1650182d3e64edefe2e3e888dde18364aa6ab47bad57be25849129ea8a`）。

## v1.13.0（2026-12-28） — 启动器一键更新

- 新增启动器内「一键更新」：点击后自动完成版本检查、下载、完整性校验、备份替换并重启生效；默认更新源为公开免费的 GitHub Releases API（`https://api.github.com/repos/Heliumqwq/PCL-Plus/releases/latest`），可在「设置 → 更新」配置为任意远程地址或自托管 JSON 清单，拒绝本机回环地址与占位地址。
- 支持进度显示与取消、网络与校验失败自动重试 3 次、SHA-256（常量时间比较）、大小与 PE 头校验；缺失校验值的更新源会中止安装。
- 安全替换与回滚：替换前暂存并校验哈希、备份 `.bak` 后原子替换并复核目标哈希；新版本启动后观察 5 秒，异常退出自动恢复旧版本并弹窗说明原因；`update_failed` 明确提示失败原因。
- 移除原先全部指向 `127.0.0.1` 的更新源与 Mirror 酱付费 CDK 依赖，启动器自动更新与一键更新共用同一更新源。
- 离线测试 `test4` 53 项断言全部通过（含真实 GitHub 更新源联网检查）；发布成品 `update` 模式端到端替换测试通过。

交付物：`dist/PCL+ 1.13.0.exe`（23.71 MB，SHA-256 `44c1a9ae235ecec50e431bcf4e1db5251afbd7afbe65e0dae6e86eddedccbc0a`）；`sources/PCL+ 1.13.0-source.zip`（4595.4 KB，SHA-256 `db5da71801ae81c979fbdf0eec8cbc61071ce1b2a1f54d6dbf679adca21fcdd7`）。

## v1.12.4（2026-12-28） — 工具页、连点器、配方与迁移修复

- 布局预设切换后若当前工具页被隐藏，自动选中首个可见工具页。
- 鼠标连点器：停止时不再因阻塞注入或释放等待事件而崩溃，回调内自停不再卡死，频率 1–50 次/秒限制，F8 热键不重复挂钩并忽略按住自动重复。
- 皮肤编辑器清空画布后标记未保存；配方缓存按实例隔离，切换实例丢弃旧结果并自动重试；启动器迁移支持直接选择 Prism Launcher / MultiMC 数据根目录并清理保留设备名与结尾点/空格；衣柜与披风库保存索引后再清理旧文件、仅加载库内披风、先释放源图句柄并原子写索引；批量导入期间锁定更改目录按钮。
- 离线测试 `test3` 37 项断言全部通过。

交付物：`dist/PCL+ 1.12.4.exe`（23.67 MB，SHA-256 `10930e2f505a1a933630bfd8cf06548b169700dbaf3e08ced4b20eb96bafc390`）；`sources/PCL+ 1.12.4-source.zip`（4579.7 KB，SHA-256 `1fab9010651d820d81d8e5bffc7f18029975e1256a9f06aea0b186b45492740f`）。

## v1.12.3（2026-12-28） — AI / MCP / 诊断稳定性修复

- AI 助手：请求体只保留一个 `stream` 字段（Ollama 分支写 `stream:false`）、配置/历史原子写并清理临时文件、脱敏兼容正斜杠与 macOS `/Users` 路径、兼容无 `message` 的错误对象、点击停止后不弹错误。
- MCP 与诊断：`launcher_status` 动态返回当前选中实例、每个客户端独立取消源与 15 秒超时、结果安全 JSON 转义、启动失败清理监听器；诊断日志支持共享读、大文件截取跳过不完整 UTF-8、单文件失败只记警告不再拖垮整包。
- 离线测试 `test2` 22 项断言全部通过。

交付物：`dist/PCL+ 1.12.3.exe`（23.67 MB，SHA-256 `141c71802d5c628125cc89f1e60c4498b5708938d4bbd102094e18feee5f088f`）；`sources/PCL+ 1.12.3-source.zip`（4576.4 KB，SHA-256 `8b2d59bcb552b745032f129107795780a52007149545e48be10285363251a6a1`）。

## v1.12.2（2026-12-28） — 解析与插件安全加固

- NBT / Litematic / Schematic / 存档预览：限制递归深度与数组/压缩数据体积，区域坐标与扇区偏移改用 `long` 防溢出，拒绝负长度、未知标签类型、截断数据与异常列表类型。
- 插件系统：严格校验 http/https 链接，清单/索引/图标/插件限流读取，跳过符号链接/隐藏/系统项并忽略不可访问目录，图标缓存键包含来源大小与修改时间，插件源保存原子写、下载流式限流与增量 SHA-256。
- 离线测试 `test1` 15 项断言全部通过。

交付物：`dist/PCL+ 1.12.2.exe`（23.66 MB，SHA-256 `f2f5cf5e3bd3089134807607810f0648574b8aecfb89a1361249517a9d317bb9`）；`sources/PCL+ 1.12.2-source.zip`（4573.2 KB，SHA-256 `db74c76b63f15951c5ae66a608e301f799c91f28e317af66d0ce8bbed08d1d40`）。

## v1.12.1（2026-12-27） — 鼠标连点器

- 新增鼠标连点器（工具 → 其他 → 鼠标连点器）：频率每秒 1–50 次、左键 / 右键可选、点击计数与运行时长、开始 / 停止 / 清零。
- 使用 `user32.dll` 的 `mouse_event` 发送真实鼠标事件，不模拟键盘、不读写文件、不联网；支持 F8 全局热键在游戏内开始 / 停止。
- 新增 `Modules/ModAutoClicker.cs` 与 `PageToolsClicker`，离线测试 13 项断言全部通过；彩蛋按钮在部分系统上打不开浏览器的问题已修复。

交付物：`dist/PCL+ 1.12.1.exe`（23.65 MB，SHA-256 `dc0edfeff3c396f91774cde0cb5c7f8df02a83b78bc94de2f6113614f0134298`）；`sources/PCL+ 1.12.1-source.zip`（4559.2 KB，SHA-256 `270fc8b209fd40c9ab1f0d3f968dfed6097d9e63b02a5c383ddb559360a141f8`）。

## v1.12.0（2026-12-27） — 界面布局预设与工具页分类重组

- 工具左栏按用途重组为 7 个分类：联机、游戏与实例、建造与探索、创作与皮肤、模组与日志、AI 与扩展、其他；空分类自动折叠。
- 新增五种界面布局预设：简洁（9 项）、标准（默认，20 项）、完整（25 项）、创作者（16 项）、模组与整合包玩家（17 项），只控制可见项，不删除任何功能或配置。
- 设置页新增「界面布局预设」卡片，切换即时生效；`PageToolsLeft.ApplyLayout()` 统一按预设 / 功能隐藏 / 临时全部显示计算可见项，切换预设后自动落到可见入口。
- 新增 `Modules/ModLayoutPresets.cs`，离线测试 15 项断言全部通过。

交付物：`dist/PCL+ 1.12.0.exe`（23.64 MB，SHA-256 `bef39f2c15620d231cdd318fb4170ded5e2e411f40a989b07a19928df601fe62`）；`sources/PCL+ 1.12.0-source.zip`（4552.9 KB，SHA-256 `dd3ba85386e290928176f23911ed6c8d8e3fed0d0896500c6f8cfe1b4701090e`）。

## v1.11.4（2026-12-27） — 基岩版启动

- 功能：基岩版启动：ModBedrockLauncher.cs（应用包检测、ParsePackages、AUMID/AppsFolder、商店 URI、worlds 路径）+ PageToolsBedrock；真实检测到本机基岩版 1.26.2101.0；测试 14 项。
- 各版本独立编译/单文件发布/源码快照 1.11.0–1.11.4 与 README/SHA-256；四语言更新说明已追加。

交付物：`dist/PCL+ 1.11.4.exe`（23.63 MB，SHA-256 `5147d1c4aa0cdc06c4e8453f110c1045781aaaf9503c6a3a2a8a9c8fbd17f937`）；`sources/PCL+ 1.11.4-source.zip`（4541.7 KB，SHA-256 `337c78bb8e057d7cccd312c2d67962ef077fbeaa010957695e002133641c016e`）。

## v1.11.3（2026-12-27） — 运行监控

- 功能：运行监控：ModInstanceMonitor.cs（CPU 归一化/内存/线程/句柄/峰值/报告）+ PageToolsMonitor（每秒采样、日志 WARN/ERROR 统计）；测试 10 项。

交付物：`dist/PCL+ 1.11.3.exe`（23.61 MB，SHA-256 `a4981c6d1e8ed21f69873e0fd408cb459361652bfea407dadbe56af7dbcfd460`）；`sources/PCL+ 1.11.3-source.zip`（4534.3 KB，SHA-256 `84fe0e58be3210dea8f3ab67be2e5bb91f269df8407f167983965b20b0d01aaa`）。

## v1.11.2（2026-12-27） — MCP 服务

- 功能：MCP 服务：ModMcpServer.cs（JSON-RPC initialize/tools/list/tools/call、6 只读工具、脱敏、TcpListener 仅 127.0.0.1、Bearer、512KB 限制）+ PageToolsMcp；测试 28 项。

交付物：`dist/PCL+ 1.11.2.exe`（23.59 MB，SHA-256 `a4caf48947c18de3bcb036d7b126f390ee7c01241c388a6de7f6f069fc4eb6a0`）；`sources/PCL+ 1.11.2-source.zip`（4527.1 KB，SHA-256 `a55e11e79f57b94e0816de2a156f9a9d8a66ba9d491882800cb380464be581a9`）。

## v1.11.1（2026-12-27） — AI 助手

- 功能：AI 助手：ModAiAssistant.cs（Ollama/OpenAI 兼容请求与解析、脱敏、实例上下文、配置/历史原子存取）+ PageToolsAi；测试 mock 全部通过。

交付物：`dist/PCL+ 1.11.1.exe`（23.55 MB，SHA-256 `788ea368133ac1f9a9ef88e0cab2ce6cea52fe80bb4984fa7251d6032195ad85`）；`sources/PCL+ 1.11.1-source.zip`（4513.8 KB，SHA-256 `090716fd22b8bee071cb6f94fbf43af0c25456a7ad4365a0adb96ba2a8267d3d`）。

## v1.11.0（2026-12-27） — 皮肤编辑

- 功能：皮肤编辑：ModSkinEditor.cs（64×64 RGBA 画布、画笔/橡皮/油漆桶/吸管、Bresenham、撤销重做上限 60、PNG 原子保存、64×32 近似扩展、部件参考框）+ PageToolsSkinEditor（512 画布、24 色板/HEX、3D 预览、保存衣柜/应用离线账号）；测试 25 项。

交付物：`dist/PCL+ 1.11.0.exe`（23.52 MB，SHA-256 `9cb2d18b1b958a61e65bd01fa4dc2497a01615e4df4c1ee426dd44b893eefcf4`）；`sources/PCL+ 1.11.0-source.zip`（4502.1 KB，SHA-256 `c454cab7f5ee45f49280ae5562335e8f2bfabb7a3e5d9a0c1f998ebcf7e2ad2f`）。

## v1.10.2（2026-12-27） — 启动器迁移

- 新增 `Modules/ModLauncherImport.cs`：自动探测 Prism/MultiMC/HMCL/.minecraft 目录；扫描 versions、instances（HMCL）与 Prism/MultiMC 实例，识别版本与 Fabric/Quilt/Forge/NeoForge/OptiFine 加载器，统计体积文件数；导入时安全复制（跳过 libraries/assets/cache/webcache/.git）、重名 -imported/-imported2、名称清洗截断、版本 json/jar 重命名并修正 id、最多 64 字符、失败清理半成品、源目录只读不动。
- 新增 `PageToolsImport`（工具 → 启动器迁移，SubType 21）：扫描/添加目录/恢复自动探测/导入所选，导入后强制重载实例列表。
- 离线测试 28 项全通过（发现/过滤当前实例/体积/导入/重名/JSON id/跳过 libraries/源保留/空目录/拒绝当前目录/默认目录）。
- 发布 `dist/PCL+ 1.10.2.exe`，源码快照 `sources/PCL+ 1.10.2-source.zip`。

交付物：`dist/PCL+ 1.10.2.exe`（23.49 MB，SHA-256 `19a48198f722f08808d527d04aa09a650e53317ff5d0df2f490d01fc989e74b7`）；`sources/PCL+ 1.10.2-source.zip`（4489.2 KB，SHA-256 `3a4e5338143018ae26651dae1c3c30818fd5557828658c11bc31ea0a774d2130`）。

## v1.10.1（2026-12-27） — 配方查询

- 新增 `Modules/ModRecipe.cs`：离线解析实例 mods 与客户端 jar 的 data/*/recipe(s)/*.json（有序/无序合成、熔炼/高炉/烟熏/营火、切石、锻造）、tags/item(s)（嵌套标签递归循环保护）、assets/*/lang/zh_cn.json（item./block. 名称，mod 优先）。
- 新增 `PageToolsRecipe`（工具 → 配方查询，SubType 20）：中文名或 ID 搜索产物配方、列出材料与来源、选择产物展开合成树（按产出数量向上取整、拆解型配方跳过、循环/深度保护）、汇总基础材料；后台加载、可重新读取。
- 离线测试：合成/无序/熔炼/标签嵌套/模组覆盖名称/模组配方/搜索/合成树数量(钻石×3、原木×1)/深度限制/循环/空输入/实例 jar 收集 全部通过。
- 发布 `dist/PCL+ 1.10.1.exe`，源码快照 `sources/PCL+ 1.10.1-source.zip`。

交付物：`dist/PCL+ 1.10.1.exe`（23.46 MB，SHA-256 `40fd1acc38b22e02940861e52d7e92663aabecb1e782440282389bfadc147a00`）；`sources/PCL+ 1.10.1-source.zip`（4478.5 KB，SHA-256 `98e3b3f036b152670ed121f3b4d809b31812679d2fd4a6773083e8724203b890`）。

## v1.10.0（2026-12-27） — 截图设为启动器背景

- 新增 `Modules/ModScreenshotBackground.cs`：安全复制截图到 PCL\Pictures（Shot_ 前缀、重名自动追加 _2/_3、扩展名与大小校验、文件名清洗与 48 字符截断），不移动/删除原图。
- `PageInstanceScreenshot` 截图卡片新增「设为背景」按钮：复制后调用现有 `PageSetupUI.BackgroundRefresh` 并立即把背景切到该图，同步加入背景池。
- 测试：复制内容一致、原图保留、连续重名 _2/_3、长文件名截断、非图片/不存在/空文件拒绝均通过。
- 发布 `dist/PCL+ 1.10.0.exe`，源码快照 `sources/PCL+ 1.10.0-source.zip`；更新 sources/README.md 清单（1.9.6–1.10.0）。

交付物：`dist/PCL+ 1.10.0.exe`（23.43 MB，SHA-256 `8db8dc69a61e65fc2c804a835c7948227688053026bc9e4a0360372269c4fed6`）；`sources/PCL+ 1.10.0-source.zip`（4450.1 KB，SHA-256 `7cea67e8393fde3c01569d58ccddfbff636e8a2aca25dccfe38c0e5a05ec9337`）。

## v1.9.9（2026-12-27） — 投影蓝图兼容性检查

- 新增 `Modules/ModSchematicCompat.cs`：读取投影调色板方块命名空间（去状态属性），扫描当前实例 mods jar 的 fabric/ Quilt id、Forge/NeoForge modId、assets/data 命名空间（忽略 .disabled），报告已匹配/缺失命名空间、方块数/种类与代表方块。修复分组值元组计数未写回 Bug。
- `PageToolsSchematic` 新增「蓝图兼容性检查」按钮与报告区，异步检查当前实例。
- 测试：合成 .schem 含 minecraft/create/jei/othermod/disabled 方块，伪 jar 提供 create(fabric)、jei(Forge mods.toml)、disabled.jar.disabled；匹配/缺失、数量/种类、属性剥离、无实例、空 mods 全部通过。
- 发布 `dist/PCL+ 1.9.9.exe`，源码快照 `sources/PCL+ 1.9.9-source.zip`。

交付物：`dist/PCL+ 1.9.9.exe`（23.43 MB，SHA-256 `578f97f88bd61a2d7060aeb73670438a9f1692ea1ff1cc4658471324e4a62806`）；`sources/PCL+ 1.9.9-source.zip`（4447.7 KB，SHA-256 `d0147ad9627f95f37a3f707b733c2958d747bf93948b4730c0d8c951f02cc386`）。

## v1.9.8（2026-12-27） — 脱敏诊断包

- 新增 `Modules/ModDiagnostics.cs`：收集启动器日志（PCL\Log 最近 5 个）、实例 logs/latest.log、最近 3 个 crash-reports、可选 options.txt、模组/资源包/光影/存档/配置文件名清单、环境概要，打包 zip 到 PCL\Diagnostics；脱敏用户目录、启动器路径、账号/系统用户名、邮箱、IPv4（保留 127.0.0.1/0.0.0.0）、Bearer/accessToken/password 等密钥字段、GUID，并统计替换数量。
- 新增 `PageToolsDiag`（工具 → 诊断包，SubType 19，lucide/file-archive）：当前实例信息、包含 options 开关、生成导出、打开目录、复制摘要。
- 测试：伪日志含用户名/邮箱/IP/路径/token/password/GUID，导出 zip 后全部敏感串无残留、占位符与计数正确，本地 IP 保留，crash 仅取 3 份，无实例情况正常返回。
- 发布 `dist/PCL+ 1.9.8.exe`，源码快照 `sources/PCL+ 1.9.8-source.zip`。

交付物：`dist/PCL+ 1.9.8.exe`（23.41 MB，SHA-256 `04ab02e7fabd04ae03830cf000f1d057c7459ff0e4ba0657c233729d3e8f0913`）；`sources/PCL+ 1.9.8-source.zip`（4442.1 KB，SHA-256 `d61f604a3dd932349dea48685d67fa4fef7059d2c46aa5368e342e8de5e0470f`）。

## v1.9.7（2026-12-27） — 模组依赖导图拖动交互

- `PageToolsModMap`：节点与中心卡片可按住拖动（3px 阈值，避免点击抖动误触），松开保留位置；节点角标随之移动；所有连线绑定源/目标节点 Border，拖动时按当前相对位置动态选取连接边并实时重算贝塞尔曲线；空白区域按住拖动平移 ScrollViewer 视图；节点/空白拖动均设 Handled 阻止冒泡，不改变依赖关系、不误触点击或选中；`_BuildMindMap` 重建时为节点先建映射、连线插至最底层保持 z 序，并清理交互状态。
- 编译与单文件发布通过（1.9.6 成品仅含皮肤修复；1.9.7 含拖动交互）。

交付物：`dist/PCL+ 1.9.7.exe`（23.39 MB，SHA-256 `9d80afbb73d119d960be9632433c9a9fd521657da2d86ccc14b7d655221fee7c`）；`sources/PCL+ 1.9.7-source.zip`（4433.7 KB，SHA-256 `5d67875d0c945735fbf5aeab01a2e658e1659207b18305d9e9b11be325e6d2a9`）。

## v1.9.6（2026-12-27） — 皮肤预览全面修复

- 根因：预览相机原为水平 FOV 35° 透视相机，在 1000×380 预览框里模型被放大约 2.7 倍并上下严重裁切；WPF 3D 双线性纹理采样导致放大后发虚；部位坐标整体偏下 2 单位（身体/手臂中心 16→应为 18，腿中心 4→应为 6，模型应为 y=0..32 中心 16），脖子处出现空洞；各部位底面 UV 误用侧边区域；Alex 细臂使用 4 像素宽 UV、`DetectSlim` 判定点错误；披风尺寸/位置错误（应为 10×16 自 y=24 垂至 y=8），纹理裁剪误用 (8,4,48,24)。
- `ModPlayerRender`：改为正交取景所需的规范模型坐标；修正所有部位 top/bottom/各面 UV；新增纤细致 UV（3 像素宽前/后/顶/底）；纹理最近邻预放大 16×（64→1024）再交 WPF 3D；第二层皮肤改为按规范膨胀（头 0.5、其余 0.25）的真实透明 3D 外层；披风修正为 10×16、向后微倾 10.8°、自动识别标准 (0,0,10,16) 与旧内置预设 (8,4,48,24) 布局；`DetectSlim` 使用 4 个固定透明像素点；默认回退皮肤改为 64×64。
- `PageToolsWardrobe`：XAML 换 `OrthographicCamera` + EdgeMode=Aliased、匹配光照；代码新增 `_UpdateCamera` 按预览区宽高比自适应（可见高 38，保底宽 20），随 SizeChanged/Loaded/重置刷新；皮肤/披风分别容错，坏文件回退默认 Steve / 无披风；自动体型检测释放临时位图并抑制重复渲染。
- 离线验证：DetectSlim(Steve=False, Alex=True, 旧64×32=False)；渲染 Steve/Alex/旧皮肤/带帽外套第二层/标准披风/旧预设披风/宽窄两种预览框，像素锐利、居中完整无裁切、外层与披风方向位置正确。

交付物：`dist/PCL+ 1.9.6.exe`（23.38 MB，SHA-256 `12f585dc8525888c198bf410bac526daee4169375a61471e54b09c62ba395d15`）；`sources/PCL+ 1.9.6-source.zip`（4431.1 KB，SHA-256 `d680f8b905c8c97b05f9ce3d30176804450a5af45da87421e24f4b2e154a4562`）。

## v1.9.5（2026-12-27） — 圣诞帽界面展示（仅 12/24、12/25）

- 新增 `Modules/ModChristmasHat.cs`：`IsActiveOn(DateTime)` 仅 12 月 24、25 日返回 true；32×16 像素风圣诞帽 DrawingImage（红帽身、白绒边带浅灰描边、白绒球，最近邻缩放），提供 CreateOverlay()。纯 UI 资源，不读写任何文件。
- `MySkin.xaml/.cs`：新增 `ImgChristmasHat` 叠加 Image（默认 Collapsed，IsHitTestVisible=False），构造/Loaded/Load 时按日期刷新 Visibility；未改动 ImgBack/ImgFore、completeHead 缓存生成、保存皮肤或档案逻辑。
- `MyListItem.xaml.cs`：仅当 Logo 为 `Cache\Skin\Head` 且日期命中时，向头像 Canvas 叠加圣诞帽子 Image（SizeChanged 跟随尺寸），不改动缓存文件。
- 离线验证：日期判断 12/23 False、12/24 True、12/25 True、12/26 False、其他日期 False；用内置官方 Steve 皮肤复现启动页头像布局并渲染，圣诞帽位置与像素风格正确。
- 编译与单文件发布通过；因用户正在运行 PCL2 CE（PID 3036），未强行拉起新实例冒烟。
- 发布 `dist/PCL+ 1.9.5.exe`。

交付物：`dist/PCL+ 1.9.5.exe`（23.38 MB，SHA-256 `a47f9b1eafd2c5504461c46f4f0d53958755936e5cd7f14477a9c33195b31423`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.9.4（2026-12-27） — 滚轮区域缩放

- 滚轮区域缩放：`MyScrollViewer` 新增附加属性 `IgnoreMouseWheel`，页面级滚动容器跳过标记区域；种子页 `PanMap` 改用 `PreviewMouseWheel` 缩放，依赖图区域按 0.4–2.5 倍缩放导图并阻止页面滚动；离开区域恢复正常页面滚动。
- 四语言版本说明已补登本轮特性。
- 验证：各版本编译、单文件发布通过；静态校验 255 个按钮全部符合标准、彩蛋文案与地址正确、旋转按钮已删除、滚轮豁免标记 2 处。冒烟测试因用户正在运行 PCL2 CE（PID 3036，单实例共享）未独立启动，未干扰该进程。

交付物：`dist/PCL+ 1.9.4.exe`（23.37 MB，SHA-256 `78ee8f36ced3f06a94b617f756ae5b414a0948ad188c7c7247a87510793f6158`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.9.3（2026-12-27） — 联网调研后的改进

- 联网调研后的改进（参考 HMCL / PCL2 CE / Prism / Modrinth App / Axolotl / MultiMC）：
  - 规避 PCL CE #3809：CurseForge 32 位指纹匹配新增文件长度与 SHA1 双重校验，防止本地模组被误识别替换。
  - 皮肤衣柜：新增 `ModPlayerRender.DetectSlim` 自动检测 Alex/Steve 体型，上传后即时刷新预览；预览区支持拖放 PNG 导入。
  - 依赖图：新增节点搜索框，高亮匹配节点并滚动定位。
  - 种子页：新增「在 Chunk Base 打开」按钮，携带当前种子、维度与坐标。

交付物：`dist/PCL+ 1.9.3.exe`（23.37 MB，SHA-256 `296f5f4d0be4af771890b5e2d95d49319ea28de826b2cdd906cbd44f6388e701`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.9.2（2026-12-27） — 按钮与皮肤预览清理

- 按钮与皮肤预览清理：255 个新增按钮统一为原版常规规格 `Height=35 / MinWidth=140 / Padding=13,0`（含动态按钮），移除固定 Width 避免异常拉伸；删除皮肤衣柜的「向左转」「向右转」按钮及事件处理器，清理多余 WrapPanel 占位。

交付物：`dist/PCL+ 1.9.2.exe`（23.37 MB，SHA-256 `577e7e1285f3c542162c2b030ad10282e79fd711c21babbdccb313b80a412206`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.9.1（2026-12-27） — 第二个彩蛋

- 第二个彩蛋：设置→关于→百宝箱新增「千万别点加入一个彩蛋」按钮，点击用 `ModBase.OpenWebsite` 以默认浏览器打开 `https://www.bilibili.com/zh-Hans/video/BV1Vqpj6aE9y/`，不替换或拦截。

交付物：`dist/PCL+ 1.9.1.exe`（23.37 MB，SHA-256 `33d9480bf56b6935f9223946d40fb13239f4b0d168c6a57c35e7ecf0cef8d2cb`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.9.0（2026-12-27） — 10 月 20 日彩蛋

- 10 月 20 日彩蛋：新增 `Modules/Minecraft/ModOctober20EasterEgg.cs`；当天版本页不请求版本列表、隐藏全部 MC 版本卡片，仅显示红色主题空状态卡片（红色文案「今天是10月20日......」）；`McInstallLoader` 当天返回空操作加载器，禁用 MC 本体下载，整合包其余文件（解压/overrides/Mods）照常获取。

交付物：`dist/PCL+ 1.9.0.exe`（23.37 MB，SHA-256 `6fc1d8790fd7667468df5ac258caee84b3becd2dc68de7e64f8c431ff4a22efc`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.8.9（2026-12-21） — 披风管理并入皮肤衣柜

- 删除独立「披风」分类：移除 `PageToolsCape.xaml/.cs`、`FormMain.PageSubType.ToolsCape`、`ModMain.frmToolsCape`、左栏 `ItemCape` 与对应 switch 分支；登录页离线账号「修改披风」改为跳转皮肤衣柜。
- 衣柜页新增「披风库」卡片：官方风格预设按钮组（动态生成）、上传自定义披风、披风库列表（预览/应用/删除）、账号披风状态与清除按钮；选中披风立即同步到搭配编辑区（`_capePath`）与 3D 预览，可直接保存为搭配或应用到离线账号。
- 状态联动：载入账号当前形象、从文件选择披风、移除披风、应用/删除后均同步 `LabCapeStatus` 与预览。
- 后端 `ModCapeLibrary` 保留并继续复用（预设生成、上传校验、按账号保存、清除、元数据回退）。
- 冒烟测试：1.8.9 标题 PCL+、Responding=True，日志无新增异常。
- 发布 `dist/PCL+ 1.8.9.exe`。

交付物：`dist/PCL+ 1.8.9.exe`（23.37 MB，SHA-256 `599582b2bb09ba686c94c06f7da14d66554d7c68bc54a08801a7cf26df1b83bb`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.8.8（2026-12-21） — 官方 Steve 默认皮肤 + 3D 预览修复 + 按钮规格回归原版

- 默认皮肤：直接使用项目内置官方 `Images/Skins/Steve.png`（64×64，已作为 Resource 打包），新增 `ModPlayerRender.DefaultSkinPath` 与 `LoadDefaultSkin()`（资源缺失时回退程序生成皮肤）；衣柜与披风页默认预览改用该皮肤，未设置账号皮肤时也以 Steve 作为保存搭配的默认源。
- 3D 预览关键修复：左腿第二层 UV 原误用纹理左上 (0,0)-(16,16)（该区域实际是头部内容），导致官方 Steve 腿部出现头发/肤色像素；按权威布局更正为 (0,48)-(16,64)、正面 (4,52)，官方 Steve 现正确显示蓝紫裤与黑鞋。
- 64×32 旧皮肤：左右肢体此前同向，现按 Minecraft 规范对左臂/左腿做水平镜像（AppendQuad 支持 mirrorU）。
- 按钮规格：实测原版 `MyButton` 无固定高度（FontSize 13 + 1px 边框 → 约 18.5px），宽度为 MinWidth=140 + Padding=13,0；移除全部新增页面按钮的 `Height="35"`（15 个 XAML + 5 处动态按钮 + 资源多选栏），统一为原版写法，避免高度参差。
- 离线验证：方向性纹理（每面左白右黑）渲染正面/背面/左/右/顶/底均方向正确；64×64 皮肤六面正确；64×32 旧皮肤左右肢体已镜像；官方 Steve 渲染脸部、眼睛、胡子、青色上衣、肤色手臂、蓝裤、黑鞋全部正确。
- 发布 `dist/PCL+ 1.8.8.exe`。

交付物：`dist/PCL+ 1.8.8.exe`（23.37 MB，SHA-256 `178b6892f0c0e362db1eceb6de32ea70db928702d28d15082f6e64af78769e8b`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.8.7（2026-12-20） — 皮肤预览全面修复

- ModPlayerRender：修复第二层 Alpha 合成（base 透明 + overlay 不透明时现在正确可见）；Build 释放合成 Bitmap；移除身体 BackMaterial 避免内部面外露；披风顶点顺序改为背后视角左下→右下→右上→左上，修正上下颠倒；所有面按外部视角统一 UV，移除不可靠的 brush.Transform 镜像。
- 3D 视图：Viewport3D 无 Background 属性，改由外层 Border 提供透明命中区域与鼠标事件；补 LostMouseCapture、左键守卫、Unloaded 释放鼠标捕获；NearestNeighbor 保持像素风。
- ModCapeLibrary：Apply 同源/同路径不再 File.Copy 抛异常；GetActive 保留 BuiltIn/IsPreset 元数据，JSON 损坏时回退加载图片；预设画笔/钢笔及时释放；Halloween id 统一小写；彩虹条纹边界修正。
- ModWardrobe：计算属性加 JsonIgnore；索引改为 .pcltmp + File.Replace 原子保存；ApplyToProfile 同路径安全复制；新增 UpdateFiles 真正更新皮肤/披风文件并清理旧副本。
- 披风页：刷新时清理旧披风位图；上传后自动选中新披风；皮肤校验复用统一逻辑；删除/清除增加二次确认；Unloaded 释放位图与鼠标捕获。
- 衣柜页：载入编辑会同时载入皮肤/披风与预览；更新选中搭配调用 UpdateFiles；保存/更新后同步编辑路径；应用后刷新登录页皮肤预览；删除增加确认；模型切换实时刷新；新增刷新按钮；Unloaded 释放资源。
- 四语言版本说明补充皮肤预览修复条目。
- 综合离线回归：透明第二层合成 A=128 正确；披风重复应用同路径成功；衣柜更新文件/清披风/再次更新成功且 JSON 不含计算属性；同路径应用皮肤成功；RenderTargetBitmap 六面渲染验证正面头红/身蓝/双臂绿黄/双腿品红青、背面披风、侧面与顶面均正常。
- 冒烟测试：1.8.7 标题 PCL+、Responding=True，无新增异常。
- 发布 `dist/PCL+ 1.8.7.exe`。

交付物：`dist/PCL+ 1.8.7.exe`（23.37 MB，SHA-256 `5f39fa6efe9555b3f2a14eb83c30c1c3596016517b9fbf97c8c2e4301f951ac8`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.8.6（2026-12-20） — 3D 皮肤预览纹理错乱修复

- 根因：ModPlayerRender 把各部位 UV 作为局部 TextureCoordinates（如 8/64）传给单个共用 ImageBrush，WPF 3D 会把 brush 整张图拉伸到 quad 的 UV 0..1 空间，导致局部 UV 只显示整图的一小条，脸贴到腿上、纹理严重错乱；另 legacy 64×32 皮肤误用 64×64 的左臂/左腿 UV（y=48..64 超出纹理高度）。
- 修复：改为每个面独立 MeshGeometry3D + DiffuseMaterial + ImageBrush.Viewbox（按像素矩形 RelativeToBoundingBox 裁剪对应区域），quad 顶点 UV 固定 0..1；背面/披风用 brush.Transform 镜像；64×32 皮肤左臂/左腿复用右臂/右腿部位。
- 离线渲染验证（/tmp/render3d，使用 RenderTargetBitmap 真机渲染）：色带纹理下头部正面采样第 1 行橙、身体采样第 2–3 行（正确）；头正面红色标记皮肤仅头部变红、其余绿色；默认皮肤头发/眼睛/上衣/裤子位置正确；背面视角后脑勺棕色、身体蓝色正确；披风背面显示红色 M 图案。确认纹理错乱已消除。
- 发布 `dist/PCL+ 1.8.6.exe`。

交付物：`dist/PCL+ 1.8.6.exe`（23.37 MB，SHA-256 `db50064656acd4e9f0063fc95213265f01faccbdd0c4e5f5806c5e1324c7be16`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.8.5（2026-12-20） — 皮肤衣柜

- 新增 `Modules/Minecraft/ModWardrobe.cs`：多套皮肤/披风搭配保存到 `PCL\Wardrobe`（Skins/Capes + outfits.json），支持新增、更新、删除、校验、一键应用到离线账号（写 CustomSkin/CustomCape）。
- 新增 `PageToolsWardrobe`（工具→皮肤衣柜，SubType 18，lucide/shirt）：搭配编辑（名称、Steve/Alex 体型、皮肤/披风文件）、预览、保存、更新选中、应用当前文件、载入账号当前形象；搭配列表（预览/应用/载入编辑/删除）；复用 ModPlayerRender 的原生 3D 拖动旋转预览。
- 四语言版本说明补充 1.8.4 披风与 1.8.5 皮肤衣柜。
- 离线验证：新增搭配复制皮肤/披风文件成功，列表读取 1 项且 Alex/含披风标记正确；改名更新成功；应用到测试 UUID 后 CustomSkin 与 CustomCape 文件均存在；删除后列表为空。
- 冒烟测试：1.8.5 主窗口标题 PCL+、Responding=True；启动日志无新增 UI 异常（仅既定 127.0.0.1 更新源与实例 JSON 检查提示）。
- 发布 `dist/PCL+ 1.8.5.exe`。

交付物：`dist/PCL+ 1.8.5.exe`（23.37 MB，SHA-256 `2d2ae94fdb7cd30cee9a57f8e1b86c4f6e96363202a3d659e53d4eb2f757d542`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.8.4（2026-12-20） — 离线账号披风

- 新增 `Modules/Minecraft/ModCapeLibrary.cs`：7 款内置官方风格预设（本地像素绘制，无第三方素材）、自定义 PNG 上传校验（64×32 / 64×64、≤512 KB）、披风库 JSON 索引、删除自定义项、按离线档案 UUID 保存到 `PCL\CustomCape\<uuid>.png`（含 json 元数据），支持清除。
- 新增 `Modules/Minecraft/ModPlayerRender.cs`：原生 WPF Viewport3D 玩家模型；按 Minecraft 皮肤 UV 布局映射头/身/双臂/双腿 6 面；64×64 第二层按 Alpha 预混合进基础纹理避免透明遮挡；披风独立平面贴图；提供默认 Steve 皮肤与 BitmapSource 转换。
- 新增 `PageToolsCape`（工具→披风，SubType 17，lucide/flag）：预设与披风库列表、预览/应用/删除、上传、清除、本地皮肤选择、3D 拖动旋转（按钮左转/右转/复位）。
- 修改 `PageLoginProfileSkin` 的离线账号「修改披风」入口：原提示不支持改为跳转披风页。
- 离线验证：7 个预设均为 64×32 有效 PNG；错误尺寸被拒绝，自定义 64×64 上传成功；应用到测试 UUID 后 GetActive 正确；3D 模型含身体 144 顶点/72 三角形与披风 4 顶点/2 三角形，Alex 细臂模型正常构造。
- 发布 `dist/PCL+ 1.8.4.exe`。

交付物：`dist/PCL+ 1.8.4.exe`（23.34 MB，SHA-256 `66eb0bdf6ebb0fbdf877efafee23920d2cbe4a869b861c4199e676a025710549`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.8.3（2026-12-20） — Minecraft 文字生成

- 新增 `Modules/ModTextGenerator.cs`：按 Unicode 码点切分，可见字符等距线性插值多色标渐变（空白不消耗色标）；原版 1.16+ 十六进制 / 简写 / & 插件码 / 经典 16 色 / JSON 文本组件五种输出；加粗、斜体、下划线、删除线、混乱格式；字符间距；原版阴影色计算。
- 新增 `PageToolsTextGen`（工具→文字生成，SubType 16，lucide/sparkles）：多行输入、起始/中点/结束色与色块、6 套预设与随机配色、输出语法与间距、格式开关、原生 WPF 彩色预览（含阴影）、结果框、复制代码/纯文本/清空，输入变化即时刷新。交互参考美西螈启动器「渐变文字」文档并做增强。
- 四语言 `Update.CommunityNotice.Body` 补充 1.7.2–1.8.3 的新特性说明（含 Java 管理与文字生成）。
- 离线验证：#f0a/6 位颜色解析、错误颜色拒绝；红→白两色渐变按可见字符插值，空格与换行不消耗色标；五种输出语法与代理对 🦎 均正确；JSON 转义与间距正确；经典色量化合理；阴影色 #FF0000→#800000、#808080→#202020。
- 冒烟测试：1.8.3 主窗口标题 PCL+、Responding=True；日志仅有既定 127.0.0.1 更新源连接失败。
- 发布 `dist/PCL+ 1.8.3.exe`。

交付物：`dist/PCL+ 1.8.3.exe`（23.31 MB，SHA-256 `5ff2073fc0b4d398c23088f19678a97a0d04acedaf2347d606c9a0375215c73d`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.8.2（2026-12-20） — Java 管理

- 新增 `Modules/Minecraft/ModJavaInstaller.cs`：查询 Adoptium API → 清华镜像优先/官方回退下载 → SHA-256 校验 → 安全解压（路径穿越防护）→ `java -version` 验证 → 登记 Java 列表并可设默认；支持取消、磁盘空间检查、超时与逐阶段进度/结果。
- JavaManager 新增 `Remove()`：从列表移除条目并保存配置（不删除磁盘文件）。
- 新增 `PageToolsJava`（工具→Java 管理，SubType 15，lucide/coffee）：版本/发行包/下载源选择，进度与取消；自动检测、版本与路径查看、设为默认、打开目录、卸载（PCL 安装的 Java 可连目录删除，外部 Java 仅移除登记），手动添加。
- 端到端测试：Adoptium 各版本接口可达；清华镜像下载正确；无效版本与取消均返回友好错误且清理临时文件；编译/发布通过。

交付物：`dist/PCL+ 1.8.2.exe`（23.27 MB，SHA-256 `40768f024230f9c6daf013753cb770f8fdb1275d9d2313a65b78f418db9b8719`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.8.1（2026-12-19） — 界面与缺陷修复

- 投影预览报错：根因是 MySlider.MaxValue=0 时 RefreshWidth 中 0/0=NaN，ModBase.SetLeft 写入 NaN Margin 抛「Auto,0,0,0 不是属性 Margin 的有效值」。MySlider.RefreshWidth / Value setter / DragDoing 全部加 MaxValue>=1 与可用宽度保护，NaN 兜底为 0。
- 种子查找器：左栏图标 lucide/map 不存在 → 改为 lucide/earth；PanMap SizeChanged 时按 960:470 同步 Height，消除 Stretch=Fill 拉伸。
- 存档预览：ModSavePreview._ToInt 将 section Y 的 TAG_Byte 按 sbyte 解释（负层 252..255 不再被排到顶层显示 4035 格深板岩）；删除「聚焦飞行控制」按钮及 BtnFocus_Click。合成 1.21 区块（Y=-4 深板岩 + Y=4 草方块地表）验证 TopY=79、grass_block×64。
- 模组依赖：舍弃位图渲染，改为 Canvas 原生矢量节点（Border/TextBlock/Path 贝塞尔连线，ColorBrushBg1/7/1/Warn/Error/Gray2 主题画刷，左色条、加粗顶层、红色缺失、橙色/红色角标、Tooltip、自动滚动到中心）；ModModGraph 节点尺寸调为 178×34、列距 220、行距 12，文字与连线在高 DPI 下保持清晰且风格与 PCL 卡片一致。
- 工具左栏：PanItem 外套原版 `<local:MyScrollViewer HorizontalScrollBarVisibility="Disabled" VerticalScrollBarVisibility="Auto" Style="{StaticResource ScrollViewerFullMargin}">`，直接复用 MyScrollViewer 的 PreviewMouseWheel 滚动逻辑。
- 按钮尺寸：PageTools 下除原版联机页 PageToolsGameLink 外的 218 个 MyButton + 资源多选栏 3 个按钮，统一为原版样式 Height=35、MinWidth=140、Padding=13,0；存档预览刷新/加载按钮移到 WrapPanel，多选栏改为 WrapPanel 防止溢出。
- 发布 `dist/PCL+ 1.8.1.exe`（1.8.0 冒烟通过；1.8.1 启动后主窗口与工具页可正常加载）。

交付物：`dist/PCL+ 1.8.1.exe`（23.21 MB，SHA-256 `0afaa94875a58d0c53b970b1e2cd58a6629544f33f2009ceb1f9262da25826dd`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.8.0（2026-12-19） — 右下角关闭 Minecraft 增强

- ModWatcher：新增 `GetRunningWatchers()`（状态 Loading/Running 且进程未退出）、Watcher.DisplayName / IsRunningNow；WatcherStateChanged 与窗口出现时调用 FormMain.RefreshShutdownButtons（跨线程 Dispatcher）。
- FormMain 右下角：单实例沿用 BtnExtraShutdown，开启 CanRightClick；多开时隐藏单个按钮，在 PanExtraShutdownList 中为每个运行中实例生成一行「实例名 + 电源按钮」，各自绑定对应 Watcher，互不影响。
- 左键：优先向该实例游戏窗口 PostMessage(WM_CLOSE) 发送正常退出申请，由 Minecraft 自身关闭流程保存并退出；10 秒后仍未退出则提示右键强制结束。窗口尚未出现的启动阶段则取消启动并结束该进程（不涉及存档）。
- 右键：仅对对应 Watcher 调用 Kill()（taskkill /F /T 兜底），不再一键关闭全部实例。
- 发布 `dist/PCL+ 1.8.0.exe`。

交付物：`dist/PCL+ 1.8.0.exe`（23.20 MB，SHA-256 `18d2181ffb1df05c48b1690d723c41b94e48aad94234ce767047ea2f4157ec0f`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.10（2026-12-19） — ReplayMod / Flashback 回放查看

- 新增 `Modules/ModReplayLibrary.cs`：扫描 indie/replay_recordings（*.mcpr）、indie/flashback/replays（递归，排除 json/tmp/log/隐藏文件）、旧 replays 目录与 config/flashbacksettings.json 的 settings.replay_folder。
  - .mcpr 按 zip 解析 metaData.json（name/duration/date/mcversion/generator/serverName/singleplayer/players）并要求 recording.tmcpr；其他 zip 尝试读 Flashback 元数据 JSON；gzip/NBT 回退读取 metaData；无法解析仍展示基础信息。
- 新增 `PageToolsReplay`（工具→回放查看，SubType 14，lucide/play）：列表与详情、刷新、启动当前实例去观看（ModLaunch.McLaunchStart）、打开 ReplayMod/Flashback 文件夹、浏览外部回放、导入外部回放到实例对应目录（重名确认覆盖）、复制路径、定位文件。
- 发布 `dist/PCL+ 1.7.10.exe`。

交付物：`dist/PCL+ 1.7.10.exe`（23.19 MB，SHA-256 `dd599fa892f1fa98c7ae2b70b15e719f669a8447e6f3176c310412ce5f64b0b4`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.9（2026-12-19） — 开发者游戏编辑

- 新增 `Modules/ModNbtWriter.cs`：NBT 重新序列化（大端、gzip/未压缩、byte[]/int[]/long[]/列表/复合标签），先写 .pcltmp 再 File.Replace；RoundTrip 自检。顺带修复 ModNbt 读取 float/double 未按大端的问题（原来用 BinaryReader 小端导致 1.5 → 6.9E-41）。
- 新增 `PageToolsDev`（工具→开发者编辑，SubType 13，lucide/wrench）：
  - NBT 树编辑器：快捷列出现有存档 level.dat、playerdata、servers.dat；TreeView 展开/折叠、选中显示路径/类型、按类型编辑值（数字/字符串/数组）、添加子标签（9 种类型）、删除、复制树文本、保存前确认并备份到 PCL\Backups\DevEditor 后写回回读校验。
  - 文本配置编辑：实例根与 config 常见文本文件快捷加载，编辑后备份写回（UTF-8 无 BOM）。
- 离线验证（/tmp/pcltest）：gzip NBT 嵌套写入/读回 seed、字符串、byte、float=1.5、数组、列表、空列表、File.Replace 二次写回均正确。
- 发布 `dist/PCL+ 1.7.9.exe`（包含日志翻译修复：带方括号前缀的 vanilla 日志正确识别；CJK 词间去空格；补 or/and/invoke 等词；Exception in thread 整句翻译）。

交付物：`dist/PCL+ 1.7.9.exe`（23.17 MB，SHA-256 `68f6efb0f8b7683cd957efc49abc2050a9d8f3c7c3969488ee02d3d978fdee37`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.8（2026-12-19） — 输入法卡顿优化

- Config：ImeFixMode（Off/SwitchKeyboard/Intercept，默认 Off）、ImeSwitchTarget（English/Chinese，默认 English），ConfigItem 键 LaunchImeFixMode / LaunchImeSwitchTarget。
- 新增 `Modules/ModImeGuard.cs`：WH_KEYBOARD_LL 钩子 + 40ms 定时评估。仅监视 ModWatcher 注册的 MC 窗口且在其位于前台时生效；离开前台/退出/关闭功能立即恢复。
  - 自动检测：非输入状态按 T、/、回车 → 60ms 后恢复输入法（避免打开键被吞）；输入状态按回车/Esc → 捕获当前聊天键盘并立即切回非输入保护；F6 手动切换（告示牌/铁砧/搜索框）。
  - SwitchKeyboard：非输入界面用 WM_INPUTLANGCHANGEREQUEST 切到目标 HKL（en-US 00000409 / zh-CN 00000804），进入聊天恢复用户原 HKL。
  - Intercept：非输入界面 ImmAssociateContext(hwnd,0)+ImmAssociateContextEx 禁用，进入聊天恢复保存的 HIMC 或默认上下文。
- 设置→启动：新增「输入法优化」卡片：模式下拉、目标键盘下拉（仅切换模式可用）、动态说明与 F6 提示。
- ModWatcher.Watcher 暴露 WindowHandle / ProcessId，找到窗口后注册输入法监视，进程退出时注销。
- 发布 `dist/PCL+ 1.7.8.exe`。

交付物：`dist/PCL+ 1.7.8.exe`（23.14 MB，SHA-256 `6ea5c9a7c1222d1e229040ab7df90e5f7d8f6c79f7f2e6b54591fe589ad3b51a`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.7（2026-12-19） — 无边框全屏

- Config.Launch 新增 `BorderlessFullscreen`（ConfigItem 键 LaunchBorderlessFullscreen，默认 false，Local）。
- 设置→启动→游戏窗口尺寸下方新增「无边框全屏」复选框（Tag=LaunchBorderlessFullscreen，复用 CheckBoxChange 保存）。
- 新增 `Modules/ModGameWindow.cs`：ApplyBorderless 去掉 WS_OVERLAPPEDWINDOW（改 WS_POPUP|WS_VISIBLE）、清理边框扩展样式、按所在显示器 rcMonitor 用 SetWindowPos 铺满；另附 PostClose。
- ModWatcher 找到游戏窗口后，若开关开启且非全屏模式，延迟 600ms 在后台线程应用无边框全屏并写启动日志。默认关闭，下次启动生效。
- 发布 `dist/PCL+ 1.7.7.exe`。

交付物：`dist/PCL+ 1.7.7.exe`（23.13 MB，SHA-256 `6ceabfad8b4ebcb8c8af3b2e81b93da68c7b069034e1b3c767bd22057f261a29`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.6（2026-12-19） — 游戏日志查看与内置翻译

- 新增 `Modules/ModLogTranslator.cs`：零 API Key 内置翻译（60+ 整句规则、30+ 中文社区术语表、异常类型表、Caused by 递归；保护类名/路径/URL/资源 ID 不被误翻；堆栈帧保持原文）；24 条常见日志释义规则（内存不足、GLFW/OpenGL、缺前置、不兼容、重复模组、Mixin、NPE、NoClassDef、Java 版本、卡顿、存档损坏、DataFixer、登录、网络、下载、音频、看门狗等），ExplainLog 按行归类计数。
- 新增 `PageToolsLog`（工具→游戏日志，SubType 12，lucide/scroll-text）：读取 logs/*.log、*.log.gz 与 crash-reports/*.txt；可切换文件、刷新/重载、翻译/显示原文、只看错误与警告、复制当前内容、释义列表；大文件只取末尾（1.5M 字符 / 5000 行）。
- 发布 `dist/PCL+ 1.7.6.exe`。

交付物：`dist/PCL+ 1.7.6.exe`（23.13 MB，SHA-256 `ffaf2f794a3cc35ea1c59c78cbb0dc85cb4390dfad9eb37057238267ca144476`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.5（2026-12-19） — 模组依赖思维导图

- 新增 `Modules/ModModGraph.cs`：解析 fabric.mod.json / quilt.mod.json / mods.toml / neoforge.mods.toml / mcmod.info 的必需/可选前置、provides、breaks、incompatible、discouraged；重复 ModID、缺失前置、显式不兼容、11 组已知冲突组合、循环依赖检测；生成左右平衡的树形思维导图布局（最多 120 节点、深度 9）。
- 新增 `PageToolsModMap`（工具→模组依赖，SubType 11，lucide/git-pull-request-arrow）：后台分析、位图绘制导图（彩色分支、可选虚线、缺失红色、重复/冲突橙框角标）、问题列表、模组清单、复制完整报告、可选依赖开关。
- 发布 `dist/PCL+ 1.7.5.exe`。

交付物：`dist/PCL+ 1.7.5.exe`（23.07 MB，SHA-256 `8b4de59a8f21fff9e7fed0500d1b85c4f2bf6241652a7cdb4b95774959d5e7ea`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.4（2026-12-19） — 资源下载多选

- MyCompItem 首列改为 26px，加入多选复选框（仅多选模式显示）与 BatchSelected / BatchSelectionChanged。
- PageComp 列表上方新增多选操作栏：多选开关、全选本页、下载选中 (N)；新搜索时清空已选。
- ModComp.BatchQuickDownload：Mod/资源包/光影/世界 直接下到当前实例对应目录（世界沿用解压流程）；整合包、数据包或无实例时统一选文件夹保存，重名自动加 _2 后缀；每个资源独立下载任务，汇总弹窗列出已开始/跳过（无兼容版本、无可用文件等）。
- 发布 `dist/PCL+ 1.7.4.exe`。

交付物：`dist/PCL+ 1.7.4.exe`（23.03 MB，SHA-256 `c5d54e7c94c4885bebf87a714dc4bf57443c01e750e38dfe4381a910a1170e8a`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.3（2026-12-19） — 存档三维预览

- 新增 `Modules/ModSavePreview.cs`：读取 level.dat + .mca 区域文件（zlib/gzip/raw，1.18+ block_states 与 1.17- 旧格式，1.16+ 不跨 long / 旧版跨 long 位解码），按 12×12 区块范围生成 96×96 地表高度图；下界跳过 Y≥112 基岩顶。
- 新增 `PageToolsSaves`（工具→存档预览，SubType 10，lucide/box）：主世界/下界/末地切换；3D 高度面渲染（按深度排序）；点击画面后 WASD 旁观光式飞行、空格/Shift 升降、Q/E 旋转、Z/X 仰角、V 俯瞰切换、Ctrl 加速；鼠标拖动旋转/滚轮缩放；滑块调缩放/仰角/相机高度；显示相机坐标与地表方块统计。
- 发布 `dist/PCL+ 1.7.3.exe`。

交付物：`dist/PCL+ 1.7.3.exe`（23.02 MB，SHA-256 `b8499e784b67c498276e83b9713cad1432f254d76db824b85b1e8d7739112195`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.2（2026-12-19） — 种子查找器

- 新增 `Modules/ModSeedMap.cs`：Java 48 位随机数；史莱姆区块按 Java 原版公式精确判定；出生点、要塞（3 环）、15 类结构按区域散布推算；主世界/下界/末地 30+ 群系噪声底图。
- 新增 `PageToolsSeed`（工具→种子查找，SubType 9，lucide/map）：版本/维度/种子/中心坐标、缩放平移（拖动/滚轮/滑块）、点击定位、18 个图层开关、标记悬停、最近结构查找（距离 + 下界对应坐标）；底图缓存，切换图层不重算群系。
- 发布 `dist/PCL+ 1.7.2.exe`。

交付物：`dist/PCL+ 1.7.2.exe`（22.99 MB，SHA-256 `d7b5fa94dec0e781df42b9b82b8edff2b405d2c62e2bb1fe474df7993cc18d55`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.1（2026-12-19） — 投影预览

- 新增 `Modules/ModSchematic.cs`：解析 .litematic（Regions 多区域合并、负尺寸规范化、位宽解码跨字处理、缺 BlockStates 时单色填充）与 Sponge .schem（Palette + BlockData varint；注意 Width/Height/Length 是 TAG_Short，ModNbt.GetInt 只认 int，需自写 ReadNum）；体积上限 4,000,000 格。
- 方块配色 `GetColorArgb`：约 90 个常用方块精确色 + 同族前缀继承 + 材质/颜色词匹配 + FNV 哈希兜底色。
- 新增页 `PageToolsSchematic`（工具→投影预览，SubType 8，图标 lucide/layers）：2D 俯瞰（按层，逐格绘制，悬停显示 X/Z/层/方块名）；3D 预览（yaw 旋转：rx=px*cos-pz*sin，rz=px*sin+pz*cos，屏幕 sy=rz*0.5-py；只画朝向相机的面 + 相邻实体面剔除，按深度排序，面数上限 140k，同色描边消除缝隙）；层滑块/缩放滑块（20–300%）/仅显示当前层复选框/旋转 90°/重置视角/拖动旋转/滚轮缩放。
- 方块统计 `GetStatistics(layer?)`：全量与按层排序计数；页面显示方块总数、种类数、当前层数量与种类、按数量排序前 15 名（含占比与条形）。
- 离线验证（临时控制台工程 + Python 生成 gzip NBT 夹具，已删）：litematic 2×2×2 → nonair 7、stone×5、dirt×2、层 3/4；schem 2×1×2 → nonair 3、stone×3。
- 构建注意：本机 dotnet build 偶发卡死/子节点退出（MSB4166），改用 `--no-restore -m:1 -nodeReuse:false -p:UseSharedCompilation=false` 可稳定通过（约 4 分钟）。

交付物：`dist/PCL+ 1.7.1.exe`（22.95 MB，SHA-256 `637dcaba57d31ff926096d08f561033c050dcc40d6c61fd5fbb06ba835215663`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.7.0（2026-12-12）

- 界面统一（用户反馈）：新增的 MyComboBox 统一 Height="28" + DropDownWidthSync="False"（对齐 PageToolsGameLink 里原版 ComboWorldList 所在 DockPanel Height=28 的度量）；单行 MyTextBox Height 30→28；标签右边距 14→25（对齐 PageSettings 的 `0,0,25,0`）。改动集中在 PageToolsInstance/Creator/Plugin 三个 xaml。
- 插件权限：manifest 可写 permissions 数组（theme/links/rules），未声明=全允许；ApplyTheme 返回 bool，CollectLinks/CollectRules 按权限过滤。离线验证：声明 ["links"] 时 links=1、rules=0、ApplyTheme=False；未声明时规则可见。
- 多源优先级：Fetch 后按 id 去重，保留先出现的源，其余计入「被覆盖」提示。
- 索引生成：把每个来源文件（含包）导出为 index.json 条目（id/name/version/author/description/url/sha256），保存到 Backups\PluginIndex。

交付物：`dist/PCL+ 1.7.0.exe`（22.92 MB，SHA-256 `5c062dd7450066859fd306ea732792b60a7a811d44f94b3ca6ea8e3d331be088`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.6.4（2026-12-08）

- 插件更新检查：索引版本 vs 已安装版本（_IsNewer 数字段比较，无法解析则退化为不等比较）；确认后逐个 InstallAsync。
- 源可用性探测：http 用 HEAD 请求、本地用 File.Exists，返回可达性与毫秒耗时。
- 校验和：索引条目可选 sha256；http 下载后、本地读文件后计算 SHA256 比对，不一致直接拒绝并显示期望/实际。
- 离线运行验证（临时工程存根）：正确哈希安装成功、错误哈希被拒并打印双方哈希、无哈希照常安装、探测存在/缺失文件结果正确。版本比较 5 组用例通过（1.0.10>1.0.9、1.0.0-beta 不高于 1.0.0 等）。
- dist/index.json 已写入两个示例文件的 sha256。

交付物：`dist/PCL+ 1.6.4.exe`（22.92 MB，SHA-256 `e245bc6710bb8ffcd49ee6cfc68eda6d845839f8c76809cac0e5f4f0923410c1`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.6.3（2026-12-08） — 插件：启用禁用 + 冲突 + 源

- 启用/禁用：文件加 .disabled 后缀（整包切换）；EffectiveName() 去后缀后判定类型，IsZip 也用它，避免 zip.disabled 被当文本读。
- LoadAll 会解析禁用文件并标 IsDisabled；CollectLinks/CollectRules 过滤禁用项。
- DetectConflicts：重复 ID 与重复规则关键词（仅统计启用项）。
- ModPluginSource：源可以是 http(s) 索引、本地索引文件、本地插件文件夹；索引格式 {plugins:[{id,name,version,author,description,url}]}，相对 url 按源地址解析；安装时 http 先下到临时文件再走 Install 校验。
- 离线运行验证（临时工程存根）：重复 ID/规则正确检出；禁用后 active links/rules 减少且冲突消失；再启用恢复；本地文件夹源（含嵌套）读到 2 条；从源安装成功，插件数 2→3。
- dist 新增 index.json 示例源（相对路径指向两个示例插件）。

交付物：`dist/PCL+ 1.6.3.exe`（22.91 MB，SHA-256 `43821fcd5d45276ae19f262f9c5958e12fa32e26e5ac24d4a77b359c6d8a9139`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.6.2（2026-12-08）

- 插件图标：ExtractIcon 从包内 icon.png/logo.png 或 json 的 "icon" 字段提取到 PCL\Plugins\.cache\<sha1前16>.<ext>，二次调用命中缓存；页面用 Image 显示（DecodePixelWidth=48）。
- 批量导入：选文件夹递归收集插件文件 → 二次确认 → 逐个 Install，汇总成功/失败。
- 导出分享包：把已装插件来源文件打成一个 zip + README.md 到 PCL\Backups\PluginExport。
- 离线运行验证（临时工程存根）：带 icon 的 zip 解析出 IconEntry=icon.png，提取 70 字节 PNG 成功、缓存复用、非 zip 返回 null。
- 用户说明：没有服务器也能分发插件——文件直接发（群/网盘），或用「导出为分享包」生成 zip。

交付物：`dist/PCL+ 1.6.2.exe`（22.89 MB，SHA-256 `9251aac6b6159393e826ad9405d9365e6216eeb25dc3a505b5936413b0ab0c69`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.6.1（2026-12-08） — 插件包 + 递归扫描

- ModPlugin 重写：LoadAll 用 SearchOption.AllDirectories 递归扫描 PCL\Plugins（跳过点开头文件），逐文件 ParseFile。
- ParseFile 分派：IsZip（.zip 直接认定；.pclplugin 读文件头 PK\x03\x04）→ ParseZip；否则 ParseJsonFile（单对象或数组）。
- 包规则：zip 内所有 .json（≤256KB、最多 20 个、含子目录）各自解析；manifest.json 仅用于展示包名（≤64KB，损坏不影响）。
- 安全：链接仅接受 http(s)，javascript: 等被丢弃（已验证）。
- 卸载：按 SourceFile 删除整个包，返回包内插件数，UI 提示「会一并卸载 N 个」。
- 离线运行验证（临时工程存根）：5 个插件来自 3 个文件，子文件夹 multi.json 被扫描到，zip 内嵌套 deep/links.json 解析成功，remove 后剩 3 个。
- dist 新增 `示例插件包.zip`（manifest + theme + links + rules/ 子目录）。

交付物：`dist/PCL+ 1.6.1.exe`（22.89 MB，SHA-256 `4b6cafefc0e1997fc76fddcfda64fad2baf597a3803257d3d8161a266b0a1ec5`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.6.0（2026-12-08） — 插件系统

- 设计取舍：**声明式插件，不执行任意代码**。插件为纯 JSON，只允许三类能力：主题（内置 ColorTheme + ColorMode）、网页工具链接、检查规则。这是安全边界，避免第三方代码在启动器进程内运行。
- `Modules/ModPlugin.cs`：Parse/Install/Remove/LoadAll/CollectLinks/CollectRules/ApplyTheme/SampleJson；目录 `PCL\Plugins`，扩展名 .pclplugin/.json；仅接受 http(s) 链接；id/name 必填。
- 新页 `PageToolsPlugin`（PageSubType.ToolsPlugin=7，lucide/puzzle）：已装列表、应用主题、卸载、选择文件安装、复制模板、格式说明；页面 AllowDrop + DragOver/Drop 支持拖入安装。
- 集成：PageToolsWeb 追加「插件提供」分组；实例页自定义规则 _LoadRules 的 finally 中合并插件规则（去重、插件优先）。
- 离线运行验证（临时工程 + 存根）：安装 true、LoadAll 1 个、links=1/rules=1/theme 解析正确、缺 id 拒绝、错误扩展名拒绝、Remove 后为 0。
- dist 附 `示例插件.pclplugin` 供拖拽试用。

交付物：`dist/PCL+ 1.6.0.exe`（22.88 MB，SHA-256 `775e1a359af37f9e8a8989c99c0791b7cc68d6cdd256e1b7af30ea4b1fbe7511`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.5.7（2026-12-08）

- 一键修复：复用依赖解析与资源包格式改写，先弹窗列出「下载 N 个前置 / 改写 M 个资源包」，确认后执行；缺失前置先查 Modrinth 再下载，资源包按目标格式改写（major>=65 用新字段）。
- 配置基线：保存 mods 文件名集合（含实例名与版本）到 Backups\Baselines；对比时优先匹配同实例的最近基线，输出新增/移除。

交付物：`dist/PCL+ 1.5.7.exe`（22.87 MB，SHA-256 `a33ba9e3f72652381126bed29477cb3c2db3750101492f8a1597c83371cab4ce`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.5.6（2026-12-08）

- 一键体检：合并 6 类本地检查（版本 JSON、重复 ModID、缺失前置、config JSON 语法、日志 ERROR、资源包格式、Java 版本），按 高/中/低 排序，扣分 25/10/3 得 0-100 分。
- 存档信息汇总：遍历 saves/*/level.dat（ModNbt）输出名称/版本/模式/作弊/最后游玩。
- 配置清单导出：config 文件（最多 2000）→ Markdown 表格（相对路径/大小/修改时间）。

交付物：`dist/PCL+ 1.5.6.exe`（22.86 MB，SHA-256 `f8de4a8bc8ea0ff225d1a554b30878fd1343a52aadb055c676c65ecf7d3a5743`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.5.5（2026-12-08）

- 依赖图导出：生成 Mermaid `graph TD`，节点 ID 做字母数字化（非字母开头补 "n" 前缀），保存 .mmd 到 Backups 并回显。
- 综合体检报告：一次汇总重复 ModID / 缺失前置 / 可更新（网络）/ 日志 ERROR-WARN 计数，输出 Markdown 到 Backups。
- 自定义检查规则：规则存 PCL\Data\custom-rules.json（keyword/advice 数组），运行时扫 mods 文件名、config 条目名与最新日志末 3000 行，命中即列出；支持添加/清空。

交付物：`dist/PCL+ 1.5.5.exe`（22.84 MB，SHA-256 `52e123369a891f31a0e9b149349ad4d287d67c62a4ec026c1745c56a05abe5f5`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.5.4（2026-12-08）

- 模组文件名规范化：JunkSuffixRegex 去掉「- 副本」「(n)」「（n）」「【…】」「[…]下载…」「@xxdownload」，多空格折叠为一个（曾是 bug：初版用 \s{2,} 直接替换为空会把 "Mod  Name" 变成 "ModName"）。预览→执行→撤销，映射写入 Backups\RenameLog\*.json。已用 7 组用例离线验证，含反例 sodium-fabric-0.5.8+mc1.21.1.jar 保持不变。
- 资源包格式分布：统计 zip 的 pack_format 与当前实例目标格式比对（只读）。
- 配置与模组一致性：按紧凑化名称匹配 config 项与 modId/文件名，只报疑似残留，明确标注为启发式。

交付物：`dist/PCL+ 1.5.4.exe`（22.83 MB，SHA-256 `7d06eb2179eeca2f0739b1da759fe3d1db19ee96411369f03a82caa7cbbe7c86`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.5.3（2026-12-08）

- 存档体积统计：每个存档的 region/*.mca 数量、目录体积（复用 _GetDirectorySize(DirectoryInfo, List)）、最后修改时间。
- 启动参数导出：实例级与全局 JVM 参数的实际生效值、内存模式、锁定内存、Java 条目数，可复制。
- 日志过滤：正则 `\[(?:[^\]]*/)?(WARN|ERROR|FATAL)\]`（已用 5 组样例验证，含 Render thread/ERROR 与裸 [FATAL]），支持关键词二次过滤，上限 200 条。
- 用户反馈：此前的功能实测均正常（第 3 次确认）。

交付物：`dist/PCL+ 1.5.3.exe`（22.82 MB，SHA-256 `0560d3619f7b78bfb522ea65fdc5a61f8774f8eb13ed618039a3ee614cadde58`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.5.2（2026-12-08）

- 启动时间线：解析日志时间戳求相邻间隔，仅统计 2–600 秒（更长视为挂机/切出），输出停顿秒数与前后两条日志（截断 110 字）。算法已用合成日志验证含跨零点（23:59:59→00:00:03 得 4 秒）。
- 配置内容搜索：config 下 8 类文本扩展名，单文件上限 8MB、文件数上限 1200、命中上限 60，输出相对路径:行号 + 截断内容。
- JAR 内容速览：统计条目数、压缩/解压体积与压缩比、class 数，并按前两级目录聚合体积取前 8。

交付物：`dist/PCL+ 1.5.2.exe`（22.82 MB，SHA-256 `e367d7aa51c88e123966a0aebc6ac1cef655c5eeb9dc804f2cfa947f6278ca16`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.5.1（2026-12-08）

- 新增 `Modules/ModProperties.cs`：server.properties 按 '=' 读写，保留注释与顺序；注意注释行 Key 存原文、Save 时按 #/! 前缀判断写回，空值写成 key=。已用临时控制台工程离线验证（注释保留、空值保留、无 BOM、原地替换）。
- 服务端配置：端口/最大玩家/视距/正版验证/MOTD，写入前做范围校验。
- 配置文件语法检查：config/**/*.json 逐个解析，报相对路径与行列号（JsonException.LineNumber+1）。
- 重复文件检测：对 mods 与 resourcepacks 顶层文件算 SHA256 分组，可一键把每组多余项移入 PCL\Backups\Duplicates。

交付物：`dist/PCL+ 1.5.1.exe`（22.81 MB，SHA-256 `2687f906ea23872c371000ccafbbd6c1271d678cf75828677f3a11f665b90d71`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.5.0（2026-12-08）

- 新增 `Modules/ModOptions.cs`：options.txt 行式读写（保持顺序、未知键原样保留、无 BOM 写出）。已用临时控制台工程离线验证：读 10 行 → 改 lang/maxFps/fullscreen + 新增键 → 写出无 BOM、顺序不变、未知键仍在。
- 游戏设置快捷编辑：语言（10 种）、最大帧率、分辨率、全屏；写入前校验范围。
- 资源包加载顺序：解析 options.txt 的 resourcePacks，按顺序列出并提示优先级方向。
- Java 进程清理：枚举 java/javaw，显示 PID/内存/路径，二次确认后 Kill。
- 注意：options.txt 必须 UTF-8 无 BOM，否则游戏可能读不到首行。

交付物：`dist/PCL+ 1.5.0.exe`（22.80 MB，SHA-256 `bfb3a16533f2dab2ad562256f22051c727304f55693b72f19466365575b66338`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.4.9（2026-12-08）

- 开服文件生成：输出 eula.txt / server.properties / start.bat 到 <PathIndie>\server；服务端 jar 走 Mojang 官方链路（version_manifest_v2 → 版本 json → downloads.server.url），下载前显示体积确认，先写 .pcltmp 再替换。实测 manifest 含 1.21.11（53MB）与 26.3（59MB）。
- 配置文件浏览：列出 config 下文件按修改时间排序（上限 200），下拉选中后用 Process.Start(UseShellExecute) 打开。
- 截图按月份归档：screenshots/*.png → yyyy-MM 子目录，同名跳过。

交付物：`dist/PCL+ 1.4.9.exe`（22.78 MB，SHA-256 `63307f96fee4218049f2775ce9f11b20d6d7431767bf9aee8c2d1f167e7cc4f6`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.4.8（2026-12-07） — 破坏性功能加固

1. 实例克隆：
   - jar/json 不再假定与目录同名；json 缺失时仅在目录内唯一时回退，jar 缺失时仅在唯一时回退。
   - 改写 id 改为 JsonNode 解析后赋值（原实现靠字符串替换 `"id":"x"`，遇空格/缩进即失效）。
   - 先写 json 再 Move（覆盖同名），避免中途失败留下半成品。
2. 批量更新模组：原流程「先移走旧 jar → 再下载」，下载失败会让模组凭空消失。改为「下载到 .pcltmp → 成功后再备份旧文件 → 替换」，并跳过与其它模组同名的目标文件。
3. 资源包格式改写：新体系（1.21.9+）不再删除已有 pack_format，保留以兼容老版本（游戏优先读 min/max）。
4. 实例克隆复制：跳过 ReparsePoint（符号链接/联接点），防止指向父目录导致无限递归。
5. 启动器设置还原：补强提示——还原后必须立刻重启且不要改设置，否则内存中的旧配置会把还原结果覆盖。
6. 贴图灰度/放大改为 Task.Run 后台执行，结束用 RunInUi 回写（原来 2000 张会卡住界面）。
7. 转义坑记录：Python 写 C# 源码时 `@"TexturesOld\"` 被吞掉一层反斜杠，普通字符串里 `PCL\Creator\TexturesOld` 会触发 CS1009。批量生成代码时务必检查路径字面量。

交付物：`dist/PCL+ 1.4.8.exe`（22.78 MB，SHA-256 `8244c7d8031e814d2f6fd1d6edc8335730d52b9ec5d93ca191e702dca72ae5d7`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.4.7（2026-12-07） — 缺陷修复

1. **ModNbt.Read 崩溃（严重）**：用 `reader.BaseStream.Length/Position` 判空，GZipStream 非可寻址会抛 NotSupportedException，导致存档元数据、投影详情、结构转投影全部失败。改为 try ReadByte + EndOfStreamException 判空；IsGzip 增加 CanRead 保护。已用临时控制台工程加载 ModNbt.cs，对 gzip 与明文 NBT 双份测试文件验证通过（含中文与嵌套 compound）。
2. NBT 列表长度加防御（负数或 >100 万直接判非法），避免损坏文件导致 OOM/长时间循环。
3. 皮肤缩放滑杆原先只在选图时渲染，拖动无反应；补 Change 事件按需重绘。
4. 透明度滑杆初始化时会写回配置；加 `_suppressThemeWrite` 标志，仅在用户拖动时写入。
5. 日志监视按 '\n' 切分会把握手未写完的半行拆成两条；改为保留 `_tailPartial` 只消费完整行。
6. 无 mods 目录的实例点「刷新列表」会因 Directory.GetFiles 抛异常；加 Directory.Exists 判断。
7. 数据包扫描原先在 UI 线程递归遍历；改为 Task.Run + try/catch + RunInUi 回写，异常也会恢复按钮状态。

交付物：`dist/PCL+ 1.4.7.exe`（22.78 MB，SHA-256 `be251ea56d6b0164a9d2a2db88e74ac60a3cf1c951af0895da250e0d70bcc369`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.4.6（2026-12-07）

- 崩溃成因诊断：20 条规则（内存/缺前置/重复模组/API 不匹配/Java 版本/Mixin/GLFW/实体与方块实体 tick 等），追加到崩溃报告摘要后，最多 5 条建议。
- 语言文件对比：递归扁平化 JSON 键（含数组下标 a.b[0]），列出缺失/多出键，并返回 JSON 语法错误消息。
- 启动器设置备份：打包 PCL\config.v1.yml 到 Backups；还原前把现有配置另存为 config.v1.yml.bak。

交付物：`dist/PCL+ 1.4.6.exe`（22.77 MB，SHA-256 `c4511ef72d3f6e957b18ac767ce62dff962f019dddaad9286993185da90e9e6a`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.4.5（2026-12-07）

- 用户要求一次覆盖五个方向，且原版均已有基础能力，故统一标注「+」：
  1. 服务器管理：解析 servers.dat 并对每个服务器做 TCP 连接测延迟（2.5s 超时），按延迟排序输出。
  2. 数据包管理：遍历 saves/*/datapacks，列出 zip/文件夹数据包并读 pack_format（兼容 min_format）。
  3. 联机辅助：枚举启用网卡的 IPv4，检测 25565 是否被监听（IPGlobalProperties.GetActiveTcpListeners），一键复制 localhost:25565。
  4. 外观快捷设置：亮/暗/跟随系统 + 透明度（注意 WindowOpacity 是 int，范围 0-600，单位 0.1%）。
  5. 皮肤：头像导出（头部 8×8 + 第二层 40,8 叠加，16 倍放大）、皮肤检查（尺寸/透明像素占比/披风说明）。
- 修复：Math.Round 二义性、WindowOpacity 类型误判（曾按 double 0-100 处理，实际为 int 0-600）。

交付物：`dist/PCL+ 1.4.5.exe`（22.76 MB，SHA-256 `1f781b4d708176f19bdcea93a7d343da0a73d412bf7bd92a0bbf649f15478101`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.4.4（2026-12-07）

- 截图缩略图墙：最近 60 张截图，DecodePixelWidth=120 生成缩略图，点击复制路径。
- JVM 参数解释：26 条词典（Xmx/Xms/G1/ZGC/Aikar 相关/日志与证书类），逐条匹配并提示未收录项。
- 服务器 MOTD 生成：两行输入 + § 颜色解析（Run 分段着色）实时预览（深色背景），一键复制 `motd=...\n...` 形式的 server.properties 值。

交付物：`dist/PCL+ 1.4.4.exe`（22.75 MB，SHA-256 `9955124ba2847141bc0d82846a825cd763391c64ecea6ffcce035edb5f560286`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.4.3（2026-12-07）

- 投影方块统计：解析 .litematic 的 Regions → BlockStatePalette + BlockStates（bits=max(2,ceil(log2(n)))，跨字读取），统计非空气方块占比，输出前 15 名带条形图。
- 按日期归档：把当前类型的文件按修改时间移入「yyyy-MM」子目录，同名跳过。
- 结构转投影（实验）：.schem → .litematic。解析 Palette/BlockData（varint 解码），重排调色板，按 Litematica 位宽打包（跨字拆分到相邻 long），手写 NBT（含 Metadata/Regions/BlockStatePalette/BlockStates），单边上限 128，转换后回读校验调色板数与 BlockStates 长度。位打包往返已在 Python 中对 2/3/5/6/9 色调色板验证通过。
- 修复：NBT 写入时 int 重载导致 4 字节误写（改为逐字节 WriteBigEndianInt）；列表长度重复写入。

交付物：`dist/PCL+ 1.4.3.exe`（22.74 MB，SHA-256 `635d6b9a07522d690e53fe340597538b10e7a3f8765411445ff7920b02a86dc7`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.4.2（2026-12-07）

- 投影/结构/模型文件详情：.litematic 读 Metadata（Name/Author/EnclosingSize/TotalBlocks/TotalVolume/Regions 数）；.schem 读 Schematic 的 WIDTH/HEIGHT/LENGTH（兼容新写法 Width/Height/Length）、Materials、DataVersion；.nbt/.cpmmodel 显示顶层键与 name/author 等。
- 从下载目录导入：扫描 Downloads 与 Desktop 顶层的 .litematic/.schem/.cpmmodel/.nbt，按扩展名映射到 schematics、custom/player_models、figura/avatars，移动前列出清单确认，同名跳过。

交付物：`dist/PCL+ 1.4.2.exe`（22.73 MB，SHA-256 `6ea752eb5290f11cee4d9020940efb4a6a4985cf9bf1b22fe99d6385cf9833e9`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.4.1（2026-12-07）

- 资源包校验升级为「资源包/数据包」自动识别（按 assets/data 判断），并输出类型。
- 贴图批处理新增：灰度化（ColorMatrix 0.299/0.587/0.114）与 2× 最近邻放大，均先备份到 PCL\Creator\TexturesOld。
- 依赖树：按 ModID 构建 depends 图，根 = 未被依赖者，深度上限 4，重复节点标注「已展开」，并列出未安装前置。
- 模组文件管理（实例工具）：四类文件目录（schematics/.litematic、schematics/.schem、figura/avatars、custom/player_models），显示数量与体积、打开目录、检测对应 mod 是否安装，并用 `_ResolveModrinthVersionAsync` 一键从 Modrinth 安装（litematica / worldedit / figura / custom-player-models 均已验证存在于 Modrinth）。
- 网页工具页新增「模组文件与模型」分类 4 个链接（Litematica、Figura wiki、CPM、Minecraft Schematics）。

交付物：`dist/PCL+ 1.4.1.exe`（22.73 MB，SHA-256 `2ed610ed9cbbf1a403e518d9f2d22994d08d3460675ef912618b2bf0030043e7`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.4.0（2026-12-07）

- 数据包打包：独立 DataPackFormatTable（26.3=121.0、26.2=107.1、26.1=101.1、1.21.11=94.1、1.21.9=88.0、1.21.7=81 … 1.20=15），major>=82 用 min_format/max_format，否则 pack_format；输出 <名>-data.zip。
- 贴图尺寸批量纠正：扫描 PNG，仅处理非 16 倍数者，最近邻缩放到最近 16 倍数（下限 16），原图先复制到 PCL\Creator\TexturesOld\<时间>\，再覆盖；上限 2000 张。
- 模组图标墙：从 jar 根目录取 icon.png/logo.png/logo.jpg/pack.png，后台读取后 UI 生成 48×48 缩略图（DecodePixelWidth=48），最多 60 个，无图标显示名称首字。
- 修复：foreach 迭代变量不可赋值（改用 rawData + 局部 data）。

交付物：`dist/PCL+ 1.4.0.exe`（22.72 MB，SHA-256 `1cb0c828e8fbecc9a4ccbab3c51ea729e4102ba50ded7729edb006dc28f37447`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.3.9（2026-12-07）

- 创作者工具新增：资源包结构校验（检测 pack.mcmeta/assets 是否在根、是否多套一层文件夹）、资源包合并（后选包覆盖同名文件，输出到 PCL\Creator\Packs）、贴图配色提取（96×96 采样、每通道量化 6 档聚合、取前 6 色 + 占比，点击复制 HEX）。
- 启动耗时支持 .log.gz：新增 `_ReadLogLines` 用 GZipStream 读取归档日志。
- 修复：StringBuilder 缺 using、合并方法内 name 变量冲突、System.Drawing.Size 与 System.Windows.Size 歧义。

交付物：`dist/PCL+ 1.3.9.exe`（22.71 MB，SHA-256 `9667eed97903f410700d94e9fd576f0d3af6a0b641af64918a715000a361db52`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.3.8（2026-12-07）

- 批量更新模组：`_FindUpdatesAsync` 用 SHA1 反查 + 按 game_versions/loaders 取最新，与当前版本比对；确认后旧 jar 移到 PCL\Backups\ModsOld\<时间>\，再下载 primary 文件覆盖。
- 启动耗时：解析 logs/*.log* 前 6000 行，取首行时间戳与含 "Sound engine started" 行时间戳求差（处理跨零点），显示最近 12 次。
- 下载源自动选择：复用测速结果，镜像更快→FileSource=0（使用镜像），官方更快→=2（使用官方）；注意该项语义为 0 镜像 / 1 优先官方 / 2 官方，不是 0/1 二值（一度写错已修正）。
- 资源包/数据包版本自动适配未做：原版下载页搜索已带 `facets=[["versions:游戏版本"]]` 过滤（ModComp.cs 约 2120 行），属重复功能，按用户规则不加。

交付物：`dist/PCL+ 1.3.8.exe`（22.67 MB，SHA-256 `df3cae1ff0c17dda45b852f2e1c362144552a8a0f44d3a516ddb7b04656e8c83`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.3.7（2026-12-07）

- 新增通用 NBT 读取器 `Modules/ModNbt.cs`（自动识别 gzip，支持全部 TAG 类型 + GetString/GetLong/GetInt/GetByte/GetCompound 扩展），servers.dat 解析已改为复用。
- 存档元数据：读取 saves/<world>/level.dat，显示 LevelName、Version.Name、LastPlayed、GameType、allowCommands、Difficulty、hardcore、DayTime。
- Java 环境体检：`ModJava.Javas.GetSortedJavaList()` 列出主版本/完整版本/位数/可用性/是否启用，并按实例版本给出建议 Java（1.20.5+→21、1.18+→17、1.17→16）。
- 补齐缺失前置：扫描缺失 ModID → `GET /v2/project/{slug}/version?game_versions&loaders`，404/空数组时回退 `/v2/search?query=&facets=[["project_type:mod"],["categories:{loader}"]]` 取 project_id 再查；列表二次确认后下载 primary 文件到 mods。实测 architectury 需 slug=architectury-api，已由搜索回退覆盖。

交付物：`dist/PCL+ 1.3.7.exe`（22.65 MB，SHA-256 `7596c60e7b2df51b9134e4c455e27f746b2b3a0047bb292de60c9fa821408e0c`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.3.6（2026-12-07）

- 一次加入 5 项：
  1. 配置快照对比：对 config 目录 + options.txt + servers.dat 做 SHA256 前 16 位哈希快照（JSON 存 PCL\Backups\Snapshots），与最近快照对比，输出新增/修改/删除。
  2. 服务器列表导出：手写 NBT 读取器（compound/list/string/byte/short/int/long/float/double/数组）解析 servers.dat，导出 Markdown 表格。
  3. 材质预览：zip 或文件夹资源包，取 textures 下 PNG 生成 48×48 缩略图（最多 60 张），BitmapImage OnLoad+Freeze。
  4. 实例完整性检查：校验版本 JSON 可解析、id 与目录名一致、libraries 文件存在（含 downloads.artifact.path 与 group:artifact:version 推导）、assetIndex 是否存在、客户端 jar 是否就位。
  5. 日志清理：logs + crash-reports 打包成 zip 存 PCL\Backups 后再删除，被占用文件跳过并计数。

交付物：`dist/PCL+ 1.3.6.exe`（22.64 MB，SHA-256 `b3d6e125b6f0535d443ca7bef6f7050c27d01783c91181b0adafd8f9c6ddc5be`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.3.5（2026-12-07）

- 新增工具页 `PageToolsWeb`（工具 → 网页工具，PageSubType.ToolsWeb=6，图标 lucide/globe）：25 个 MC 站点分四类（资料百科/开发资源/创作工具/实用查询），MyTextBox 搜索过滤（按名称描述分类），按钮点击 `ModBase.OpenWebsite`，无中转。所有 URL 已用脚本批量探活（403/超时为站点反爬，非失效）。
- 实例工具新增「实例配置对比」：两个下拉选实例（数据源 ModInstanceList.mcInstanceList 去重排序），对比模组文件名差异（仅 A / 仅 B / 共有）与版本、加载器。
- 创作者工具新增「解包资源包」：zip → 当前实例 resourcepacks/同名文件夹（重名追加时间戳并确认）。

交付物：`dist/PCL+ 1.3.5.exe`（22.62 MB，SHA-256 `ab5aad99fc5b07783756f08c9e56e8c17ba23132fd7945c2a9b04e2d6391d40c`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.3.4（2026-12-07）

- 新增四项：
  1. 日志监视：DispatcherTimer 700ms 轮询 latest.log（FileShare.ReadWrite|Delete），记录读取位置支持增量与日志重建，保留最近 250 行，页面卸载时停止定时器。
  2. 资源包贴图冲突：扫描 resourcepacks 内 assets 路径（单包上限 20000 条），统计被多个包覆盖的路径并列出覆盖者。
  3. 下载源测速：BMCLAPI / Mojang / Modrinth / CurseForge 各测 2 次取较优，HttpCompletionOption.ResponseHeadersRead。
  4. Markdown 模组清单：生成带表头的 Markdown 表格（模组/版本/ModID/加载器/文件），UTF-8 BOM 保存到 PCL\Backups。
- 测速目标已联网验证：BMCLAPI/Mojang/Modrinth 200，CurseForge 无 Key 返回 403（仍可测延迟）。
- 日志监视标注「+」（原版已有设置→日志页面）。

交付物：`dist/PCL+ 1.3.4.exe`（22.60 MB，SHA-256 `a5f30337ebb03aa5a69354a552aff9d19dd4f3c4f8c94fcfb84bd1641d0d52dd`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.3.3（2026-12-07）

- Modrinth 接口已联网实测通过：`/v2/version_file/{sha1}?algorithm=sha1` 返回 project_id/version_number/id；`/v2/projects?ids=` 返回 id/title；`/v2/project/{id}/version?game_versions&loaders` 返回数组含 version_number/date_published。
- 资源包格式修正适配 1.21.9+ 新写法：≥69（1.21.9）写 min_format=[major,minor] + max_format=major 并移除 pack_format/supported_formats；旧版仍写 pack_format。格式表补齐至 26.3=97.1（26.2=88.0、26.1=84.0、1.21.11=75.0、1.21.9=69.0、1.21.7=64、1.21.6=63）。超出版本表时给出警告。
- 性能参数预设新增「作用范围」：当前实例 / 全局（Config.Launch.JvmArgs + MemoryAllocationMode + CustomMemorySize）；还原逻辑也按范围区分。
- 按用户要求，原版已有功能统一标注「+」：实例备份、备份所选存档、截图打包、崩溃报告摘要、日志体检、模组更新检查、批量启停模组、连通测试；版本说明加入该约定说明。
- 已核对原版确实存在：资源管理可禁用模组（jar.disabled）、实例截图页、崩溃分析、实例导出。

交付物：`dist/PCL+ 1.3.3.exe`（22.59 MB，SHA-256 `d26b98d5ed5fcb8c8bdf265b19dd39740be39aef1b20539a0325f78374934640`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.3.2（2026-12-07）

- 实例工具新增 6 项：
  1. 性能参数预设：G1 / ZGC / Aikar / 仅内存 四套模板，写入 Config.Instance.JvmArgs + MemorySolution=2 + CustomMemorySize（GB→刻度换算 `_RamToTick`，修正了 >16GB 时误乘为除的 bug），附逐项说明与二次确认。
  2. 模组更新检查：按文件 SHA1 GET `/v2/version_file/{hash}?algorithm=sha1` 反查项目，再 GET `/v2/project/{id}/version?game_versions&loaders` 取最新，SignalR 无；SemaphoreSlim(4) 限流；批量取标题 `/v2/projects?ids=`。
  3. 资源包格式修正：版本→pack_format 表（1.21.5=55 … 1.6.1=1），降序匹配；文件夹直接改写 JSON，zip 用 ZipArchiveMode.Update 删旧建新；修改前列出清单二次确认。
  4. 实例诊断报告：汇总版本/加载器/内存/模组数/重复 ModID/缺失依赖/日志 ERROR 数/最近崩溃，一键复制或保存 txt。
  5. 批量启停模组：jar ↔ jar.disabled 重命名，禁用前二次确认。
  6. 服务器连通测试：TCP 连接 + 4 秒超时，支持 host:port，输出耗时与失败原因。
- 注意：本机沙箱无外网，Modrinth 查询逻辑未能实测；实现按官方文档端点编写并做了逐项异常兜底。

交付物：`dist/PCL+ 1.3.2.exe`（22.58 MB，SHA-256 `0f41804f35a66c77d19fdc6d9f6d74a98455c9467960f79f956eb3ea77e3aca8`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.3.1（2026-12-07）

- 图标替换为用户提供的 PCL+ 素材（蓝色六边形 + 白色 PCL + 橙色加号，自带透明背景）：alpha bbox 裁切留 4% 边距，预乘 alpha 缩放，生成 16~128 BMP 帧 + 256 PNG 帧的 ICO，同时更新 Images/icon.png（关于页用）。成品内 10 档图标数据逐一比对均在 exe 中。
- 版本特性列表重写：删除「百宝箱（回声洞/千万别点）」（原版已有），删除无增强的原版条目；按用户要求加入最近三项（依赖缺失检查、崩溃报告摘要、实例克隆），并保留主题/创作者工具/实例工具/登录直达入口等确属新增的条目。
- 主页提示文案同步去掉百宝箱措辞。

交付物：`dist/PCL+ 1.3.1.exe`（22.55 MB，SHA-256 `47b90194b04bc09d746ef0cb38ba9703c3208a3333ee67b3fb742f7f64a45258`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.3.0（2026-12-07）

- 自检卡片新增「检查依赖缺失」：收集已安装 ModID，解析 fabric.mod.json depends、quilt_loader.depends、Forge/NeoForge [[dependencies.*]] 的 mandatory 项（排除 minecraft/java/fabricloader 等内置 ID），列出缺失前置及其依赖方。
- 新增「崩溃报告」卡片：读取 crash-reports 最新 txt，提取 Description / Minecraft Version / 首个异常 / Mods 列表前 8 项。
- 新增「实例克隆」卡片：递归复制实例目录（排除 logs、crash-reports、debug，可按勾选排除 saves），复制后重命名 jar/json 为 `<新名>.jar/.json` 并替换 json 内 "id"，保证副本可直接在启动页选中。
- 版本号进位到 1.3.0（130）。

交付物：`dist/PCL+ 1.3.0.exe`（22.53 MB，SHA-256 `6ab65e6ec198e6f6e7e426484bc59604d59a2098e95c11cdbd58f83c204b1d9b`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.2.9（2026-12-07）

- 实例工具新增「自检」卡片，三项后台检查：
  1. 模组冲突：按 ModID（忽略大小写）分组，报出重复的组与对应 jar，并统计无法识别元数据的 jar 数。
  2. 资源包：扫描 resourcepacks 的文件夹与 zip，读取 pack.mcmeta 的 pack_format，标出缺失/无法解析的情况（不做版本匹配判断，避免误报）。
  3. 日志体检：优先 latest.log，否则取最新 *.log；正则 `\[(?:[^\]]*/)?(ERROR|WARN|FATAL|INFO)\]` 统计行数与等级，去重后列出前 8 条错误，并统计 Missing/Duplicate/Incompatible/Failed/Exception 命中次数。

交付物：`dist/PCL+ 1.2.9.exe`（22.52 MB，SHA-256 `92d872bb9b1d5eafd73c6c1183f233366df64475143817e1af9d017e4b67fef4`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.2.8（2026-12-07）

- 实例工具新增两张卡片：
  1. 实例体积分析：后台线程扫描 PathIndie 各一级子目录（跳过 versions/libraries/assets）+ 版本目录，输出文字条形图（█）+ 合计 + 体积最大前 10 文件；隔离实例下 PathIndie==PathInstance 时不再重复统计。
  2. 模组清单：解析 mods/*.jar 的 fabric.mod.json、quilt.mod.json、META-INF/(neo)forge.mods.toml、mcmod.info，导出 CSV（UTF-8 BOM，Excel 可直接打开）到 PCL\Backups。
- 创作者工具新增「生成 pack.png」：任意图片居中裁切为 64×64，可另存到资源包根目录，与资源包一并打包。

交付物：`dist/PCL+ 1.2.8.exe`（22.51 MB，SHA-256 `d025d01b6b4625900b2f86fb67e259414e408123f26b0809bab933561101dc51`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.2.7（2026-12-06）

- 修复「实例工具」左侧无图标：`SvgIcon="lucide/archive"` 不存在（内置图标包仅 88 个），改为 `lucide/file-archive`。
- 经验：SvgIcon 找不到对应 svg 时静默不显示，不报错；新增图标前需先确认 `PCL.Core/UI/Assets/IconPacks/lucide/<name>.svg` 存在。

交付物：`dist/PCL+ 1.2.7.exe`（22.50 MB，SHA-256 `dfe1908767e6d145055e41a6591b257bfadf3f5820307c9c3a1f6cddad3854da`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.2.6（2026-12-06）

- 新增工具页 `PageToolsInstance`（工具 → 实例工具，PageSubType.ToolsInstance=5，ModMain.frmToolsInstance）：
  1. 实例备份与还原：`ZipFile.CreateFromDirectory` 打包实例目录到 `PCL\Backups`；还原时解压为 `versions\<备份名>-restored-时间` 新副本，不覆盖现有实例。
  2. 世界存档：扫描 `instance.PathIndie + saves`，下拉选择后单独备份到 `PCL\Backups\Saves`。
  3. 截图相册：统计 `screenshots` 数量与体积，全部打包为 zip 到 `PCL\Backups\Screenshots`。
  4. 常用目录：游戏根/mod/config/logs/resourcepacks/实例文件目录一键打开（不存在则先创建）。
- 版本说明文案补充「实例工具」条目（四语言）。

交付物：`dist/PCL+ 1.2.6.exe`（22.50 MB，SHA-256 `77c574c77d8e58fb1a813409b4e6a11199437a5bcf3f4661b82e6ee469a865ba`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.2.5（2026-12-06）

- 创作者工具补齐 4 项：
  1. 资源包/数据包一键打包：`Microsoft.Win32.OpenFolderDialog` 选目录，写 pack.mcmeta（描述 + pack_format 可填），ZipArchive 逐文件打包到 `PCL\Creator\Packs`。
  2. 音效试听：`MediaPlayer` 直接播放 ogg/wav/mp3，MediaFailed 时提示缺少解码器；支持停止。
  3. 命令生成器：give/summon/tellraw 三种，目标、ID、数量、NBT/文本参数，生成即复制到剪贴板。
  4. 皮肤渲染图：64×64 与 64×32，按标准皮肤坐标取头/身/双臂/双腿正面，64×32 用镜像补齐左侧肢体，预览 + 导出 PNG 到 `PCL\Creator\Skins`。
- 按钮外观统一：格式化代码色块由原生 WPF Button 改为「色块 Border + 标准 MyButton」，所有操作按钮遵循原版 WrapPanel ItemHeight=50、Margin 0,0,15,15 的布局约定。
- 发布目录清理时发现用户曾直接运行 `dist\PCL+ 1.2.4.exe`，产物目录会生成 `PCL\` 运行数据；交付前需移出，避免把本机配置混入成品。

交付物：`dist/PCL+ 1.2.5.exe`（22.49 MB，SHA-256 `8ff3ea9815db834590f80fb140474d4432648bbadabf1a490b6d455896ca314d`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.2.4（2026-12-06）

- 新增工具页 `PageToolsCreator`（工具 → 创作者工具，PageSubType.ToolsCreator=4，ModMain.frmToolsCreator）：
  1. 原版资源提取：从当前实例 jar 解压 assets/minecraft/{textures|sounds|lang} 到 `PCL\Creator\<实例>\`。
  2. MC 文字图片生成器：优先读取 jar 内 `assets/minecraft/textures/font/ascii.png` 位图字体逐字渲染（6px 步进、可缩放 1-12、16 色 + 原版阴影），无字体时回退微软雅黑；输出到 `PCL\Creator\Text\`。
  3. 格式化代码速查：§0-§f 与 §k/l/m/n/o/r 色块，点击复制。
- 同步更新 `Update.CommunityNotice.Body` 与主页 `Launch.Right.CommunityHint.Message` 文案（新增主题/工具/百宝箱等说明）。
- 测试限制：启动器以管理员权限运行，普通权限下的合成鼠标事件被 UIPI 过滤，无法用自动点击验证新页面；仅做了编译与启动验证。

交付物：`dist/PCL+ 1.2.4.exe`（22.48 MB，SHA-256 `1f999a1a5ba59be9ba48dba065eae922865b2391400853dfa27f36dc7409996f`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.2.3（2026-12-05）

- 彩虹主题：ColorTheme 新增 RainbowStatic(4)/RainbowDynamic(5)；`_CalculateRainbowColors` 每 4 个相邻资源覆盖一段色环；动态由 DispatcherTimer（80ms）推进相位。
- 主题参数：`UiRainbowSpread`(0-360)、`UiRainbowChroma`(-100~100)、`UiRainbowSpeed`(1-100)，位于 设置→界面→主题 下方滑杆，静态/动态共用。
- 主题 UI 解除赞助面板（PanLauncherHide 不再显示），主题选项新增「彩虹（静态）/彩虹（动态）」。
- 百宝箱：设置→启动器→其他 新增卡片，「回声洞」（本地随机文本，可再听一次）与「千万别点」（5 次点击彩蛋，最后把主题切成动态彩虹 10 秒）。
- 遥测：`TelemetryService.IsTelemetrySupported = false`，不初始化 Sentry、不上报设备环境；首次启动不再询问，配置强制为 false；设置页开关置灰并注明原因。

交付物：`dist/PCL+ 1.2.3.exe`（22.46 MB，SHA-256 `c87c1317ce6fc8c0c2b2291eeeb59c56ea48344708b7b6a82cfa9726f0811e84`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.2.2（2026-12-05）

- 标题栏：去掉 PCL 后单独的白底 "+" 徽标，改为与 PCL 同描边风格的加号，仅在「默认」品牌模式显示；自定义文本/图片标题不再被追加 "+"。
- 更新：`UpdateManager` 所有更新源（MirrorChyan / Minio / GitHub）改为 `http://127.0.0.1/...`，移除 `IsPlusEdition` 早退守卫，更新设置与页面保持原样，检查必定失败即等于停用更新。
- 改名：语言包与代码字符串中 550 处 "PCL CE" → "PCL+"（保留两处声明文案与关于页的 PCL CE 署名）；UA 改 `PCL-Plus/版本`，联机 Vendor 改 `PCL Plus 版本`，语言编辑器横幅改 `PCL Plus`，崩溃日志文件名改 `PCL Plus 启动器日志.txt`。
- 关于页：新增 PCL+ 条目（图标/名称/维护者/「查看开源代码」按钮，地址暂未公布时提示），保留龙腾猫跃、PCL Community 与 PCL2-CE 源码链接。
- 功能恢复：`RestrictedFeaturePolicy` 不再按地区拦截，客户端下载/安装/整合包等功能恢复为 PCL 原版行为。
- 离线皮肤：`ModSkin.SelectOfflineSkin` 选择本地 PNG，保存到 `PCL\CustomSkin\<UUID>.png`，`SkinLegacyLoad` 优先读取；账号卡「更换皮肤」对离线档案可用。
- 正版登录页底部新增「使用离线登录 / 使用第三方登录」切换链接（PCL 原版式样）。

交付物：`dist/PCL+ 1.2.2.exe`（22.45 MB，SHA-256 `171d3d3351de92e8732e3ee3491a520d510894bdf39a355f926a01adab95cb26`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。

## v1.2.1（2026-12-05）

- 按用户要求取消顶部的「正版/第三方/离线」三键切换条，恢复 PCL CE 原有登录区域结构；登录方式切换沿用原版弹窗（`ProfileUi.CreateProfile` → `MyMsgBoxSelect`，入口为档案页「+」）。
- 离线登录页底部改为「返回 / 第三方登录 / 创建」三按钮，第三方登录直达 `PageLoginAuth`（含验证服务器选择），无需进入实例设置。
- 版本号改为 1.2.1（metadata base=1.2.1, code=121；csproj AssemblyVersion/FileVersion=1.2.1.0）。
- 交付约定：每次修改另存为新的版本号文件，成品目录 `D:/PCL-Plus/dist`，命名 `PCL+ <版本>.exe`，不覆盖既有版本。

交付物：`dist/PCL+ 1.2.1.exe`（22.45 MB，SHA-256 `c84a030a5db2539478e520f8e99f53351d5975f83d1bc0df39d3ec5a9562d3da`）；1.9.6 之前的历史版本仅保留成品 exe，未保存源码快照。
