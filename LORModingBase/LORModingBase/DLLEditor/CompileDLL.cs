using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LORModingBase.DLLEditor
{
    internal class CompileDLL
    {
        public static bool LastCompilationSucceeded { get; private set; }

        public static string GetOutputPath(string dllTitle)
        {
            if (string.IsNullOrWhiteSpace(dllTitle) || dllTitle.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("DLL 名称包含无效字符。");
            return Path.Combine(DM.Config.CurrentWorkingDirectory, "Assemblies", dllTitle + ".dll");
        }

        public static bool TryCompile(string sourceCode, string dllTitle, out string output)
        {
            LastCompilationSucceeded = false;
            string temporaryDirectory = Path.Combine(Path.GetTempPath(), "LORModingBase", Guid.NewGuid().ToString("N"));
            try
            {
                if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                    throw new InvalidOperationException("请先选择工作空间。");
                if (DM.WorkspaceAccess.IsExternal)
                    throw new InvalidOperationException("外部模组的 DLL 不能从元数据还原为代码块。请在兼容浏览页查看调用 ID；不要覆盖作者的 DLL。");
                string target = GetOutputPath(dllTitle);
                if (DM.ExternalModWorkspace.IsCurrent && DM.ExternalModWorkspace.Current.IsOpaqueAssembly(target))
                    throw new InvalidOperationException("此 DLL 没有对应的代码块工程，请使用其他 DLL 名称，保留原模组的程序集。");
                List<string> dependencies = Tools.JsonFile.LoadJsonFile<List<string>>(DS.PROGRAM_RESOURCE_PATHS.RESOURCE_COMPILE_DENPENDENCIES);
                if (dependencies == null)
                    throw new FileNotFoundException("缺少或无法读取编译依赖清单。");
                List<string> references = dependencies.Select(name =>
                {
                    string path = DM.Dependencies.ResolveGameReference(name);
                    if (string.IsNullOrEmpty(path))
                        throw new FileNotFoundException("缺少编译引用：" + name + "。请重新检查游戏目录与 BaseMod。");
                    return path;
                }).ToList();

                Directory.CreateDirectory(temporaryDirectory);
                string sourcePath = Path.Combine(temporaryDirectory, "output.cs");
                string temporaryDll = Path.Combine(temporaryDirectory, dllTitle + ".dll");
                File.WriteAllText(sourcePath, sourceCode, new UTF8Encoding(false));
                using (Process process = new Process())
                {
                    process.StartInfo = new ProcessStartInfo(DM.Config.config.DLLCompilerPath)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8,
                        WorkingDirectory = temporaryDirectory,
                        Arguments = "/nologo /utf8output /target:library /out:\"" + temporaryDll + "\" "
                            + string.Join(" ", references.Select(path => "/r:\"" + path + "\""))
                            + " \"" + sourcePath + "\""
                    };
                    process.Start();
                    Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
                    Task<string> standardError = process.StandardError.ReadToEndAsync();
                    process.WaitForExit();
                    output = standardOutput.Result + standardError.Result;
                    if (process.ExitCode != 0 || !File.Exists(temporaryDll))
                    {
                        output = "error: 编译失败（退出码 " + process.ExitCode + "），已保留原 DLL。\n" + output;
                        return false;
                    }
                }

                Tools.AtomicFile.WriteAllBytes(target, File.ReadAllBytes(temporaryDll));
                string legacyDll = Path.Combine(DM.Config.CurrentWorkingDirectory, dllTitle + ".dll");
                if (File.Exists(legacyDll))
                {
                    File.Copy(legacyDll, legacyDll + ".bak", true);
                    File.Delete(legacyDll);
                }
                LastCompilationSucceeded = true;
                output += "\n编译成功：" + target;
                return true;
            }
            catch (Exception ex)
            {
                output = "error: " + ex.Message;
                return false;
            }
            finally
            {
                if (Directory.Exists(temporaryDirectory))
                {
                    try { Directory.Delete(temporaryDirectory, true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        public static string CompileGivenCodeToDLL(string sourceCode, string dllTitle)
        {
            string output;
            if (TryCompile(sourceCode, dllTitle, out output))
                Tools.MessageBoxTools.ShowInfoMessageBox(DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.DLL_EDITOR_INFO, "SUCCESS_COMPILE"));
            else
                Tools.MessageBoxTools.ShowErrorMessageBox(output);
            return output;
        }
    }
}
