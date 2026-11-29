using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace LORModingBase.DM
{
    internal class DependencyStatus
    {
        public string Name;
        public bool Ready;
        public string Detail;

        public override string ToString()
        {
            return (Ready ? "✓ " : "✗ ") + Name + "：" + Detail;
        }
    }

    internal static class Dependencies
    {
        public const string BaseModWorkshopId = "2603522001";

        public static List<string> GetSteamLibraries()
        {
            List<string> libraries = new List<string>();
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", "") as string;
            if (string.IsNullOrEmpty(steam))
                steam = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", "") as string;
            if (!string.IsNullOrEmpty(steam))
            {
                libraries.Add(steam);
                string folders = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(folders))
                    foreach (Match match in Regex.Matches(File.ReadAllText(folders), "\"path\"\\s*\"([^\"]+)\""))
                        libraries.Add(match.Groups[1].Value.Replace(@"\\", @"\"));
            }

            if (!string.IsNullOrEmpty(Config.config.LORFolderPath))
            {
                DirectoryInfo game = new DirectoryInfo(Path.GetFullPath(Config.config.LORFolderPath));
                if (game.Parent?.Parent?.Parent != null)
                    libraries.Insert(0, game.Parent.Parent.Parent.FullName);
            }
            foreach (DriveInfo drive in DriveInfo.GetDrives().Where(drive => drive.IsReady))
            {
                libraries.Add(Path.Combine(drive.RootDirectory.FullName, "SteamLibrary"));
                libraries.Add(Path.Combine(drive.RootDirectory.FullName, "Steam"));
            }
            return libraries.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static string FindCompiler(string preferredPath)
        {
            string frameworkRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Microsoft.NET");
            if (!string.IsNullOrEmpty(preferredPath) && File.Exists(preferredPath)
                && !preferredPath.StartsWith(frameworkRoot, StringComparison.OrdinalIgnoreCase))
                return preferredPath;

            string bundled = Path.Combine(DS.PROGRAM_PATHS.APPLICATION_DIRECTORY, "compiler", "csc.exe");
            if (File.Exists(bundled)) return bundled;
            foreach (string programFiles in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) }.Distinct())
                foreach (string year in new[] { "2022", "2019" })
                    foreach (string edition in new[] { "Community", "Professional", "Enterprise", "BuildTools" })
                    {
                        string candidate = Path.Combine(programFiles, "Microsoft Visual Studio", year, edition,
                            "MSBuild", "Current", "Bin", "Roslyn", "csc.exe");
                        if (File.Exists(candidate)) return candidate;
                    }
            foreach (string folder in new[] { "Framework64", "Framework" })
            {
                string candidate = Path.Combine(frameworkRoot, folder, "v4.0.30319", "csc.exe");
                if (File.Exists(candidate)) return candidate;
            }
            return "";
        }

        public static string ResolveGameReference(string fileName)
        {
            if (fileName == "BaseMod.dll")
                foreach (string library in GetSteamLibraries())
                {
                    string runtime = Path.Combine(library, "steamapps", "workshop", "content", "1256670",
                        BaseModWorkshopId, "Assemblies", fileName);
                    if (File.Exists(runtime)) return runtime;
                }
            string managed = Path.Combine(Config.config.LORFolderPath, "LibraryOfRuina_Data", "Managed", fileName);
            if (File.Exists(managed) && (fileName != "0Harmony.dll" || IsHarmony2(managed)))
                return managed;
            if (fileName == "0Harmony.dll" || fileName == "BaseMod.dll")
                foreach (string library in GetSteamLibraries())
                {
                    string candidate = Path.Combine(library, "steamapps", "workshop", "content", "1256670",
                        BaseModWorkshopId, "Assemblies", fileName);
                    if (File.Exists(candidate) && (fileName != "0Harmony.dll" || IsHarmony2(candidate)))
                        return candidate;
                }
            return "";
        }

        private static bool IsHarmony2(string path)
        {
            try { return AssemblyName.GetAssemblyName(path).Version.Major >= 2; }
            catch (BadImageFormatException) { return false; }
        }

        public static List<DependencyStatus> Check()
        {
            List<DependencyStatus> result = new List<DependencyStatus>();
            bool game = File.Exists(Path.Combine(Config.config.LORFolderPath, "LibraryOfRuina.exe"))
                && !string.IsNullOrEmpty(ResolveGameReference("Assembly-CSharp.dll"));
            result.Add(new DependencyStatus { Name = "游戏目录", Ready = game,
                Detail = game ? Config.config.LORFolderPath : "选择已安装的 Library Of Ruina 游戏目录" });

            bool data = Directory.Exists(Config.GAME_RESOURCE_PATHS.RESOURCE_ROOT_STATIC)
                && Directory.Exists(Config.GAME_RESOURCE_PATHS.RESOURCE_ROOT_LOCALIZE);
            string detail = "订阅 BaseMod，并在 Steam 的模组模式中勾选它，进入主菜单一次后重新检测";
            if (data)
            {
                try
                {
                    GameInfos.LoadAllDatas();
                    string[] staticNames = { "EquipPage", "DropBook", "Card", "CardDropTable", "StageInfo", "EnemyUnitInfo", "Deck", "PassiveList" };
                    string[] textNames = { "Books", "BattlesCards", "StageName", "CharactersName", "etc", "PassiveDesc", "BattleCardAbilities", "EffectTexts" };
                    data = staticNames.All(GameInfos.staticInfos.ContainsKey) && textNames.All(GameInfos.localizeInfos.ContainsKey);
                    detail = data ? "游戏数据已就绪（缺失语言会回退至可用语言）" : "BaseMod 导出的数据不完整，请启用 BaseMod 重新进入主菜单";
                }
                catch (Exception ex)
                {
                    data = false;
                    detail = ex.Message;
                }
            }
            result.Add(new DependencyStatus { Name = "BaseMod 数据", Ready = data, Detail = detail });
            bool compiler = File.Exists(Config.config.DLLCompilerPath);
            result.Add(new DependencyStatus { Name = "C# 编译器", Ready = compiler,
                Detail = compiler ? Config.config.DLLCompilerPath : "请完整解压发行包，保留 compiler 文件夹" });

            List<string> references = Tools.JsonFile.LoadJsonFile<List<string>>(DS.PROGRAM_RESOURCE_PATHS.RESOURCE_COMPILE_DENPENDENCIES);
            List<string> missing = references == null ? new List<string> { "resources/compileDependencies.json" }
                : references.Where(name => string.IsNullOrEmpty(ResolveGameReference(name))).ToList();
            result.Add(new DependencyStatus { Name = "游戏与 Harmony 引用", Ready = missing.Count == 0,
                Detail = missing.Count == 0 ? "引用齐全，直接读取游戏与 BaseMod 文件" : "缺少：" + string.Join("、", missing) });
            return result;
        }
    }
}
