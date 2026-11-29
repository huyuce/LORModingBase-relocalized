using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace LORModingBase.SubWindows
{
    public partial class WelcomeWizard : Window
    {
        private int _currentStep = 0;
        private readonly string[][] _steps = new string[][]
        {
            new[] {
                "🎮 欢迎使用 LOR Moding Base！",
                "这是一个为《Library Of Ruina》设计Mod的可视化工具。\n\n" +
                "本向导将引导您完成初始设置，并介绍工具的主要功能。\n\n" +
                "首次使用需要：\n" +
                "① 通过发行包内的启动脚本检查 .NET Framework 4.7.2 或更新版本\n" +
                "② 完整解压发行包（已内置 C# 编译器，无需安装 Visual Studio）\n" +
                "③ 选择游戏目录，订阅并启用 BaseMod，在模组模式进入主菜单一次\n" +
                "④ 点击重新检测，全部通过后继续创建工作空间"
            },
            new[] {
                "📁 创建工作空间",
                "工作空间是你的Mod项目文件夹。创建后，程序会自动生成标准Mod目录结构：\n\n" +
                "• Assemblies/ — 存放DLL和ArtWork资源\n" +
                "• Data/ — 存放XML游戏数据\n" +
                "• Resource/ — 存放皮肤、卡面、剧情CG\n\n" +
                "关闭此向导后，在「模式」面板中选择或创建工作空间即可开始。"
            },
            new[] {
                "📋 主窗口面板介绍",
                "程序左侧面板用于编辑游戏数据：\n\n" +
                "• 核心书页 — 编辑敌方/司书的核心书页属性\n" +
                "• 战斗书页 — 编辑书页的骰子和效果\n" +
                "• 被动能力 — 编辑被动效果\n" +
                "• 关卡 — 编辑接待关卡（敌人、波次、地图）\n" +
                "• 掉落 — 编辑书籍掉落和书页掉落表\n" +
                "• 卡组 — 编辑敌方卡组编成\n" +
                "• 骰子效果 — 编辑骰子触发的能力\n" +
                "• Buff — 编辑自定义增益/减益效果\n\n" +
                "每个面板都有「新建」「删除」「复制」按钮用于管理条目。"
            },
            new[] {
                "🧩 DLL 编辑器介绍",
                "DLL编辑器用于生成自定义代码（Harmony补丁和游戏类）：\n\n" +
                "• 「一键生成DLL」— 选择模板快速生成完整DLL\n" +
                "• 「从预设加载」— 加载预制的代码块组合\n" +
                "• 可视化代码块拼接 — 拖拽式组合条件/动作块\n\n" +
                "常用预设：\n" +
                "• 自定义战斗场景（指定波次）— 更改背景/BGM\n" +
                "• 自定义故事线图标 — 在大地图添加入口\n" +
                "• 不死/无敌/隐身等特殊效果\n\n" +
                "生成的DLL使用本机游戏与 BaseMod 引用，并写入工作空间的 Assemblies 文件夹。"
            },
            new[] {
                "✅ 准备就绪！",
                "你已经了解了基本功能。\n\n" +
                "快速开始流程：\n" +
                "① 创建/选择工作空间（程序自动生成文件夹结构）\n" +
                "② 在左侧面板编辑游戏数据并保存\n" +
                "③ 在DLL编辑器中生成自定义DLL\n" +
                "④ 在 Steam 模组模式中启用你的本地 Mod 进行测试\n" +
                "独立导出的项目位于用户数据目录，测试前将整个项目复制到游戏 LibraryOfRuina_Data/Mods。\n" +
                "如有问题，请参考BaseMod文档或工坊社区资源。\n\n" +
                "感谢使用！关闭此窗口后即可开始制作Mod。"
            }
        };

        public WelcomeWizard()
        {
            InitializeComponent();
            this.Owner = Application.Current.MainWindow;
            ShowStep(0);
        }

        private void ShowStep(int step)
        {
            _currentStep = step;
            TblTitle.Text = _steps[step][0];
            TblContent.Text = _steps[step][1];
            TblStep.Text = $"{step + 1}/{_steps.Length}";

            BtnPrev.Visibility = step > 0 ? Visibility.Visible : Visibility.Collapsed;
            BtnNext.Content = step < _steps.Length - 1 ? "下一步 →" : "开始使用 ✓";
            GrdDependencies.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (step == 0)
                CheckDependencies();
            else
                BtnNext.IsEnabled = true;
        }

        private void CheckDependencies()
        {
            DM.Config.InitGameResourcePaths();
            var checks = DM.Dependencies.Check();
            TblDependencies.Text = string.Join("\n\n", checks.Select(check => check.ToString()));
            TblDependencies.Text += "\n\n创意工坊目录（自动识别）：\n" + (string.IsNullOrEmpty(DM.Config.WorkshopModDirectory)
                ? "未找到，可在主窗口手动选择模组目录。" : DM.Config.WorkshopModDirectory);
            BtnNext.IsEnabled = checks.All(check => check.Ready);
        }

        private void BtnGamePath_Click(object sender, RoutedEventArgs e)
        {
            Tools.Dialog.SelectDirectory(path =>
            {
                DM.Config.config.LORFolderPath = path;
                DM.Config.SaveData();
                CheckDependencies();
            });
        }

        private void BtnBaseMod_Click(object sender, RoutedEventArgs e)
        {
            Tools.ProcessTools.StartProcess("https://steamcommunity.com/sharedfiles/filedetails/?id=" + DM.Dependencies.BaseModWorkshopId);
        }

        private void BtnStartGame_Click(object sender, RoutedEventArgs e)
        {
            Tools.ProcessTools.StartProcess("steam://rungameid/1256670");
        }

        private void BtnCheck_Click(object sender, RoutedEventArgs e)
        {
            DM.Config.config.DLLCompilerPath = DM.Dependencies.FindCompiler(DM.Config.config.DLLCompilerPath);
            DM.Config.SaveData();
            CheckDependencies();
        }

        private void BtnGuide_Click(object sender, RoutedEventArgs e)
        {
            string guide = Path.Combine(DS.PROGRAM_PATHS.APPLICATION_DIRECTORY, "INSTALL.txt");
            if (File.Exists(guide)) Tools.ProcessTools.StartProcess(guide);
        }

        private void BtnPrev_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep > 0)
                ShowStep(_currentStep - 1);
        }

        private void BtnNext_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep < _steps.Length - 1)
                ShowStep(_currentStep + 1);
            else
            {
                DM.Config.config.isFirstLaunch = false;
                DM.Config.SaveData();
                DialogResult = true;
            }
        }
    }
}
