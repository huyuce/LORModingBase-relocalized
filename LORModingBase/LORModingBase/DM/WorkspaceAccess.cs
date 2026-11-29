using System;
using System.IO;
using System.Linq;
using System.Windows;
using Newtonsoft.Json.Linq;

namespace LORModingBase.DM
{
    internal static class WorkspaceAccess
    {
        public const string MarkerFileName = ".lormodingbase-workspace";
        private static string writableExternalRoot = "";

        public static bool IsExternal
        {
            get { return !string.IsNullOrEmpty(Config.CurrentWorkingDirectory) && IsExternalFolder(Config.CurrentWorkingDirectory); }
        }

        public static bool IsReadOnly
        {
            get { return IsExternal && !SameRoot(writableExternalRoot, Config.CurrentWorkingDirectory); }
        }

        public static bool IsExternalFolder(string root)
        {
            if (IsWorkshopFolder(root)) return true;
            if (!string.IsNullOrEmpty(Config.config.LORFolderPath)
                && IsBelow(root, Path.Combine(Config.config.LORFolderPath, "LibraryOfRuina_Data", "Mods"))) return false;
            return !HasEditorMarker(root);
        }

        public static bool HasEditorMarker(string root)
        {
            string marker = Path.Combine(root, MarkerFileName);
            return File.Exists(marker) && string.Equals(File.ReadAllText(marker),
                Path.GetFullPath(root).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsBelow(string path, string directory)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(directory)) return false;
            return Path.GetFullPath(path).StartsWith(Path.GetFullPath(directory).TrimEnd('\\', '/') + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsWorkshopFolder(string root)
        {
            if (!string.IsNullOrEmpty(Config.WorkshopModDirectory) && IsBelow(root, Config.WorkshopModDirectory)) return true;
            for (var dir = new DirectoryInfo(Path.GetFullPath(root)); dir != null; dir = dir.Parent)
                if (dir.Name == "1256670" && dir.Parent?.Name.Equals("content", StringComparison.OrdinalIgnoreCase) == true
                    && dir.Parent.Parent?.Name.Equals("workshop", StringComparison.OrdinalIgnoreCase) == true
                    && dir.Parent.Parent.Parent?.Name.Equals("steamapps", StringComparison.OrdinalIgnoreCase) == true) return true;
            return false;
        }

        private static bool SameRoot(string left, string right)
        {
            return !string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right)
                && Path.GetFullPath(left).TrimEnd('\\', '/').Equals(
                    Path.GetFullPath(right).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        public static void Reset()
        {
            writableExternalRoot = "";
        }

        public static bool RequestExternalEditing(Window owner)
        {
            if (!IsReadOnly) return true;
            string message = "这是外部模组，可能包含本程序不支持的字段、DLL 或动态注册逻辑。\n\n"
                + "修改模组数据可能导致模组无法运行；创意工坊更新也可能覆盖修改。建议先复制整个模组。"
                + "保存时会保留上一次文件备份，但不能保证自定义逻辑仍兼容。\n\n"
                + Config.CurrentWorkingDirectory + "\n\n是否仅在本次工作空间会话允许修改可识别的数据？";
            if (MessageBox.Show(owner, message, "外部模组修改警告", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return false;
            writableExternalRoot = Path.GetFullPath(Config.CurrentWorkingDirectory);
            return true;
        }

        public static void AssertWritable(string path)
        {
            if (IsReadOnly && !string.IsNullOrEmpty(Config.GetWorkspaceRelativePath(path)))
                throw new InvalidOperationException("外部模组处于只读模式。请点击“启用修改”并确认警告。");
        }

        public static bool ConfirmFolderOperation(Window owner, string path, string action)
        {
            if (!IsExternalFolder(path)) return true;
            return MessageBox.Show(owner, "将" + action + "外部模组的原始文件夹：\n" + path
                + "\n\n这会影响游戏读取的文件。是否继续？", "外部模组修改警告", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        public static bool HasLegacyEditorSource()
        {
            string directory = Path.Combine(Config.CurrentWorkingDirectory, "SourceFiles");
            if (!Directory.Exists(directory) || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) return false;
            foreach (string path in Directory.GetFiles(directory, "*.json"))
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) continue;
                try
                {
                    var blocks = JArray.Parse(File.ReadAllText(path));
                    if (blocks.Count > 0 && blocks.All(block => block is JObject
                        && block["type"]?.Type == JTokenType.String && block["codes"]?.Type == JTokenType.String
                        && block["subCodeBlocks"] is JArray)) return true;
                }
                catch (Exception) { /* 非代码块 JSON 不能作为旧工程凭据。 */ }
            }
            return false;
        }

        public static bool RequestLegacyEditorEditing(Window owner)
        {
            if (!IsExternal || IsWorkshopFolder(Config.CurrentWorkingDirectory) || !HasLegacyEditorSource()) return false;
            if (MessageBox.Show(owner, "发现 SourceFiles 中的原始代码块工程。\n\n"
                + "此操作仅适用于你此前用本程序创建的旧工程。确认后将把当前目录标记为本地编辑器工作区，"
                + "恢复可视化编辑和自动保存；这可能改写不兼容的外部 XML。外部 DLL 仍不会被反编译。\n\n"
                + Config.CurrentWorkingDirectory + "\n\n确认这是你的编辑器工程并恢复编辑？", "外部模组修改警告",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return false;
            writableExternalRoot = Path.GetFullPath(Config.CurrentWorkingDirectory);
            try
            {
                Tools.AtomicFile.WriteAllBytes(Path.Combine(writableExternalRoot, MarkerFileName),
                    System.Text.Encoding.UTF8.GetBytes(writableExternalRoot.TrimEnd('\\', '/')));
            }
            finally { Reset(); }
            return true;
        }
    }
}
