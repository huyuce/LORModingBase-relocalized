using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Mono.Cecil;

namespace LORModingBase.DM
{
    public sealed class ExternalModEntry
    {
        public string Category { get; set; }
        public string Id { get; set; }
        public string Name { get; set; }
        public string Language { get; set; }
        public string Source { get; set; }
        public string Details { get; set; }
        public string Xml { get; set; }
        internal XElement Element;
    }

    internal sealed class ExternalXmlFile
    {
        public string Path;
        public string Root;
        public string Language;
        public string Category;
    }

    internal sealed class ExternalModWorkspace
    {
        public static ExternalModWorkspace Current { get; private set; }
        public static bool IsCurrent { get { return Current != null && !string.IsNullOrEmpty(Config.CurrentWorkingDirectory)
            && Current.Root.TrimEnd('\\', '/').Equals(Path.GetFullPath(Config.CurrentWorkingDirectory).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); } }
        public string Root { get; private set; }
        public string Title { get; private set; }
        public string PackageId { get; private set; }
        public List<ExternalModEntry> Entries { get; private set; } = new List<ExternalModEntry>();
        public List<string> Warnings { get; private set; } = new List<string>();
        private readonly List<ExternalXmlFile> xmlFiles = new List<ExternalXmlFile>();
        private readonly HashSet<string> scriptTypes = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> opaqueAssemblies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool IsOpaqueAssembly(string path) { return opaqueAssemblies.Contains(Path.GetFullPath(path)); }

        private static readonly Dictionary<string, string> categories = new Dictionary<string, string>
        {
            { "BookXmlRoot", "核心书页" }, { "DiceCardXmlRoot", "战斗书页" },
            { "StageXmlRoot", "接待" }, { "EnemyUnitClassRoot", "敌方单位" },
            { "DeckXmlRoot", "卡组" }, { "BookUseXmlRoot", "烧书奖励" },
            { "CardDropTableXmlRoot", "战斗书页掉落" }, { "PassiveXmlRoot", "被动" },
            { "BookDescRoot", "核心书页文本" }, { "BattleCardDescRoot", "战斗书页文本" },
            { "StageNameRoot", "接待文本" }, { "CharactersNameRoot", "敌方单位文本" },
            { "PassiveDescRoot", "被动文本" }, { "BattleCardAbilityDescRoot", "书页效果文本" },
            { "BattleEffectTextRoot", "Buff 文本" }, { "BattleEffectTextRootExtra", "Buff 文本" },
            { "EtcTextRoot", "其他文本" }, { "localize", "其他文本" }
        };

        public static string ResolveRoot(string path)
        {
            path = Path.GetFullPath(path);
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException("模组目录不存在：" + path);
            if (File.Exists(Path.Combine(path, "StageModInfo.xml"))
                || new[] { "Data", "StaticInfo", "Assemblies" }.Any(name => Directory.Exists(Path.Combine(path, name))))
                return path;
            var candidates = Directory.GetDirectories(path).Where(dir =>
                (File.GetAttributes(dir) & FileAttributes.ReparsePoint) == 0
                && (File.Exists(Path.Combine(dir, "StageModInfo.xml"))
                    || Directory.Exists(Path.Combine(dir, "Data")) || Directory.Exists(Path.Combine(dir, "StaticInfo")))).ToList();
            if (candidates.Count == 1) return candidates[0];
            if (candidates.Count > 1)
                throw new InvalidDataException("所选目录包含多个模组，请选择其中一个子目录：\n" + string.Join("\n", candidates));
            // 没有清单的旧模组仍允许按 XML 根元素识别。
            return path;
        }

        public static void OpenCurrent()
        {
            var workspace = new ExternalModWorkspace { Root = Path.GetFullPath(Config.CurrentWorkingDirectory) };
            workspace.Title = Path.GetFileName(workspace.Root);
            workspace.PackageId = workspace.Title;
            workspace.Scan();
            Current = workspace;
        }

        public static void Clear() { Current = null; }

        public static string Describe(string category, string id, string packageId = "")
        {
            if (!IsCurrent || packageId == "@origin") return null;
            if (!string.IsNullOrEmpty(packageId) && packageId != Current.PackageId)
                return "[" + packageId + "] ID " + id;
            var entry = Current.Entries.FirstOrDefault(item => item.Category == category && item.Id == id);
            return entry == null ? null : First(entry.Name, category + " ID " + id);
        }

        public static XDocument ReadXml(string path)
        {
            using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }

        public static string ReadSource(byte[] content)
        {
            using (var xml = new XmlTextReader(new MemoryStream(content)) { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })
            {
                xml.MoveToContent();
                using (var reader = new StreamReader(new MemoryStream(content), xml.Encoding, true))
                    return reader.ReadToEnd();
            }
        }

        private IEnumerable<string> EnumerateFiles(string directory)
        {
            string[] files;
            string[] folders;
            try { files = Directory.GetFiles(directory); folders = Directory.GetDirectories(directory); }
            catch (Exception ex) { Warnings.Add("目录无法读取：" + directory + "；" + ex.Message); yield break; }
            foreach (string file in files)
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0) yield return file;
            foreach (string folder in folders.OrderBy(value => value, StringComparer.OrdinalIgnoreCase))
            {
                string name = Path.GetFileName(folder);
                if (new[] { ".git", "Source", "SourceFiles", "bin", "obj", "EditorBackups" }.Contains(name, StringComparer.OrdinalIgnoreCase)
                    || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) continue;
                if (File.Exists(Path.Combine(folder, "StageModInfo.xml")))
                {
                    Warnings.Add("跳过嵌套模组，请单独打开：" + Relative(folder));
                    continue;
                }
                foreach (string file in EnumerateFiles(folder)) yield return file;
            }
        }

        private void Scan()
        {
            var files = EnumerateFiles(Root).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (string path in files.Where(path => new[] { ".xml", ".txt" }.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)))
            {
                // 普通说明文档不是损坏的 XML，不计入错误。
                try
                {
                    if (path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                    {
                        using (var reader = new StreamReader(path, true))
                        {
                            int value; do { value = reader.Read(); } while (value >= 0 && char.IsWhiteSpace((char)value));
                            if (value != '<') continue;
                        }
                    }
                    ReadData(path);
                }
                catch (Exception ex) { Warnings.Add("XML 未加载：" + Relative(path) + "；" + ex.Message); }
            }
            foreach (string path in files.Where(path => path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
                ReadDll(path);
            AttachLocalizedText();
            CheckScripts();
            Warnings.Insert(0, "外部 DLL 仅读取元数据，不执行代码；不能还原为可视化代码块。动态注册、Harmony 补丁、AssetBundle 内数据可能无法识别。");
            if (!xmlFiles.Any(file => categories.ContainsKey(file.Root)))
                Warnings.Add("未找到可识别的静态数据。模组可能由 DLL 动态生成内容，或使用尚不支持的格式。");
        }

        private string Relative(string path) { return path.Substring(Root.TrimEnd('\\', '/').Length).TrimStart('\\', '/'); }
        private static string Value(XElement node, string name)
        {
            return node.Elements().FirstOrDefault(child => child.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value.Trim() ?? "";
        }
        private static string IdOf(XElement node)
        {
            return node.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName.Equals("id", StringComparison.OrdinalIgnoreCase)
                || attribute.Name.LocalName.Equals("BookID", StringComparison.OrdinalIgnoreCase))?.Value.Trim() ?? "";
        }
        private string LanguageOf(string path)
        {
            string[] parts = Relative(path).Split('\\', '/');
            for (int i = 0; i + 1 < parts.Length; i++)
                if (parts[i].Equals("Localize", StringComparison.OrdinalIgnoreCase) || parts[i].Equals("LocalizeBase", StringComparison.OrdinalIgnoreCase))
                    return parts[i + 1];
            return "Data";
        }

        private void ReadData(string path)
        {
            XElement root = ReadXml(path).Root;
            if (root == null) return;
            string rootName = root.Name.LocalName;
            string language = LanguageOf(path);
            var file = new ExternalXmlFile { Path = path, Root = rootName, Language = language };
            xmlFiles.Add(file);
            if (Path.GetFileName(path).Equals("StageModInfo.xml", StringComparison.OrdinalIgnoreCase))
            {
                XElement workshop = root.Elements().FirstOrDefault(element => element.Name.LocalName == "Workshop");
                if (workshop != null)
                {
                    Title = string.IsNullOrEmpty(Value(workshop, "Title")) ? Title : Value(workshop, "Title");
                    PackageId = string.IsNullOrEmpty(Value(workshop, "ID")) ? PackageId : Value(workshop, "ID");
                }
            }
            string category;
            if (!categories.TryGetValue(rootName, out category))
            {
                Entries.Add(new ExternalModEntry { Category = "其他 XML", Id = rootName, Name = Path.GetFileName(path),
                    Source = Relative(path), Language = language, Xml = root.ToString(), Details = "未套用编辑器结构，保留原始内容。" });
                return;
            }
            // 多种本地化内容会复用 CharactersNameRoot，必须按已知语义目录区分，不能混合 ID。
            string[] folders = Relative(path).Split('\\', '/');
            if (rootName == "CharactersNameRoot" || rootName == "localize")
            {
                if (folders.Contains("StageName", StringComparer.OrdinalIgnoreCase)) category = "接待文本";
                else if (folders.Contains("DropBooks", StringComparer.OrdinalIgnoreCase)) category = "烧书奖励文本";
            }
            file.Category = category;
            // 本地化列表通常多包一层容器；按有 ID 的节点查找，避免依赖文件名或前缀。
            foreach (XElement element in root.Descendants().Where(element => IdOf(element) != ""
                && (element.Parent == root || !element.Ancestors().TakeWhile(parent => parent != root).Any(parent => IdOf(parent) != ""))))
            {
                Entries.Add(new ExternalModEntry { Category = category, Id = IdOf(element), Language = language,
                    Name = First(Value(element, "LocalizedName"), Value(element, "Name"), Value(element, "BookName")),
                    Source = Relative(path), Element = element, Xml = element.ToString(),
                    Details = "节点：" + element.Name.LocalName + "\n" + element.ToString() });
            }
        }

        private static string First(params string[] values) { return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value) && value != "-1") ?? ""; }

        private void AttachLocalizedText()
        {
            var groups = Entries.Where(entry => entry.Category.EndsWith("文本")).GroupBy(entry => entry.Category + "\0" + entry.Id)
                .ToDictionary(group => group.Key, group => group.OrderBy(entry => entry.Language.Equals(Config.config.localizeOption, StringComparison.OrdinalIgnoreCase) ? 0 :
                    entry.Language.Equals("cn", StringComparison.OrdinalIgnoreCase) ? 1 : entry.Language.Equals("en", StringComparison.OrdinalIgnoreCase) ? 2 : 3).ToList());
            foreach (var text in groups.Values.SelectMany(group => group))
                if (string.IsNullOrEmpty(text.Name)) text.Name = text.Element?.Value.Trim() ?? "";
            foreach (var entry in Entries.Where(entry => entry.Element != null && !entry.Category.EndsWith("文本")))
            {
                List<ExternalModEntry> texts = null;
                foreach (string id in new[] { Value(entry.Element, "TextId"),
                    entry.Category == "敌方单位" ? Value(entry.Element, "NameID") : "", entry.Id }.Where(id => id != "" && id != "-1").Distinct())
                {
                    if (groups.TryGetValue(entry.Category + "文本\0" + id, out texts)) break;
                    if (entry.Category == "烧书奖励" && groups.TryGetValue("其他文本\0" + id, out texts)) break;
                }
                if (texts == null) continue;
                entry.Name = First(texts[0].Name, entry.Name);
                entry.Details += "\n\n本地化：\n" + string.Join("\n\n", texts.Select(text => "[" + text.Language + "] " + text.Xml));
            }
        }

        private void ReadDll(string path)
        {
            if (!File.Exists(Path.Combine(Root, "SourceFiles", Path.GetFileNameWithoutExtension(path) + ".json"))) opaqueAssemblies.Add(path);
            try
            {
                using (var assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { ReadSymbols = false, InMemory = true }))
                {
                    var types = assembly.MainModule.GetTypes().ToList();
                    foreach (TypeDefinition type in types) scriptTypes.Add(type.Name);
                    var references = string.Join("\n", assembly.MainModule.AssemblyReferences.Select(reference => reference.FullName));
                    Entries.Add(new ExternalModEntry { Category = "DLL", Id = assembly.Name.Name, Name = assembly.Name.Version.ToString(),
                        Source = Relative(path), Language = "—", Details = "程序集：" + assembly.Name.FullName + "\n依赖：\n" + references + "\n\n未执行程序集。外部代码不能还原为代码块。" });
                    foreach (TypeDefinition type in types)
                    {
                        TypeReference baseType = type.BaseType;
                        string category = "";
                        var seen = new HashSet<string>();
                        // 只追溯同一程序集内的继承，不加载外部依赖或调用类型初始化器。
                        while (baseType != null && seen.Add(baseType.FullName))
                        {
                            if (baseType.Name == "PassiveAbilityBase") { category = "DLL 被动"; break; }
                            if (baseType.Name == "BattleUnitBuf") { category = "DLL Buff"; break; }
                            if (baseType.Name == "DiceCardSelfAbilityBase") { category = "DLL 书页效果"; break; }
                            if (baseType.Name == "DiceCardAbilityBase") { category = "DLL 骰子效果"; break; }
                            if (baseType.Name == "MapManager") { category = "DLL 舞台"; break; }
                            if (baseType.Name == "EnemyTeamStageManager") { category = "DLL 接待管理"; break; }
                            if (baseType.Name == "ModInitializer") { category = "DLL 初始化"; break; }
                            if (baseType.Name == "BehaviourActionBase") { category = "DLL 动作"; break; }
                            baseType = types.FirstOrDefault(candidate => candidate.FullName == baseType.FullName)?.BaseType;
                        }
                        if (category == "" && !new[] { "PassiveAbility_", "BattleUnitBuf_", "DiceCardSelfAbility_", "DiceCardAbility_" }.Any(prefix => type.Name.StartsWith(prefix, StringComparison.Ordinal))) continue;
                        if (category == "") category = "DLL 效果（基类未解析）";
                        int separator = type.Name.IndexOf('_');
                        string id = separator < 0 ? "（无约定 ID）" : type.Name.Substring(separator + 1);
                        var getters = type.Methods.Where(method => method.HasBody && (method.Name == "get_keywordId" || method.Name == "get_keywordIconId"))
                            .Select(method => method.Name + ": " + string.Join(", ", method.Body.Instructions.Where(instruction => instruction.OpCode.Code == Mono.Cecil.Cil.Code.Ldstr).Select(instruction => (string)instruction.Operand)));
                        Entries.Add(new ExternalModEntry { Category = category, Id = id, Name = type.FullName, Source = Relative(path), Language = "—",
                            Details = "类型：" + type.FullName + "\n基类：" + type.BaseType?.FullName + "\n约定调用 ID / 后缀：" + id
                                + "\n方法：\n" + string.Join("\n", type.Methods.Where(method => !method.IsConstructor).Select(method => method.FullName))
                                + "\n文本 / 图标常量（静态提取）：\n" + string.Join("\n", getters)
                                + "\n\n警告：仅显示元数据与约定 ID，不能证明运行时注册成功或还原效果代码。" });
                    }
                }
            }
            catch (Exception ex) { Warnings.Add("DLL 元数据无法读取：" + Relative(path) + "；" + ex.Message); }
        }

        private void CheckScripts()
        {
            foreach (var entry in Entries.Where(entry => entry.Element != null && !entry.Category.EndsWith("文本")))
            {
                var calls = entry.Element.Descendants().Where(element => element.Name.LocalName == "Script")
                    .Select(element => (element.Parent?.Name.LocalName == "Passive" ? "PassiveAbility_" : "DiceCardSelfAbility_") + element.Value.Trim())
                    .Concat(entry.Element.Descendants().Attributes().Where(attribute => attribute.Name.LocalName == "Script").Select(attribute => "DiceCardAbility_" + attribute.Value.Trim()))
                    .Where(name => !name.EndsWith("_", StringComparison.Ordinal)).Distinct().ToList();
                if (entry.Category == "被动") calls.Add("PassiveAbility_" + First(Value(entry.Element, "Script"), entry.Id));
                if (calls.Count > 0) entry.Details += "\n\n调用类型（约定匹配）：\n" + string.Join("\n", calls.Distinct().Select(call => call + (scriptTypes.Contains(call) ? " [在模组 DLL 中找到]" : " [未在模组 DLL 中找到；可能来自原版、依赖或动态注册]")));
            }
        }

        public string Summary
        {
            get { return Title + "\nPackage ID：" + PackageId + "\n目录：" + Root + "\n"
                + string.Join("　", Entries.GroupBy(entry => entry.Category).Select(group => group.Key + " " + group.Count()))
                + "\n\n读取提示：\n" + string.Join("\n", Warnings); }
        }

        public void ApplyToEditData()
        {
            Load(ref EditGameData_BookInfos.StaticEquipPage, "BookXmlRoot");
            Load(ref EditGameData_BookInfos.StaticDropBook, "BookUseXmlRoot");
            Load(ref EditGameData_CardInfos.StaticCard, "DiceCardXmlRoot");
            Load(ref EditGameData_CardInfos.StaticCardDropTable, "CardDropTableXmlRoot");
            Load(ref EditGameData_StageInfo.StaticStageInfo, "StageXmlRoot");
            Load(ref EditGameData_EnemyInfo.StaticEnemyUnitInfo, "EnemyUnitClassRoot");
            Load(ref EditGameData_DeckInfo.StaticDeckInfo, "DeckXmlRoot");
            Load(ref EditGameData_PassiveInfo.StaticPassiveList, "PassiveXmlRoot");
            Load(ref EditGameData_BookInfos.LocalizedBooks, "BookDescRoot", true);
            Load(ref EditGameData_CardInfos.LocalizedBattleCards, "BattleCardDescRoot", true);
            Load(ref EditGameData_StageInfo.LocalizedStageName, "StageNameRoot", true);
            Load(ref EditGameData_EnemyInfo.LocalizedCharactersName, "CharactersNameRoot", true);
            Load(ref EditGameData_PassiveInfo.LocalizedPassiveDesc, "PassiveDescRoot", true);
            Load(ref EditGameData_CardAbilityInfo.LocalizedCardAbility, "BattleCardAbilityDescRoot", true);
            Load(ref EditGameData_Buff.LocalizedBuff, "BattleEffectTextRoot", true);
            ApplyTextMode(ref EditGameData_BookInfos.LocalizedBooks, "Books", Config.config.criticalPageTextMode, GameInfos.localizeInfos["Books"]);
            ApplyTextMode(ref EditGameData_CardInfos.LocalizedBattleCards, "BattlesCards", Config.config.cardTextMode, GameInfos.localizeInfos["BattlesCards"]);
            ApplyTextMode(ref EditGameData_StageInfo.LocalizedStageName, "StageName", Config.config.stageTextMode, GameInfos.localizeInfos["StageName"]);
            ApplyTextMode(ref EditGameData_EnemyInfo.LocalizedCharactersName, "CharactersName", Config.config.enemyTextMode, GameInfos.localizeInfos["CharactersName"]);
            ApplyTextMode(ref EditGameData_DropBookInfo.LocalizedDropBookName, "DropBooks", Config.config.dropBookTextMode, GameInfos.localizeInfos["etc"]);
            ApplyTextMode(ref EditGameData_PassiveInfo.LocalizedPassiveDesc, "PassiveDesc", Config.config.passiveTextMode, GameInfos.localizeInfos["PassiveDesc"]);
        }

        private void ApplyTextMode(ref XmlData target, string folder, string mode, XmlData fallback)
        {
            if (string.IsNullOrEmpty(mode) || mode.Equals("Data", StringComparison.OrdinalIgnoreCase)) return;
            target = LoadTextForMode(folder, mode) ?? new XmlData(fallback);
        }

        public static void CaptureVisualBaselines()
        {
            if (!IsCurrent) return;
            foreach (var data in new[] { EditGameData_BookInfos.StaticEquipPage, EditGameData_BookInfos.StaticDropBook,
                EditGameData_CardInfos.StaticCard, EditGameData_CardInfos.StaticCardDropTable, EditGameData_StageInfo.StaticStageInfo,
                EditGameData_EnemyInfo.StaticEnemyUnitInfo, EditGameData_DeckInfo.StaticDeckInfo, EditGameData_PassiveInfo.StaticPassiveList,
                EditGameData_BookInfos.LocalizedBooks, EditGameData_CardInfos.LocalizedBattleCards, EditGameData_StageInfo.LocalizedStageName,
                EditGameData_EnemyInfo.LocalizedCharactersName, EditGameData_PassiveInfo.LocalizedPassiveDesc,
                EditGameData_DropBookInfo.LocalizedDropBookName, EditGameData_CardAbilityInfo.LocalizedCardAbility, EditGameData_Buff.LocalizedBuff })
                data?.CaptureVisualBaseline();
        }

        public XmlData LoadTextForMode(string folder, string language)
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
                { "Books", "核心书页文本" }, { "BattlesCards", "战斗书页文本" }, { "StageName", "接待文本" },
                { "CharactersName", "敌方单位文本" }, { "DropBooks", "烧书奖励文本" }, { "etc", "烧书奖励文本" },
                { "PassiveDesc", "被动文本" } };
            string category;
            if (!names.TryGetValue(folder, out category)) return null;
            var files = xmlFiles.Where(file => file.Category == category && file.Language.Equals(language, StringComparison.OrdinalIgnoreCase)).ToList();
            if (files.Count == 0 && category == "烧书奖励文本")
                files = xmlFiles.Where(file => file.Category == "其他文本" && file.Language.Equals(language, StringComparison.OrdinalIgnoreCase)).ToList();
            return files.Count == 0 ? null : new XmlData(files.Where(file => file.Root == files[0].Root).Select(file => file.Path).ToList());
        }

        private void Load(ref XmlData target, string root, bool localized = false)
        {
            var files = xmlFiles.Where(file => localized ? file.Category == categories[root] : file.Root == root).ToList();
            if (localized)
            {
                string language = new[] { Config.config.localizeOption, "cn", "en", "kr", "jp", "Data" }
                    .FirstOrDefault(lang => files.Any(file => file.Language.Equals(lang, StringComparison.OrdinalIgnoreCase)))
                    ?? files.FirstOrDefault()?.Language;
                files = files.Where(file => file.Language.Equals(language, StringComparison.OrdinalIgnoreCase)).ToList();
                string actualRoot = files.Any(file => file.Root == root) ? root : files.FirstOrDefault()?.Root;
                files = files.Where(file => file.Root == actualRoot).ToList();
            }
            if (files.Count == 0) return;
            try { target = new XmlData(files.Select(file => file.Path).ToList()); }
            catch (Exception ex) { Warnings.Add("仅兼容浏览，未套用旧编辑器结构：" + root + "；" + ex.Message); }
        }

        public void SaveXml(string relativePath, byte[] expectedContent, string text)
        {
            if (!Root.Equals(Path.GetFullPath(Config.CurrentWorkingDirectory), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("当前工作空间已切换，请重新打开模组后再修改。");
            WorkspaceAccess.AssertWritable(Path.Combine(Root, relativePath));
            string path = Path.GetFullPath(Path.Combine(Root, relativePath));
            if (!xmlFiles.Any(file => file.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("只能保存本次已识别的原始 XML 文件。");
            if (!File.ReadAllBytes(path).SequenceEqual(expectedContent))
                throw new IOException("原文件已被其他程序修改，请重新打开模组后再编辑。");
            using (var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                XDocument.Load(reader);
            // 明确声明 UTF-8，避免原文件的 UTF-16 声明与保存编码冲突。
            var document = XDocument.Parse(text, LoadOptions.PreserveWhitespace);
            string output = text;
            if (document.Declaration != null)
            {
                var declaration = new System.Text.RegularExpressions.Regex(@"\A\s*<\?xml[^?]*\?>");
                document.Declaration.Encoding = "utf-8";
                output = declaration.Replace(text, document.Declaration.ToString(), 1);
            }
            Tools.AtomicFile.WriteAllBytes(path, new UTF8Encoding(false).GetBytes(output));
        }
    }
}
