using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace LORModingBase.DLLEditor
{
    internal static class CodeBlockGuidance
    {
        public static string PathOf(CodeBlock block) { return block.title.Split(':').Last(); }

        public static string GroupName(string group)
        {
            var names = new Dictionary<string, string> {
                { "ACTION_CARD_CODES", "书页 / 骰子·动作" }, { "ACTION_PASSIVE_CODES", "被动·动作" }, { "ACTION_UNIT_BUFF_CODES", "状态·动作" },
                { "BASE_CARD_ABILITY_CODES", "单颗骰子·基础与时机" }, { "BASE_CARD_ABILITY_SELF_CODES", "整张书页·基础与时机" },
                { "BASE_PASSIVE_CODES", "被动·基础与时机" }, { "BASE_UNIT_BUFF_CODES", "状态·基础与时机" },
                { "IF_ABILITY_CODES", "书页 / 骰子·条件" }, { "IF_PASSIVE_CODES", "被动·条件" }, { "IF_BUFF_CODES", "状态·条件" },
                { "TARGET_BLOCKS", "选择作用对象" }, { "TARGET_ACTIONS", "作用于选中对象的效果" }, { "TARGET_CONDITIONS", "作用对象的条件" },
                { "CUSTOM_CODES", "高级·自定义 C#" }, { "GLOBAL_BLOCK", "循环" }, { "GLOBAL_ACTIONS", "通用动作" },
                { "PASSIVE_EFFECT_CODES", "被动·完整时机效果" }, { "CARD_SELF_CODES", "整张书页·完整时机效果" },
                { "DICE_ABILITY_CODES", "单颗骰子·完整时机效果" }, { "CUSTOM_BUFF_CODES", "状态·完整时机效果" },
                { "COMPLEX_EXAMPLES", "组合示例" }, { "MAP_CODES", "背景舞台" }, { "AUDIO_CODES", "音频" },
                { "ANIM_CODES", "攻击动画" }, { "BASE_DICE_ATTACK_EFFECT", "自定义攻击特效" },
                { "GAME_API_PASSIVE", "被动·全部接口（高级）" }, { "GAME_API_BUFF", "状态·全部接口（高级）" },
                { "GAME_API_DICE", "单颗骰子·全部接口（高级）" }, { "GAME_API_CARD", "整张书页·全部接口（高级）" }
            };
            string name;
            return names.TryGetValue(group, out name) ? name : group;
        }

        public static string NameOf(CodeBlock block)
        {
            CodeBlock library = CodeBlockDataManagement.GetBaseBlockFromTargetPathOrTitle(block.title);
            string title = (library ?? block).title;
            int end = title.LastIndexOf(':');
            if (end >= 0 && title.Substring(end + 1).Contains('/')) title = title.Substring(0, end);
            int prefix = title.LastIndexOf("] ", StringComparison.Ordinal);
            return prefix >= 0 ? title.Substring(prefix + 2) : title;
        }

        public static string DescriptionOf(CodeBlock block)
        {
            CodeBlock library = CodeBlockDataManagement.GetBaseBlockFromTargetPathOrTitle(block.title);
            string description = (library ?? block).description;
            if (library != null && block.codes.Replace("\r\n", "\n").Trim() != library.codes.Replace("\r\n", "\n").Trim())
                description = "此块保留着工程中的旧代码或自定义代码，与当前库不同。若要使用新版实现，请按当前连接规则重新添加此块。\n\n" + description;
            return description;
        }

        public static bool IsClass(CodeBlock block) { return Regex.IsMatch(block.codes, @"\bclass\s+\w+"); }
        public static List<string> ChildFilters(CodeBlock block)
        {
            CodeBlock library = CodeBlockDataManagement.GetBaseBlockFromTargetPathOrTitle(block.title);
            // 代码未改动时使用新版连接提示，但不替换工程中保存的代码及参数。
            return library != null && block.codes.Replace("\r\n", "\n").Trim() == library.codes.Replace("\r\n", "\n").Trim()
                ? library.subBlockWhiteFilter : block.subBlockWhiteFilter;
        }
        public static bool IsAdvanced(CodeBlock block)
        {
            return PathOf(block).StartsWith("GAME_API_", StringComparison.Ordinal) || PathOf(block) == "TARGET_ACTIONS/NATIVE_BUF";
        }
        private static bool IsMember(CodeBlock block) { return Regex.IsMatch(block.codes.TrimStart(), @"^(public|protected|private)\s"); }

        private static IEnumerable<string> MemberSignatures(CodeBlock block)
        {
            return Regex.Matches(block.codes, @"\boverride\s+[\w.:<>,\[\] ?]+?\s+(\w+)\s*(\([^)]*\)|(?=\{))").Cast<Match>().Select(match =>
            {
                string parameters = Regex.Replace(match.Groups[2].Value, @"=\s*[^,)]+", "");
                parameters = Regex.Replace(parameters, @"\s+\w+(?=\s*[,\)])", "");
                parameters = Regex.Replace(parameters, @"\b(?:global::)?(?:\w+\.)+", "");
                return match.Groups[1].Value + Regex.Replace(parameters, @"\s+", "");
            });
        }

        public static string RoleOf(CodeBlock block)
        {
            if (IsClass(block)) return "基础块";
            if (IsMember(block)) return Regex.IsMatch(block.codes, @"\boverride\s+void\b") ? "触发时机" : "属性 / 设置";
            if (!string.IsNullOrEmpty(block.targetVariable)) return "作用对象";
            return block.type == "IF" ? "条件" : block.type == "WHILE" ? "循环" : "动作";
        }

        public static List<CodeBlock> Ancestors(CodeBlock selected, IEnumerable<CodeBlock> roots)
        {
            foreach (CodeBlock block in roots)
            {
                if (block == selected) return new List<CodeBlock> { block };
                List<CodeBlock> path = Ancestors(selected, block.subCodeBlocks);
                if (path.Count > 0) { path.Insert(0, block); return path; }
            }
            return new List<CodeBlock>();
        }

        private static bool HasContext(string name, List<CodeBlock> path)
        {
            if (name == "effectTarget") return path.Any(x => !string.IsNullOrEmpty(x.targetVariable));
            if ((name == "card" || name == "behavior") && path.Any(x => Regex.IsMatch(x.codes, @":\s*DiceCardAbilityBase\b"))) return true;
            // 手牌阶段的书页脚本card尚未赋值，必须使用回调提供的unit/self。
            if (name == "card" && !HandCallback(path)
                && path.Any(x => Regex.IsMatch(x.codes, @":\s*DiceCardSelfAbilityBase\b"))) return true;
            return path.Any(x => Regex.IsMatch(x.codes, @"\b(?:BattleDiceBehavior|BattlePlayingCardDataInUnitModel|BattleUnitModel)\s+" + Regex.Escape(name) + @"\b"));
        }

        private static bool HandCallback(List<CodeBlock> path)
        {
            return path.Any(x => Regex.IsMatch(x.codes, @"\bBattleDiceCardModel\s+self\b|\b(?:OnAddToHand|OnChooseCard|BeforeAddToHand|OnEnterCardPhase|OnUseInstance|IsValidTarget)\s*\("));
        }

        public static string BlockedReason(CodeBlock child, List<CodeBlock> parentPath)
        {
            if (parentPath.Count == 0) return IsClass(child) || PathOf(child) == "CUSTOM_CODES/BASE_CUSTOM_CODE" ? "" : "先创建被动、书页、骰子或状态的基础块。";
            CodeBlock parent = parentPath.Last();
            if (ChildFilters(parent).Count == 0) return "这个动作没有子链接，请选上一级时机或条件。";
            if (PathOf(child).StartsWith("CUSTOM_CODES/", StringComparison.Ordinal) && child.type == CODE_BLOCK_TYPE.BASE_BLOCK)
                return IsClass(parent) ? "" : "自定义成员应放在基础块下，执行语句请使用自定义动作。";
            if (IsClass(parent) != IsMember(child) || IsClass(child))
                return IsClass(parent) ? "基础块下先连接触发时机或属性。" : "触发时机应连接动作或条件，不能嵌入另一个时机。";
            if (IsMember(child)) return "";
            if (HandCallback(parentPath) && Regex.IsMatch(child.codes, @"\b(?:base|this)\.owner\b"))
                return "手牌回调应使用传入的单位；请连接“作用对象：自身”和通用目标效果。";
            var required = new HashSet<string>(child.requiredContext);
            if (child.codes.Contains("{{effectTarget}}")) required.Add("effectTarget");
            if (Regex.IsMatch(child.codes, @"\bbehavior\b")) required.Add("behavior");
            if (Regex.IsMatch(child.codes, @"(?<!\.)\bcard\b|\b(?:base|this)\.card\b")) required.Add("card");
            foreach (string context in required)
                if (!HasContext(context, parentPath))
                    return context == "effectTarget" ? "先连接“作用对象”，再添加此效果或条件。"
                        : "当前时机没有“" + context + "”参数；请选择提供该参数的时机。";
            if (child.codes.Trim() == "break;" && !parentPath.Any(x => x.type == CODE_BLOCK_TYPE.WHILE_BLOCK)) return "退出循环只能接在循环内部。";
            Match query = parentPath.Select(x => Regex.Match(x.codes, @"\boverride\s+(bool|int|float|double)\b")).LastOrDefault(x => x.Success);
            if (Regex.IsMatch(child.codes, @"^\s*return\s+(true|false)\s*;"))
                return query != null && query.Groups[1].Value == "bool" ? "" : "返回是/否只能接在布尔属性查询中。";
            if (PathOf(child).EndsWith("/ACTION_RETURN_VALUE", StringComparison.Ordinal))
                return query != null && query.Groups[1].Value != "bool" ? "" : "返回数值只能接在数值属性查询中。";
            return "";
        }

        public static List<CodeBlock> Children(CodeBlock parent, IEnumerable<CodeBlock> roots)
        {
            if (parent == null || ChildFilters(parent).Count == 0) return new List<CodeBlock>();
            List<CodeBlock> path = Ancestors(parent, roots);
            return CodeBlockDataManagement.GetMultipleBaseBlockFromTargetPathListOrTitle(ChildFilters(parent))
                .Where(x => string.IsNullOrEmpty(BlockedReason(x, path)))
                .Where(x => !IsClass(parent) || !MemberSignatures(x).Intersect(parent.subCodeBlocks.SelectMany(MemberSignatures)).Any())
                .GroupBy(NameOf).Select(group => group.OrderByDescending(x => x.parameterTypes.Count > 0).First())
                .OrderBy(x => PathOf(x).StartsWith("CUSTOM_CODES/", StringComparison.Ordinal) ? 1 : 0)
                .ThenBy(x => PathOf(x).StartsWith("TARGET_BLOCKS/", StringComparison.Ordinal) || PathOf(x).EndsWith("/BASE_ON_ROUND_START", StringComparison.Ordinal) ? 0
                    : IsMember(x) ? 1 : x.type == CODE_BLOCK_TYPE.IF_BLOCK ? 2 : x.type == CODE_BLOCK_TYPE.WHILE_BLOCK ? 3 : 4)
                .ThenBy(x => PathOf(x) == "TARGET_BLOCKS/SELF" ? 0 : 1)
                .ThenBy(NameOf).ToList();
        }

        public static string Describe(CodeBlock block, IEnumerable<CodeBlock> roots)
        {
            List<CodeBlock> path = Ancestors(block, roots);
            string step = IsClass(block) ? "① 基础块：确定效果属于被动、整张书页、单颗骰子或状态。\n下一步：连接触发时机或属性。"
                : IsMember(block) ? (ChildFilters(block).Count == 0 ? "② 完整时机 / 属性：通过参数配置，无需添加子链接。\n需要组合多个效果时，使用细分时机块，再连接对象和动作。"
                    : "② 触发时机 / 属性：下方子块只在这个时机执行。\n下一步：选择作用对象、条件或动作。")
                : !string.IsNullOrEmpty(block.targetVariable) ? "③ 作用对象：子块会依次作用于这里选中的每个单位。\n下一步：连接条件或目标效果。"
                : block.type == CODE_BLOCK_TYPE.IF_BLOCK ? "④ 条件：满足条件才执行子链接；同级条件各自判断。"
                : block.type == CODE_BLOCK_TYPE.WHILE_BLOCK ? "④ 循环：按次数重复子链接，注意避免重复触发同一种效果。"
                : "⑤ 执行动作：同级动作按从上到下的顺序执行。";
            string description = DescriptionOf(block);
            return description + "\n\n" + step
                + (path.Count > 1 ? "\n\n所在链路：" + string.Join(" → ", path.Select(NameOf)) : "")
                + (block.parameterList.Count > 0 ? "\n\n参数：" + string.Join("、", block.parameterList.Select(x => x.Split('$')[0].Split('#')[0]))
                    + "\n点击选项或资源参数可打开选择器；数字可直接输入。" : "")
                + "\n\n基础块只声明效果；仍需把被动ID或脚本名填写到对应游戏数据中，编译后重启游戏测试。";
        }

        public static string FormatParameter(CodeBlock block, int index)
        {
            string value = block.inputtedParameterList[index];
            string kind = index < block.parameterTypes.Count ? block.parameterTypes[index] : "";
            if (kind == "string") return "@\"" + value.Replace("\"", "\"\"") + "\"";
            if (kind == "identifier" && !Regex.IsMatch(value, @"^[\p{L}\p{Nd}_]+$"))
                throw new InvalidOperationException(NameOf(block) + "：名称或ID只能使用文字、数字和下划线，不能包含空格或标点。");
            if (kind == "int" || kind == "nonnegative" || kind == "percent")
            {
                int number;
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
                    || (kind != "int" && number < 0) || (kind == "percent" && number > 100))
                    throw new InvalidOperationException(NameOf(block) + "：参数“" + block.parameterList[index].Split('$')[0].Split('#')[0]
                        + "”需要" + (kind == "percent" ? "0～100的整数。" : kind == "nonnegative" ? "不小于0的整数。" : "整数。"));
                return number.ToString(CultureInfo.InvariantCulture);
            }
            return value;
        }

        public static List<string> Validate(IEnumerable<CodeBlock> roots)
        {
            List<CodeBlock> blocks = roots.ToList();
            List<string> errors = new List<string>();
            var classes = blocks.Where(x => IsClass(x) && !PathOf(x).StartsWith("CUSTOM_CODES/", StringComparison.Ordinal)).Select(x => new {
                Block = x, Name = Regex.Replace(Regex.Match(x.codes, @"\bclass\s+([^\s:]+)").Groups[1].Value, @"\{\{(\d+)\}\}",
                    match => int.Parse(match.Groups[1].Value) < x.inputtedParameterList.Count ? x.inputtedParameterList[int.Parse(match.Groups[1].Value)] : match.Value)
            }).GroupBy(x => x.Name).Where(x => x.Count() > 1);
            foreach (var duplicate in classes) errors.Add("基础块ID或脚本名重复：" + duplicate.Key + "。请为不同效果设置不同ID或脚本后缀。");
            foreach (CodeBlock root in blocks) ValidateBlock(root, new List<CodeBlock>(), errors);
            return errors;
        }

        private static void ValidateBlock(CodeBlock block, List<CodeBlock> path, List<string> errors)
        {
            string reason = BlockedReason(block, path);
            if (!string.IsNullOrEmpty(reason) && !PathOf(block).StartsWith("CUSTOM_CODES/", StringComparison.Ordinal))
                errors.Add(NameOf(block) + "：" + reason);
            for (int index = 0; index < block.inputtedParameterList.Count; index++)
                try { FormatParameter(block, index); } catch (InvalidOperationException ex) { errors.Add(ex.Message); }
            if (!IsClass(block) && Regex.IsMatch(block.codes, @"\boverride\s+(bool|int|float|double)\b")
                && !Regex.IsMatch(block.codes, @"\breturn\b")
                && (block.subCodeBlocks.Count == 0 || !Regex.IsMatch(block.subCodeBlocks.Last().codes, @"^\s*return\s+")))
                errors.Add(NameOf(block) + "：请在末尾连接默认“返回是/否”或“返回数值”；仅在条件内返回仍可能没有结果。");
            if (IsClass(block))
            {
                var signatures = block.subCodeBlocks.SelectMany(x => MemberSignatures(x).Select(signature => new { Block = x, Signature = signature }))
                    .Where(x => x.Signature.Length > 0).GroupBy(x => x.Signature).Where(x => x.Count() > 1);
                foreach (var duplicate in signatures)
                    errors.Add(NameOf(block) + "：重复连接“" + NameOf(duplicate.First().Block) + "”；请把动作合并到同一个时机中。");
                foreach (var duplicate in block.subCodeBlocks.Where(x => PathOf(x) == "STATE_BLOCKS/DECLARE_COUNTER").GroupBy(x => x.inputtedParameterList[0]).Where(x => x.Count() > 1))
                    errors.Add(NameOf(block) + "：重复声明计数器“" + duplicate.Key + "”。");
            }
            if (PathOf(block).StartsWith("STATE_BLOCKS/", StringComparison.Ordinal) && !PathOf(block).EndsWith("/DECLARE_COUNTER", StringComparison.Ordinal))
            {
                CodeBlock root = path.FirstOrDefault(IsClass);
                string name = block.inputtedParameterList[0];
                if (root == null || !root.subCodeBlocks.Any(x => PathOf(x) == "STATE_BLOCKS/DECLARE_COUNTER" && x.inputtedParameterList[0] == name))
                    errors.Add(NameOf(block) + "：请先在同一基础块下声明名为“" + name + "”的计数器。");
            }
            var next = new List<CodeBlock>(path) { block };
            foreach (CodeBlock child in block.subCodeBlocks) ValidateBlock(child, next, errors);
        }
    }
}
