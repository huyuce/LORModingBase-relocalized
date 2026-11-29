using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LORModingBase.DLLEditor
{
    internal static class CodeBlockGenerator
    {
        public static string GenerateSource(IEnumerable<CodeBlock> blocks, string namespaceName)
        {
            List<CodeBlock> roots = blocks.ToList();
            HashSet<string> usings = new HashSet<string>(Tools.JsonFile.LoadJsonFile<List<string>>(
                DS.PROGRAM_RESOURCE_PATHS.RESOURCE_USING_GLOBAL));
            int variable = 1;
            string body = string.Join("\n", roots.Select(block => Render(block, usings, ref variable, "owner", null)));
            return string.Join("\n", usings.OrderBy(name => name).Select(name => "using " + name + ";"))
                + "\nnamespace " + namespaceName + "\n{\n" + body + "\n}";
        }

        private static string Render(CodeBlock block, HashSet<string> usings, ref int variable, string unit, string effectTarget)
        {
            usings.UnionWith(block.usings);
            string code = block.codes;
            if (Regex.IsMatch(code, @":\s*BattleUnitBuf\b")) unit = "_owner";
            // 手牌回调尚未绑定战斗中的card，应使用游戏明确传入的单位。
            if (Regex.IsMatch(code, @"\bBattleDiceCardModel\s+self\b") && Regex.IsMatch(code, @"\bBattleUnitModel\s+unit\b")) unit = "unit";
            for (int index = 0; index < block.inputtedParameterList.Count; index++)
                code = code.Replace("{{" + index + "}}", CodeBlockGuidance.FormatParameter(block, index));
            string childTarget = effectTarget;
            foreach (string token in Regex.Matches(code, @"<<\d+>>").Cast<Match>().Select(match => match.Value).Distinct().ToList())
            {
                string name = "var" + variable++;
                code = code.Replace(token, name);
                if (token == block.targetVariable) childTarget = name;
            }
            code = code.Replace("{{unit}}", unit);
            if (code.Contains("{{effectTarget}}") && effectTarget == null)
                throw new InvalidOperationException(CodeBlockGuidance.NameOf(block) + "：先连接作用对象，再添加此效果。");
            if (effectTarget != null) code = code.Replace("{{effectTarget}}", effectTarget);

            List<string> children = new List<string>();
            foreach (CodeBlock child in block.subCodeBlocks)
                children.Add(Render(child, usings, ref variable, unit, childTarget));
            string subCode = string.Join("\n", children);
            string label = CodeBlockGuidance.NameOf(block).Replace("\r", " ").Replace("\n", " ").Replace("\"", "'");
            string annotated = "// 代码块：" + label + "\n#line 1 \"" + label.Replace("\\", "\\\\") + "\"\n";
            if (code.Contains("{{children}}")) return annotated + code.Replace("{{children}}", subCode) + "\n#line default\n";
            if (Regex.IsMatch(code, @"\{\{\d+\}\}"))
                return annotated + Regex.Replace(code, @"\{\{\d+\}\}", match => subCode) + "\n#line default\n";
            if (children.Count == 0) return annotated + code + "\n#line default\n";

            int insertion = Regex.IsMatch(code, @"\bclass\s+\w+") ? code.LastIndexOf('}') : code.IndexOf('}');
            if (insertion < 0)
                throw new InvalidOperationException("该代码块不能包含子代码块：" + block.title);
            return annotated + code.Insert(insertion, subCode + "\n") + "\n#line default\n";
        }
    }
}
