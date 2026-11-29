# LORModingBase-relocalized

《Library Of Ruina》（废墟图书馆）可视化模组编辑器的中文本地化与 Workshop / BaseMod 适配版本。

**平台：Windows**，推荐 Windows 10/11。当前已验收版本：**Windows · 2026.11.30**。

[下载 Windows 发行包](https://github.com/huyuce/LORModingBase-relocalized/releases/tag/windows-2026.11.30) · [Windows 使用指南](docs/USER-GUIDE.md) · [更新代码与功能](docs/releases/windows-2026.11.30.md)

## 下载与启动

1. 从 Releases 下载带 **Windows** 标识的离线 ZIP，完整解压后运行 `Start.cmd`。
2. 包内提供 Roslyn C# 编译器、编辑器资源和微软 .NET Framework 4.8 离线安装程序，无需另装 Visual Studio、Python 或 NuGet。已安装兼容运行时的系统不会重复安装。
3. 首次运行选择游戏目录，通过 Steam 订阅并启用 [BaseMod for Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=2603522001)，以模组模式进入一次游戏主菜单，再返回向导重新检测。

游戏 DLL 和 BaseMod 由本机 Steam 安装提供，不包含在编辑器发行包中。依赖清单、文件位置和安装排查见 [INSTALL.txt](distribution/INSTALL.txt)。

## 当前功能

- **原界面兼容读取第三方模组**：书页、接待、敌人、卡组、掉落、被动及部分 Buff / 效果信息；支持自定义 XML 文件名、分文件、命名空间和多语言目录。
- **按来源设置权限**：确认游戏路径后自动定位对应 Steam 库及同盘创意工坊目录。游戏 `Mods` 内普通编辑，创意工坊内默认只读；确认警告后开放可安全写回的字段。
- **保留未知数据**：只合并实际编辑的字段，保留扩展节点、未知属性、注释和文件归属；未改动的文件不重写。冲突拒绝覆盖，同组多文件写入失败回滚，备份放在 `Source/EditorBackups`。
- **外部 DLL 元数据**：显示类型、方法、依赖和约定调用 ID，并提示无法完整解析的内容；不执行外部代码，不把编译后的 DLL 当作代码块工程。
- **DLL 代码块与子链接**：中文助手、父块高亮、可连接子块筛选与搜索、执行顺序调整和入门预设。共 598 块，包含四类核心基础类的 287 个可覆写接口。
- **Buff 与编译修复**：自定义 Buff 添加/叠层回调、对象上下文和参数校验；编译失败保留上次可用 DLL。高级选择器包含原版关键词及状态类。
- **独立本地化与故事线**：独立中英等语言文件、运行时语言切换模板；统一比例的故事线迷你地图、自定义图标、1～3 个入口节点及舞台/BGM 模板。

具体边界与操作见 [外部模组规则](distribution/EXTERNAL-MODS.txt)、[代码块指南](distribution/DLL-BLOCKS.txt)、[完整接口目录](distribution/GAME-API.txt) 和 [故事线指南](distribution/STORYLINE.txt)。

## 工作空间与验证

直接制作的工程位于游戏的 `LibraryOfRuina_Data/Mods`，生成 DLL 位于工程的 `Assemblies`。独立导出工程与配置位于 `%LOCALAPPDATA%/LORModingBase`。旧工程可复制到相应目录，原文件不会被自动删除。

本轮新增可视化/权限/目录检查 66 项与字段保存检查 15 项，共 **81 项通过**；原兼容读取、DLL 代码块、接口编译、本地化和启动回归通过。四个真实模组的原界面展示及浏览前后文件哈希已验证。发行包再次通过 66 项可视化、15 项保存与 31 项启动检查，1513 个载荷文件哈希校验通过。

动态注册、Harmony、加密和 AssetBundle 内容不能完整推断；静态显示及编译检查不替代游戏中的完整战斗和第三方组合验收。详细记录见 [VALIDATION.txt](distribution/VALIDATION.txt)。

## 从源码构建

需要 Visual Studio 2022 / MSBuild、.NET 桌面开发组件与 .NET Framework 4.7.2 开发包。源码与 NuGet 依赖通过项目文件还原；游戏及 BaseMod 引用来自本机安装。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Build-Release.ps1
powershell -NoProfile -Sta -ExecutionPolicy Bypass -File tests/Regression.Tests.ps1
powershell -NoProfile -Sta -ExecutionPolicy Bypass -File tests/VisualImport.Tests.ps1
powershell -NoProfile -Sta -ExecutionPolicy Bypass -File tests/XmlSourcePatch.Tests.ps1
```

验证脚本基于本机游戏、工坊样例及临时副本。运行端到端脚本前，需要准备脚本引用的样例目录并检查参数或脚本内的本地路径；构建应用本身不需要这些本地参考资料。本地反编译资料、工坊样例、原始发布与回归输出不上传仓库。发行 ZIP 作为 Windows Release 附件发布。

感谢原作者 optimalc；中文本地化：HY。

Modifications in this fork are Copyright (C) 2025 HY.

Copyright (C) optimalc.

This project continues to be distributed under the GPLv3 license; see [LICENSE](LICENSE).
