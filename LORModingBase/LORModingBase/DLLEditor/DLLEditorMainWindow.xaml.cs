using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using LORModingBase.CustomExtensions;

namespace LORModingBase.DLLEditor
{
    /// <summary>
    /// DLLEditorMainWindow.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class DLLEditorMainWindow : Window
    {
        public static string targetSourceFilePath = "";
        public static List<CodeBlock> rootCodeBlocks = new List<CodeBlock>();
        private CodeBlock selectedBlock;
        private bool initializing = true;

        public class ChildChoice
        {
            public CodeBlock Block { get; set; }
            public string Name { get { return CodeBlockGuidance.NameOf(Block); } }
            public string Description { get { return Block.description; } }
        }

        #region Init controls
        public DLLEditorMainWindow()
        {
            InitializeComponent();
            this.Owner = Application.Current.MainWindow;
            TbxNameSpace.Text = DM.Config.config.nameSpaceToUse;
            Tools.WindowControls.LocalizeWindowControls(this, DM.LANGUAGE_FILE_NAME.DLL_EDITOR_INFO);
            initializing = false;
            InitDLLStacks();
            UpdateCompileButton();
        }

        public DLLEditorMainWindow(string fileName, List<string> autoParaPaths = null, List<CodeBlock> rootCodeBlocksToUse = null)
        {
            InitializeComponent();
            this.Owner = Application.Current.MainWindow;
            TbxNameSpace.Text = DM.Config.config.nameSpaceToUse;
            Tools.WindowControls.LocalizeWindowControls(this, DM.LANGUAGE_FILE_NAME.DLL_EDITOR_INFO);

            string DLL_DIR_SEARCH_PATH = $"{DM.Config.CurrentWorkingDirectory}\\{DLLEditor.GlobalDatas.DLL_SOURCE_FILE_DIR_NAME}";
            if (!Directory.Exists(DLL_DIR_SEARCH_PATH))
                Directory.CreateDirectory(DLL_DIR_SEARCH_PATH);

            string JSON_FILE_PATH = $"{DLL_DIR_SEARCH_PATH}\\{fileName}.json";
            if (!File.Exists(JSON_FILE_PATH))
            {
                rootCodeBlocks = rootCodeBlocksToUse ?? new List<CodeBlock>();
                if (autoParaPaths != null)
                    rootCodeBlocks = CodeBlockDataManagement.MakeCodeBlockListWithParameters(autoParaPaths);
            }
            else
            {
                rootCodeBlocks = Tools.JsonFile.LoadJsonFile<List<DLLEditor.CodeBlock>>(JSON_FILE_PATH);
                if (rootCodeBlocks == null)
                    rootCodeBlocks = new List<DLLEditor.CodeBlock>();
            }
            targetSourceFilePath = JSON_FILE_PATH;

            initializing = false;
            InitCreatedSourceCodeTextBox();
            InitDLLStacks();
            UpdateCompileButton();
        }

        private void UpdateCompileButton()
        {
            if (!string.IsNullOrEmpty(targetSourceFilePath))
            {
                string OUTPUT_DLL_PATH = CompileDLL.GetOutputPath(System.IO.Path.GetFileNameWithoutExtension(targetSourceFilePath));
                if (File.Exists(OUTPUT_DLL_PATH))
                {
                    BtnCompileDLL.ToolTip = $"{DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.DLL_EDITOR_INFO, $"%BtnCompileDLL_ToolTip%").Split('$')[0]}({DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.DLL_EDITOR_INFO, $"YES_COMPILE")})";
                    BtnCompileDLL.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FF2FBD40");
                }
                else
                {
                    BtnCompileDLL.ToolTip = $"{DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.DLL_EDITOR_INFO, $"%BtnCompileDLL_ToolTip%").Split('$')[0]}({DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.DLL_EDITOR_INFO, $"NO_COMPILE")})";
                    BtnCompileDLL.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFE74438");
                }
            }
        }

        private void InitDLLStacks()
        {
            SqlCodeBlocks.Children.Clear();
            maxDeepth = 0;
            rootCodeBlocks.ForEach((CodeBlock codeBlock) =>
            {
                LooplyInitDLLStacks(codeBlock, null);
            });

            if (selectedBlock != null && CodeBlockGuidance.Ancestors(selectedBlock, rootCodeBlocks).Count == 0) selectedBlock = null;
            RefreshAssistant();
        }

        public static int maxDeepth = 0;
        private void LooplyInitDLLStacks(CodeBlock codeBlock, CodeBlock perentBlock, int deepth = 0)
        {
            CodeBlockControls.GlobalCodeBlockControl ADDED_CODE_BLOCK = new CodeBlockControls.GlobalCodeBlockControl(codeBlock, InitCreatedSourceCodeTextBox, InitDLLStacks, perentBlock);
            ADDED_CODE_BLOCK.Margin = new Thickness(deepth * 40 + 8, 6, 8, 0);
            ADDED_CODE_BLOCK.BlockSelected += SelectBlock;
            ADDED_CODE_BLOCK.SetSelected(codeBlock == selectedBlock);
            SqlCodeBlocks.Children.Add(ADDED_CODE_BLOCK);

            if (maxDeepth < deepth) maxDeepth = deepth;
            codeBlock.subCodeBlocks.ForEach((CodeBlock subCodeBlock) =>
            {
                LooplyInitDLLStacks(subCodeBlock, codeBlock, deepth + 1);
            });
        }

        private void InitCreatedSourceCodeTextBox()
        {
            if (!string.IsNullOrEmpty(targetSourceFilePath))
            {
                Tools.JsonFile.SaveJsonFile(targetSourceFilePath, rootCodeBlocks);
                List<string> errors = CodeBlockGuidance.Validate(rootCodeBlocks);
                try { TbxTextEditor.Text = CodeBlockGenerator.GenerateSource(rootCodeBlocks, DM.Config.config.nameSpaceToUse); }
                catch (InvalidOperationException ex) { TbxTextEditor.Text = "// 请先修正代码块参数或连接。"; if (!errors.Contains(ex.Message)) errors.Add(ex.Message); }
                TblValidation.Text = errors.Count == 0 ? "结构与数值检查通过；编译后请在游戏中验证效果。" : "待修正：\n" + string.Join("\n", errors.Take(3));
                TblValidation.ToolTip = string.Join("\n", errors);
                TblValidation.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr(errors.Count == 0 ? "#FF91E0B0" : "#FFFFBD80");
                BtnCompileDLL.IsEnabled = errors.Count == 0;
            }
        }
        #endregion

        private void SelectBlock(CodeBlock block)
        {
            bool changed = selectedBlock != block;
            selectedBlock = block;
            if (changed) TbxChildSearch.Clear();
            foreach (CodeBlockControls.GlobalCodeBlockControl control in SqlCodeBlocks.Children)
                control.SetSelected(control.Block == block);
            TabAssistant.IsSelected = true;
            RefreshAssistant();
        }

        private void RefreshAssistant()
        {
            if (selectedBlock == null)
            {
                LbxRecommendedBlocks.ItemsSource = null;
                BtnConnectChild.IsEnabled = false;
                TblSelectedBlock.Text = "先添加基础块，或点击左侧已有代码块";
                TblBlockGuide.Text = "从示例开始可得到完整链路；点击父块查看说明，绿色子块可连接。";
                TblChildCount.Text = "可连接子块";
                return;
            }
            TblSelectedBlock.Text = CodeBlockGuidance.NameOf(selectedBlock);
            TblBlockGuide.Text = CodeBlockGuidance.Describe(selectedBlock, rootCodeBlocks);
            var choices = CodeBlockGuidance.Children(selectedBlock, rootCodeBlocks)
                .Where(x => ChkAdvancedChildren.IsChecked == true || !CodeBlockGuidance.IsAdvanced(x))
                .Where(x => (CodeBlockGuidance.NameOf(x) + x.description + x.title).IndexOf(TbxChildSearch.Text, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(x => new ChildChoice { Block = x }).ToList();
            LbxRecommendedBlocks.ItemsSource = choices;
            TblChildCount.Text = choices.Count == 0 ? (CodeBlockGuidance.ChildFilters(selectedBlock).Count == 0 ? "此块无需再添加子链接。" : "当前搜索下没有可连接子块。")
                : "可连接 " + choices.Count + " 个子块 · 已按当前父块和时机筛选 · 双击连接";
            if (choices.Count > 0) LbxRecommendedBlocks.SelectedIndex = 0;
        }

        private void TbxChildSearch_TextChanged(object sender, TextChangedEventArgs e) { if (!initializing) RefreshAssistant(); }
        private void ChkAdvancedChildren_Changed(object sender, RoutedEventArgs e) { if (!initializing) RefreshAssistant(); }
        private void LbxRecommendedBlocks_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ChildChoice choice = LbxRecommendedBlocks.SelectedItem as ChildChoice;
            BtnConnectChild.IsEnabled = choice != null;
            BtnConnectChild.ToolTip = choice == null ? "" : choice.Description;
        }
        private void LbxRecommendedBlocks_PreviewMouseDoubleClick(object sender, MouseButtonEventArgs e) { ConnectChild(); }
        private void BtnConnectChild_Click(object sender, RoutedEventArgs e) { ConnectChild(); }
        private void ConnectChild()
        {
            ChildChoice choice = LbxRecommendedBlocks.SelectedItem as ChildChoice;
            if (selectedBlock == null || choice == null) return;
            CodeBlock child = choice.Block.Copy();
            selectedBlock.subCodeBlocks.Add(child);
            selectedBlock = child;
            InitCreatedSourceCodeTextBox();
            InitDLLStacks();
        }

        /// <summary>
        /// Click Events
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void DLLEditorButtonClickEvents(object sender, RoutedEventArgs e)
        {
            Button clickButton = sender as Button;
            try
            {
                switch (clickButton.Name)
                {
                    case "BtnSetDLLWorkingSpace":
                        new SubWindows.Global_ListSeleteWithEditWindow(null, null, null, null,
                             SubWindows.Global_ListSeleteWithEditWindow_PRESET.DLL_WORKING_SPACE).ShowDialog();
                        if (!string.IsNullOrEmpty(targetSourceFilePath))
                            this.Title = $"DLL 代码块编辑器 - {targetSourceFilePath.Split('\\').Last().Split('.')[0]}.dll";
                        InitCreatedSourceCodeTextBox();
                        InitDLLStacks();
                        UpdateCompileButton();
                        break;
                    case "BtnCompileDLL":
                        List<string> errors = CodeBlockGuidance.Validate(rootCodeBlocks);
                        if (errors.Count > 0) { TbxLogging.Text = string.Join("\n", errors); TabCompilation.IsSelected = true; break; }
                        if (string.IsNullOrEmpty(targetSourceFilePath))
                        {
                            DLLEditorButtonClickEvents(BtnSetDLLWorkingSpace, null);
                            return;
                        }
                        TbxLogging.Text = CompileDLL.CompileGivenCodeToDLL(TbxTextEditor.Text, targetSourceFilePath.Split('\\').Last().Split('.')[0]);
                        if (!CompileDLL.LastCompilationSucceeded)
                            TbxLogging.Text += "\n\n提示：错误前的中文名称对应左侧代码块。CS0103通常表示当前时机没有该目标/骰子参数；CS0111表示重复添加时机；CS0161表示属性查询缺少返回值。";
                        TabCompilation.IsSelected = true;
                        TbxLogging.ScrollToEnd();
                        UpdateCompileButton();
                        break;

                    case "BtnAddCodeBase":
                        if (string.IsNullOrEmpty(targetSourceFilePath))
                        {
                            DLLEditorButtonClickEvents(BtnSetDLLWorkingSpace, null);
                            return;
                        }

                        new DLLEditorGlobalSearchWindow((CodeBlock selectedCodeBlock) =>
                        {
                            rootCodeBlocks.Add(selectedCodeBlock);
                            selectedBlock = selectedCodeBlock;
                            InitCreatedSourceCodeTextBox();
                            InitDLLStacks();
                        }, null).ShowDialog();
                        break;
                    case "BtnAddCodeBlockPreset":
                        if (string.IsNullOrEmpty(targetSourceFilePath))
                        {
                            DLLEditorButtonClickEvents(BtnSetDLLWorkingSpace, null);
                            return;
                        }
                        new DLLEditorCodeBlockPresetWindow((CodeBlockPresets presetData) =>
                        {
                            List<CodeBlock> copiedCodeBlocks = new List<CodeBlock>();
                            presetData.rootCodeBlocks.ForEach((CodeBlock codeBlockToUse) =>
                            {
                                copiedCodeBlocks.Add(codeBlockToUse.Copy());
                            });
                            rootCodeBlocks.AddRange(copiedCodeBlocks);

                            InitCreatedSourceCodeTextBox();
                            InitDLLStacks();
                        }).ShowDialog();
                        break;

                    case "BtnClose":
                        this.Close();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.DLL_EDITOR_INFO, $"DLLEditorMainWindow_Error_1"));
            }
        }

        /// <summary>
        /// Reflect text chagnes in TextBox
        /// </summary>
        private void ReflectTextChangeInTextBox(object sender, TextChangedEventArgs e)
        {
            if (initializing) return;
            TextBox tbx = sender as TextBox;
            switch (tbx.Name)
            {
                case "TbxNameSpace":
                    DM.Config.config.nameSpaceToUse = TbxNameSpace.Text;
                    DM.Config.SaveData();
                    InitCreatedSourceCodeTextBox();
                    break;
            }
        }

        private void SbrCodeBlockStack_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (SqlCodeBlocks_ScaleTransForm == null) return;
            if (SbrCodeBlockStack.Value > 0.25)
            {
                SqlCodeBlocks_ScaleTransForm.ScaleX = SbrCodeBlockStack.Value;
                SqlCodeBlocks_ScaleTransForm.ScaleY = SbrCodeBlockStack.Value;
            }
            else
            {
                SqlCodeBlocks_ScaleTransForm.ScaleX = 0.25;
                SqlCodeBlocks_ScaleTransForm.ScaleY = 0.25;
            }
        }
    }
}
