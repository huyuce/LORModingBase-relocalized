codex测试模组 / Codex Test Reception

用途：用 LOR Moding Base 的 XML 数据模型、可视化节点生成器及内置编译器，
验证当前游戏中的接待、书页、模块化被动、本地化、舞台与 BGM、掉落和烧书流程。
包 ID：codex.lormodingbase.reception.20261128

如何测试
1. 从 Steam 选择模组模式，勾选 BaseMod 和“codex测试模组 / Codex Test Reception”。
2. 在邀请函界面启用“创意工坊接待/自定义接待”开关，再放入下述书籍。
   若多个模组共用此配方，在候选列表选择“Codex接待测试”或“Codex Reception Test”。
   邀请条件为1本原版“某本书”（ID 31，初始提供的那本书），不要再放其他书。
   这是指定书名配方，不按书籍等级或稀有度匹配。
3. 单波次，单敌人；可上场最多3名司书，只使用1层。
   来宾：45体力、24混乱、速度1–3、1颗速度骰、全部普通抗性。
4. 波次开始应切换为借用的背景与地板，并播放 CodexTestBgm.wav。
   为观察被动，先进行1–2幕，再击败来宾。
5. 三个被动：幕初恢复1光芒+抽1书页；全部骰子威力+1；命中恢复1体力。
   均为编辑器的父节点→事件节点→效果/探针子节点生成。
6. 胜利后确认获得“测试来宾之书 / Book of the Probe Guest”，通常至少3本。
   烧掉3本，检查核心书页和三种战斗书页是否进入库存。
   采用游戏原生掉落池，核心书页为唯一稀有度、最多1张；不直接向存档发放奖励。
7. 装备“探针记录员之页”，再带上三种战斗书页进行一次测试，检查被动也能用于司书。
8. 本次更新后先完全退出并重启一次游戏，以加载更新的DLL。
   之后在游戏标题界面的设置中选择“简体中文”或“English”并应用。
   BaseMod会按当前游戏语言重载文件，无需每次切换语言都重启游戏。
   中文模式只显示中文名称与描述，英文模式只显示英文；未翻译语言回退至英文。

本地化编辑
- 模组根目录Localize/cn与Localize/en分别存放独立文本。
- 在编辑器的核心、战斗书页、舞台、敌人、掉落、被动面板选择cn或en编写对应文本。
  这些按钮选择正在编辑的文本文件；游戏设置中的语言决定运行时显示哪套文本。
- BasemodConfig.xml明确启用本地化，默认语言为en。
- 一键模板“游戏语言切换支持”修复当前BaseMod重复加载核心书页文本时的旧缓存。
  测试模组已包含该模板，不要再生成一份重复的支持DLL。
- 旧版Assemblies/Localize已归档到Source/EditorBackups/LegacyLocalization-20261129。

ID清单
- 接待 930401；敌人 930301；敌方核心 930201；可获取核心 930202。
- 战斗书页 930101 轻击、930102 刺击、930103 防御；敌方卡组930201，共9张。
- 掉落书籍/卡牌掉落表 930501；被动 930601、930602、930603。

日志反馈
- 原生：%USERPROFILE%\AppData\LocalLow\Project Moon\LibraryOfRuina\Player.log
- 同一探针内容另存本模组 Logs\CodexProbe-日期-时间.log，方便单独回传。
- 如有地图异常，同时提供本模组 InvitationMap-error.log（存在时）。
- 请在退出游戏后、下次启动前保留 Player.log，避免被下一次启动覆盖。
- 所有自定义节点以 [CODEX-RECEPTION] 开头；GAME_ERROR 会保留错误与堆栈。
- [LOR-LOCALIZE]记录每次本模组语言重载；LOCALIZATION_FILES记录实际语言目录。
  BURN_ERROR记录烧书异常；场外无关的全局错误不再仅凭旧接待ID归入本模组。
- 主要阶段：INIT → PROBES_READY → MAP_CREATE/MAP_REGISTERED → IMAGE_APPLIED →
  AUDIO_QUEUED/AUDIO_LOAD_START/AUDIO_REQUEST_DONE/AUDIO_DECODED/BGM_ASSIGNED →
  MAP_SWITCH/AUDIO_STATE → BATTERY/POWER/REPAIR/PAGE_ID → GUEST_DIED →
  ENEMY_BOOK_DROP → RESULT_ENTER/RESULT_EXIT → DROP_BOOK_INVENTORY →
  BURN_ENTER → CORE_PAGE_INVENTORY/COMBAT_CARD_INVENTORY → BURN_EXIT。
  实际顺序取决于 Unity 加载和游戏结算；AUDIO_STATE 的 playing=True 才是播放状态证据。

编辑器工程
- SourceFiles\CodexModularPassives.json：三个被动的可视化父子节点工程。
- SourceFiles\CodexReceptionProbe.json：包含被动、接待探针和一键地图模板的完整工程。
- Source\*.cs：编辑器生成源码与探针源码；TemplateParameters.json 为模板参数记录。
- Assemblies\CodexReceptionProbe.dll：编辑器编译生成的运行 DLL。
- 重新编译完整工程使用命名空间 CodexReceptionProbe；避免同时编译被动子工程，
  否则同名脚本会重复加载。子工程仅用于查看与修改被动节点。

本地借用资源（仅用于此次本机验收）
- 背景、地板、BGM：现有“测试工程”模组 Resource\InvitationMap\测试工程。
  原文件分别为 Background.png、Floor.png、BGM1.wav；BGM副本改名CodexTestBgm.wav。
- 三张卡图：仓库自带官方 ModSample 的 Zwei2.png、Zwei3.png、Zwei4.png。
- 未修改资源提供者的文件。未打包其他模组 DLL，也未改动游戏 Managed 或原有存档。
- 用户已验证背景、BGM与被动；原生日志证实胜利后获得3本书，3次烧书得到核心与卡牌。
  本次修复后的语言切换仍待游戏内复测；配置、真实读取器和编辑器检查已通过。
