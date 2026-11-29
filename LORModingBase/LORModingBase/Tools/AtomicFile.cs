using System;
using System.IO;
using System.Linq;

namespace LORModingBase.Tools
{
    internal static class AtomicFile
    {
        public static string GetBackupPath(string path)
        {
            string relative = DM.Config.GetWorkspaceRelativePath(path).Replace('\\', '/');
            if (new[] { "Assemblies/Localize/", "Localize/", "LocalizeBase/" }
                .Any(prefix => relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                || ((DM.WorkspaceAccess.IsExternal || DM.ExternalModWorkspace.IsCurrent) && !string.IsNullOrEmpty(relative)))
                return Path.Combine(DM.Config.CurrentWorkingDirectory, "Source", "EditorBackups", relative + ".bak");
            return path + ".bak";
        }

        public static bool WriteAllBytes(string path, byte[] content)
        {
            path = Path.GetFullPath(path);
            DM.WorkspaceAccess.AssertWritable(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(content))
                return false;

            string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporaryPath, content);
                if (File.Exists(path))
                {
                    string backupPath = GetBackupPath(path);
                    Directory.CreateDirectory(Path.GetDirectoryName(backupPath));
                    File.Replace(temporaryPath, path, backupPath, true);
                }
                else
                    File.Move(temporaryPath, path);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            return true;
        }
    }
}
