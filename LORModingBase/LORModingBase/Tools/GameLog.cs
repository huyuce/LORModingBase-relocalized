using System;
using System.IO;

namespace LORModingBase.Tools
{
    internal static class GameLog
    {
        public static string PlayerLogPath
        {
            get
            {
                return Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "..", "LocalLow", "Project Moon", "LibraryOfRuina", "Player.log"));
            }
        }

        public static string ReadTail(string path)
        {
            if (!File.Exists(path)) return "尚未生成游戏日志，请通过模组模式进入游戏主菜单。";
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader reader = new StreamReader(stream))
            {
                if (stream.Length > 262144)
                {
                    stream.Seek(-262144, SeekOrigin.End);
                    reader.ReadLine();
                }
                return reader.ReadToEnd();
            }
        }
    }
}
