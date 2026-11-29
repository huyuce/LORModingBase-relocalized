using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using LORModingBase.CustomExtensions;

namespace LORModingBase
{
    /// <summary>
    /// MainWindow.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class MainWindow : Window
    {
        public static MainWindow mainWindow = null;

        #region Init controls
        public MainWindow()
        {
            InitializeComponent();
            mainWindow = this;
            MainWindowButtonClickEvents(BtnCriticalPage, null);

            // 首次运行向导需要已显示的所属窗口，不能在主窗口构造期间打开。
            Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= MainWindow_Loaded;
            try
            {
                LoadAllRelatedDatasAfterChangePath();

                Tools.WindowControls.LocalizeWindowControls(this, DM.LANGUAGE_FILE_NAME.MAIN_WINDOW);
                ReloadAllStackDatas();
                InitLbxTextEditor();
                ApplyCurrentVisibleTextModeToEditor();
                DLLEditor.CodeBlockDataManagement.LoadData();
                DLLEditor.AutoGenerateCodeBlockDataManagement.LoadData();
                DLLEditor.CodeBlockPresetDataManagerment.LoadData();
            }
            catch (OperationCanceledException)
            {
                Application.Current.Shutdown();
            }
            catch(Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex, DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"MainWindow_Error"));
            }
        }

        private void ReloadAllStackDatas()
        {
            bool wasLoading = DM.Config.IsLoadingWorkspace;
            DM.Config.IsLoadingWorkspace = true;
            try
            {
                UpdateWorkspaceAccess();
                string SAVED_SELECTED_ITEM = "";
                if (LbxTextEditor.SelectedItem != null)
                    SAVED_SELECTED_ITEM = LbxTextEditor.SelectedItem.ToString();

                InitSplCriticalPage();
                InitSplCards();

                InitSplStages();
                InitSplEnemy();
                InitSplDecks();

                InitSplDropBooks();
                InitSplPassives();
                InitSplCardAbilities();
                InitSplBuff();

                if(!string.IsNullOrEmpty(SAVED_SELECTED_ITEM))
                    LbxTextEditor.SelectedItem = SAVED_SELECTED_ITEM;
            }
            finally
            {
                DM.ExternalModWorkspace.CaptureVisualBaselines();
                DM.Config.IsLoadingWorkspace = wasLoading;
                UpdateWorkspaceAccess();
            }
        }

        private void UpdateWorkspaceAccess()
        {
            bool compatibility = DM.ExternalModWorkspace.IsCurrent;
            bool readOnly = DM.WorkspaceAccess.IsReadOnly;
            BtnOpenExternalMod.ToolTip = "创意工坊目录（自动识别）：\n" + (string.IsNullOrEmpty(DM.Config.WorkshopModDirectory)
                ? "未找到，可手动选择。" : DM.Config.WorkshopModDirectory) + "\n游戏 Mods 目录普通编辑；创意工坊目录默认只读。";
            GrdExternalMod.Visibility = compatibility ? Visibility.Visible : Visibility.Collapsed;
            TxtExternalMod.Text = (DM.WorkspaceAccess.IsExternal ? (readOnly ? "外部模组 · 只读" : "外部模组 · 已允许编辑识别字段") : "本地 Mods · 普通编辑")
                + "　" + DM.ExternalModWorkspace.Current?.Title + "\n未知字段保留；DLL 元数据及未识别内容可在详情中查看。";
            BtnEnableWorkspaceEditing.Visibility = readOnly ? Visibility.Visible : Visibility.Collapsed;
            TbxTextEditor.IsReadOnly = compatibility;
            BtnReverseLoad.IsEnabled = !compatibility;
            if (!string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
            {
                LblSetWorkingSpace.Content = "> " + Path.GetFileName(DM.Config.CurrentWorkingDirectory) + (readOnly ? " [只读]" : " [编辑]");
                LblSetWorkingSpace.ToolTip = DM.Config.CurrentWorkingDirectory;
            }
            foreach (var panel in new[] { GrdCriticalPage, GrdCards, GrdStages, GrdEmemy, GrdDecks, GrdDropBooks, GrdPassives, GrdCardAbilities, GrdBuff })
                Tools.WorkspaceEditorControls.Apply(panel);
        }

        private void AddEditorControl(Panel panel, DM.XmlDataNode node, Func<UserControl> create)
        {
            try
            {
                var control = create();
                if (DM.ExternalModWorkspace.IsCurrent)
                    control.ToolTip = "源文件：" + DM.Config.GetWorkspaceRelativePath(node.sourceFilePath ?? "")
                        + "\n脚本 ID：" + node.GetInnerTextByPath("Script") + "\n未识别的 DLL 和字段保留，详细调用信息见上方“DLL / 未识别内容 / 详情”。";
                panel.Children.Add(control);
            }
            catch (Exception ex)
            {
                if (!DM.ExternalModWorkspace.IsCurrent) throw;
                DM.ExternalModWorkspace.Current.Warnings.Add("可视化条目未完整展开：" + node.name + " " + node.GetAttributesSafe("ID") + "；" + ex.Message);
                panel.Children.Add(new TextBlock { Text = "此条目的部分格式暂不支持：" + node.name + " " + node.GetAttributesSafe("ID")
                    + "\n" + node.GetInnerTextByPath("Name") + "\n请在模组详情查看保留的内容。", Foreground = System.Windows.Media.Brushes.White,
                    Margin = new Thickness(12), TextWrapping = TextWrapping.Wrap, Width = 300 });
            }
        }

        /// <summary>
        /// Load all related datas after path is changed
        /// </summary>
        private void LoadAllRelatedDatasAfterChangePath()
        {
            DM.Config.LoadData();
            DM.LocalizeCore.LoadAllDatas();
            if (DM.Config.config.isFirstLaunch || DM.Dependencies.Check().Any(check => !check.Ready))
                if (new SubWindows.WelcomeWizard().ShowDialog() != true)
                    throw new OperationCanceledException();

            #region Check LOR folder exists. If exists, init LblLORPath
            if (!Directory.Exists(DM.Config.config.LORFolderPath) || !Directory.Exists($"{DM.Config.config.LORFolderPath}\\LibraryOfRuina_Data") 
                || string.IsNullOrEmpty(DM.Config.config.LORFolderPath))
            {
                DM.Config.config.LORFolderPath = "";
                DM.Config.SaveData();
                throw new Exception(DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"LoadAllRelatedDatasAfterChangePath_Error_1"));
            }
            #endregion
            #region Check LOR mode resources
            if (!Directory.Exists(DM.Config.GAME_RESOURCE_PATHS.RESOURCE_ROOT_STATIC))
                throw new Exception(DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"LoadAllRelatedDatasAfterChangePath_Error_2"));
            #endregion

            if (!Directory.Exists(DS.PROGRAM_PATHS.DIC_EXPORT_DATAS))
                Directory.CreateDirectory(DS.PROGRAM_PATHS.DIC_EXPORT_DATAS);

            if (File.Exists(DS.PROGRAM_PATHS.VERSION))
            {
                if(DM.Config.config.isDeveloperMode)
                {
                    this.Title = $"LOR Moding Base {File.ReadAllText(DS.PROGRAM_PATHS.VERSION)} (Developer Mode)";
                    BtnLanguageReload.Visibility = Visibility.Visible;
                    BtnProgramReload.Visibility = Visibility.Visible;
                }
                else
                {
                    this.Title = $"LOR Moding Base {File.ReadAllText(DS.PROGRAM_PATHS.VERSION)}";
                    BtnLanguageReload.Visibility = Visibility.Collapsed;
                    BtnProgramReload.Visibility = Visibility.Collapsed;
                }
            }

            DM.GameInfos.LoadAllDatas();

            DM.Config.ResetEditDataToGameBase();
        }

        public void ReloadCurrentWorkingSpaceAfterOptionChanged()
        {
            if (!string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory) && Directory.Exists(DM.Config.CurrentWorkingDirectory))
                DM.Config.LoadExistingModFilesIntoEditData();

            ReloadAllStackDatas();
            InitLbxTextEditor();
            ApplyCurrentVisibleTextModeToEditor();
            UpdateDebugInfo();
        }

        public void OpenExternalMod(string path)
        {
            DM.Config.CurrentWorkingDirectory = DM.ExternalModWorkspace.ResolveRoot(path);
            DM.WorkspaceAccess.Reset();
            DM.Config.LoadExistingModFilesIntoEditData();
            LblSetWorkingSpace.Content = "> " + Path.GetFileName(DM.Config.CurrentWorkingDirectory)
                + (DM.WorkspaceAccess.IsExternal ? " [只读]" : "");
            LblSetWorkingSpace.ToolTip = DM.Config.CurrentWorkingDirectory;
            ReloadAllStackDatas();
            InitLbxTextEditor();
            ApplyCurrentVisibleTextModeToEditor();
        }

        private void ShowExternalMod(string category = "全部")
        {
            if (DM.ExternalModWorkspace.Current == null) return;
            new SubWindows.ExternalModWindow(category).ShowDialog();
            DM.Config.LoadExistingModFilesIntoEditData();
            ReloadAllStackDatas();
        }
        #endregion

        #region Main window events
        /// <summary>
        /// Hide all main window menu grids
        /// </summary>
        private void HideAllGrid()
        {
            GrdCriticalPage.Visibility = Visibility.Collapsed;
            BtnCriticalPage.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFFD9A3");

            GrdCards.Visibility = Visibility.Collapsed;
            BtnCards.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFFD9A3");


            GrdStages.Visibility = Visibility.Collapsed;
            BtnStages.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFFD9A3");

            GrdEmemy.Visibility = Visibility.Collapsed;
            BtnEnemy.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFFD9A3");

            GrdDecks.Visibility = Visibility.Collapsed;
            BtnDecks.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFFD9A3");


            GrdDropBooks.Visibility = Visibility.Collapsed;
            BtnDropBook.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFFD9A3");

            GrdPassives.Visibility = Visibility.Collapsed;
            BtnPassive.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFFD9A3");

            GrdCardAbilities.Visibility = Visibility.Collapsed;
            BtnCardAbility.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFFD9A3");

            GrdBuff.Visibility = Visibility.Collapsed;
            BtnBuff.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFFD9A3");
        }

        /// <summary>
        /// Main window button events
        /// </summary>
        private void MainWindowButtonClickEvents(object sender, RoutedEventArgs e)
        {
            Button clickButton = sender as Button;
            try
            {
                if (DM.WorkspaceAccess.IsExternal)
                {
                    var categories = new Dictionary<string, string> {
                        { "BtnDLLEdit", "DLL" }, { "BtnAutoDLLGenerate", "DLL" },
                        { "BtnResources", "全部" }, { "BtnOpenSkinWindow", "全部" } };
                    string category;
                    if (categories.TryGetValue(clickButton.Name, out category)) { ShowExternalMod(category); return; }
                }
                switch (clickButton.Name)
                {
                    case "BtnOpenExternalMod":
                        Tools.Dialog.SelectDirectory(path => OpenExternalMod(path),
                            string.IsNullOrEmpty(DM.Config.WorkshopModDirectory) ? DM.Config.config.LORFolderPath : DM.Config.WorkshopModDirectory);
                        break;
                    case "BtnEnableWorkspaceEditing":
                        if (DM.WorkspaceAccess.RequestExternalEditing(this)) UpdateWorkspaceAccess();
                        break;
                    case "BtnBrowseExternalMod":
                        ShowExternalMod();
                        break;
                    case "BtnCriticalPage":
                        HideAllGrid();
                        GrdCriticalPage.Visibility = Visibility.Visible;
                        BtnCriticalPage.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFDC61B");
                        ApplyCriticalPageTextModeToEditor();
                        break;
                    case "BtnCards":
                        HideAllGrid();
                        GrdCards.Visibility = Visibility.Visible;
                        BtnCards.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFDC61B");
                        ApplyCardTextModeToEditor();
                        break;

                    case "BtnStages":
                        HideAllGrid();
                        GrdStages.Visibility = Visibility.Visible;
                        BtnStages.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFDC61B");
                        ApplyStageTextModeToEditor();
                        break;
                    case "BtnEnemy":
                        HideAllGrid();
                        GrdEmemy.Visibility = Visibility.Visible;
                        BtnEnemy.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFDC61B");
                        ApplyEnemyTextModeToEditor();
                        break;
                    case "BtnDecks":
                        HideAllGrid();
                        GrdDecks.Visibility = Visibility.Visible;
                        BtnDecks.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFDC61B");
                        ChangeDebugLocation(DEBUG_LOCATION.STATIC_DECKS);
                        break;

                    case "BtnDropBook":
                        HideAllGrid();
                        GrdDropBooks.Visibility = Visibility.Visible;
                        BtnDropBook.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFDC61B");
                        ApplyDropBookTextModeToEditor();
                        break;
                    case "BtnPassive":
                        HideAllGrid();
                        GrdPassives.Visibility = Visibility.Visible;
                        BtnPassive.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFDC61B");
                        ChangeDebugLocation(DEBUG_LOCATION.STATIC_PASSIVE_INTO);
                        break;
                    case "BtnCardAbility":
                        HideAllGrid();
                        GrdCardAbilities.Visibility = Visibility.Visible;
                        BtnCardAbility.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFDC61B");
                        ChangeDebugLocation(DEBUG_LOCATION.LOCALIZED_CARD_ABILITY_DESC);
                        break;

                    case "BtnBuff":
                        HideAllGrid();
                        GrdBuff.Visibility = Visibility.Visible;
                        BtnBuff.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr("#FFFDC61B");
                        ChangeDebugLocation(DEBUG_LOCATION.LOCALIZED_BUFF_DESC);
                        break;

                    case "BtnSetWorkingSpace":
                        new SubWindows.Global_ListSeleteWithEditWindow(null, null, null, null,
                            SubWindows.Global_ListSeleteWithEditWindow_PRESET.WORKING_SPACE).ShowDialog();

                        if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                            return;
                        LblSetWorkingSpace.Content = $"> {DM.Config.CurrentWorkingDirectory.Split('\\').Last()}"
                            + (DM.WorkspaceAccess.IsExternal ? " [只读]" : "");
                        LblSetWorkingSpace.ToolTip = DM.Config.CurrentWorkingDirectory;

                        ReloadAllStackDatas();
                        InitLbxTextEditor();
                        ApplyCurrentVisibleTextModeToEditor();
                        break;

                    case "BtnStartGame":
                        Tools.ProcessTools.StartProcess($"{DM.Config.config.LORFolderPath}\\LibraryOfRuina.exe", "-mod");
                        if (DM.Config.config.isLogPlusMod)
                        {
                            new SubWindows.ExtraLogWindow().Show();
                        }
                        break;

                    case "BtnOpenBaseFolder":
                        if (Directory.Exists($"{DM.Config.config.LORFolderPath}\\LibraryOfRuina_Data\\Mods"))
                            Tools.ProcessTools.OpenExplorer($"{DM.Config.config.LORFolderPath}\\LibraryOfRuina_Data\\Mods");
                        break;
                    case "BtnOpenExportFolder":
                        if (Directory.Exists(DS.PROGRAM_PATHS.DIC_EXPORT_DATAS))
                            Tools.ProcessTools.OpenExplorer(DS.PROGRAM_PATHS.DIC_EXPORT_DATAS);
                        break;

                    case "BtnExtURL":
                        new SubWindows.Global_ListSeleteWindow(null, SubWindows.Global_ListSeleteWindow_PRESET.EXT_URL).ShowDialog();
                        break;
                    case "BtnTools":
                        new SubWindows.ExtraToolsWindow().ShowDialog();
                        break;
                    case "BtnConfig":
                        new SubWindows.OptionWindow(LoadAllRelatedDatasAfterChangePath).ShowDialog();
                        break;

                    case "BtnLanguageReload":
                        DM.LocalizeCore.LoadAllDatas();
                        ReloadAllStackDatas();
                        break;
                    case "BtnProgramReload":
                        System.Windows.Forms.Application.Restart();
                        System.Windows.Application.Current.Shutdown();
                        break;

                    case "BtnResources":
                        if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                        {
                            MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                            return;
                        }
                        new SubWindows.ResourceWindow().ShowDialog();
                        break;
                    case "BtnOpenSkinWindow":
                        if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                        {
                            MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                            return;
                        }
                        new SubWindows.CustomSkinWindow().ShowDialog();
                        break;
                    case "BtnDLLEdit":
                        if (string.IsNullOrEmpty(DM.Config.config.DLLCompilerPath))
                        {
                            Tools.MessageBoxTools.ShowErrorMessageBox(DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.OPTION, $"DLLCompilerPathError2"));
                            MainWindowButtonClickEvents(BtnConfig, null);
                            return;
                        }
                        if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                        {
                            MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                            return;
                        }

                        new DLLEditor.DLLEditorMainWindow().ShowDialog();
                        break;
                    case "BtnAutoDLLGenerate":
                        if (string.IsNullOrEmpty(DM.Config.config.DLLCompilerPath))
                        {
                            Tools.MessageBoxTools.ShowErrorMessageBox(DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.OPTION, $"DLLCompilerPathError2"));
                            MainWindowButtonClickEvents(BtnConfig, null);
                            return;
                        }
                        if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                        {
                            MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                            return;
                        }

                        new DLLEditor.AutoGenerateDLLWindow().ShowDialog();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"MainWindowButtonClickEvents_Error_6"));
            }
        } 
        #endregion


        #region EDIT MENU - Critical Page Infos
        private void InitSplCriticalPage()
        {
            SplCriticalPage.Children.Clear();
            DM.EditGameData_BookInfos.StaticEquipPage.rootDataNode.ActionXmlDataNodesByPath("Book", (DM.XmlDataNode xmlDataNode) =>
            {
AddEditorControl(SplCriticalPage, xmlDataNode, () => new UC.EditCriticalPage(xmlDataNode, InitSplCriticalPage));
            });
        }

        private void CriticalPageGridButtonClickEvents(object sender, RoutedEventArgs e)
        {
            Button clickButton = sender as Button;
            try
            {
                if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                {
                    MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                    return;
                }

                switch (clickButton.Name)
                {
                    case "BtnAddCriticalBook":
                        DM.EditGameData_BookInfos.StaticEquipPage.rootDataNode.subNodes.Add(
                            DM.EditGameData_BookInfos.MakeNewStaticEquipPageBase());
                        InitSplCriticalPage();
                        break;
                    case "BtnCriticalBookModeData":
                        SetCriticalPageTextMode("Data");
                        break;
                    case "BtnCriticalBookModeCn":
                        SetCriticalPageTextMode("cn");
                        break;
                    case "BtnCriticalBookModeEn":
                        SetCriticalPageTextMode("en");
                        break;
                    case "BtnCriticalBookModeKr":
                        SetCriticalPageTextMode("kr");
                        break;
                    case "BtnCriticalBookModeJp":
                        SetCriticalPageTextMode("jp");
                        break;
                    case "BtnLoadCriticalBook":
                        new SubWindows.Global_InputInfoWithSearchWindow((string selectedItem) =>
                        {
                            List<DM.XmlDataNode> foundEqNodes = DM.GameInfos.staticInfos["EquipPage"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Book",
                                attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });
                            if (foundEqNodes.Count <= 0)
                                foundEqNodes = DM.EditGameData_BookInfos.StaticEquipPage.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Book",
                                        attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });

                            if (foundEqNodes.Count > 0)
                            {
                                DM.XmlDataNode EQ_NODE_TO_USE = foundEqNodes[0].Copy();
                                int KEY_PAGE_ID = Convert.ToInt32(selectedItem);
                                if (KEY_PAGE_ID > 9000000 && KEY_PAGE_ID < 9999999)
                                    EQ_NODE_TO_USE.SetXmlInfoByPath("Name",
                                        DM.LocalizedGameDescriptions.GetDescriptionForBooks(selectedItem));
                                else
                                    EQ_NODE_TO_USE.SetXmlInfoByPath("Name",
                                        DM.LocalizedGameDescriptions.GetDescriptionForBooks(EQ_NODE_TO_USE.GetInnerTextByPath("TextId")));

                                DM.EditGameData_BookInfos.StaticEquipPage.rootDataNode.subNodes.Add(EQ_NODE_TO_USE);

                                List<DM.XmlDataNode> foundLocalizeBooks = DM.GameInfos.localizeInfos["Books"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("bookDescList/BookDesc",
                                    attributeToCheck: new Dictionary<string, string>() { { "BookID", selectedItem } });
                                if(foundLocalizeBooks.Count > 0)
                                {
                                    if (!DM.EditGameData_BookInfos.LocalizedBooks.rootDataNode.CheckIfGivenPathWithXmlInfoExists("bookDescList/BookDesc",
                                               attributeToCheck: new Dictionary<string, string>() { { "BookID", selectedItem } }))
                                    {
                                        DM.EditGameData_BookInfos.LocalizedBooks.rootDataNode.GetXmlDataNodesByPath("bookDescList").ActionOneItemSafe((DM.XmlDataNode bookDescList) =>
                                        {
                                            bookDescList.subNodes.Add(foundLocalizeBooks[0].Copy());
                                        });
                                    }
                                }

                                DM.GameInfos.staticInfos["DropBook"].rootDataNode.GetXmlDataNodesByPath("BookUse").ForEach((DM.XmlDataNode bookUseNode) =>
                                {
                                    List<string> dropItems = new List<string>();
                                    bookUseNode.GetXmlDataNodesByPath("DropItem").ForEach((DM.XmlDataNode dropItemNode) =>
                                    {
                                        dropItems.Add(dropItemNode.innerText);
                                    });
                                    if(dropItems.Contains(selectedItem))
                                    {
                                        if(!DM.EditGameData_BookInfos.StaticDropBook.rootDataNode.CheckIfGivenPathWithXmlInfoExists("BookUse", 
                                            attributeToCheck:new Dictionary<string, string>() { { "ID", bookUseNode.GetAttributesSafe("ID") } }))
                                            DM.EditGameData_BookInfos.StaticDropBook.rootDataNode.subNodes.Add(bookUseNode.Copy());
                                    }
                                });

                                InitSplCriticalPage();
                            }
                        }, SubWindows.InputInfoWithSearchWindow_PRESET.CRITICAL_BOOKS).ShowDialog();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"CriticalPageGridButtonClickEvents_Error_1"));
            }
        }
        #endregion   
        #region EDIT MENU - Cards Page
        private void InitSplCards()
        {
            SplCards.Children.Clear();
            DM.EditGameData_CardInfos.StaticCard.rootDataNode.ActionXmlDataNodesByPath("Card", (DM.XmlDataNode xmlDataNode) =>
            {
AddEditorControl(SplCards, xmlDataNode, () => new UC.EditCard(xmlDataNode, InitSplCards));
            });
        }

        private void BattleCardGridButtonClickEvents(object sender, RoutedEventArgs e)
        {
            Button clickButton = sender as Button;
            try
            {
                if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                {
                    MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                    return;
                }

                switch (clickButton.Name)
                {
                    case "BtnAddCard":
                        DM.EditGameData_CardInfos.StaticCard.rootDataNode.subNodes.Add(
                            DM.EditGameData_CardInfos.MakeNewCardBase());
                        InitSplCards();
                        ApplyCardTextModeToEditor();
                        break;
                    case "BtnCardModeData":
                        SetCardTextMode("Data");
                        break;
                    case "BtnCardModeCn":
                        SetCardTextMode("cn");
                        break;
                    case "BtnCardModeEn":
                        SetCardTextMode("en");
                        break;
                    case "BtnCardModeKr":
                        SetCardTextMode("kr");
                        break;
                    case "BtnCardModeJp":
                        SetCardTextMode("jp");
                        break;
                    case "BtnLoadCard":
                        new SubWindows.Global_InputInfoWithSearchWindow((string selectedItem) =>
                        {
                            List<DM.XmlDataNode> foundCardNodes = DM.GameInfos.staticInfos["Card"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Card",
                                attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });
                            if (foundCardNodes.Count <= 0)
                                foundCardNodes = DM.EditGameData_CardInfos.StaticCard.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Card",
                                            attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });

                            if (foundCardNodes.Count > 0)
                            {
                                DM.XmlDataNode CARD_NODE_TO_USE = foundCardNodes[0].Copy();
                                CARD_NODE_TO_USE.SetXmlInfoByPath("Name",
                                    DM.LocalizedGameDescriptions.GetDecriptionForCard(CARD_NODE_TO_USE.GetAttributesSafe("ID")));

                                DM.EditGameData_CardInfos.StaticCard.rootDataNode.subNodes.Add(CARD_NODE_TO_USE);

                                if (IsCardLocalizeTextMode())
                                {
                                    List<DM.XmlDataNode> foundLocalizeCards = DM.GameInfos.localizeInfos["BattlesCards"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("cardDescList/BattleCardDesc",
                                        attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });
                                    if (foundLocalizeCards.Count > 0)
                                    {
                                        if (!DM.EditGameData_CardInfos.LocalizedBattleCards.rootDataNode.CheckIfGivenPathWithXmlInfoExists("cardDescList/BattleCardDesc",
                                                   attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } }))
                                        {
                                            DM.EditGameData_CardInfos.LocalizedBattleCards.rootDataNode.GetXmlDataNodesByPath("cardDescList").ActionOneItemSafe((DM.XmlDataNode cardDescList) =>
                                            {
                                                cardDescList.subNodes.Add(foundLocalizeCards[0].Copy());
                                            });
                                        }
                                    }
                                }

                                DM.GameInfos.staticInfos["CardDropTable"].rootDataNode.GetXmlDataNodesByPath("DropTable").ForEach((DM.XmlDataNode dropTableNode) =>
                                {
                                    List<string> deopCards = new List<string>();
                                    dropTableNode.GetXmlDataNodesByPath("Card").ForEach((DM.XmlDataNode dropCardNode) =>
                                    {
                                        deopCards.Add(dropCardNode.innerText);
                                    });
                                    if (deopCards.Contains(selectedItem))
                                    {
                                        if (!DM.EditGameData_CardInfos.StaticCardDropTable.rootDataNode.CheckIfGivenPathWithXmlInfoExists("DropTable",
                                            attributeToCheck: new Dictionary<string, string>() { { "ID", dropTableNode.GetAttributesSafe("ID") } }))
                                            DM.EditGameData_CardInfos.StaticCardDropTable.rootDataNode.subNodes.Add(dropTableNode.Copy());
                                    }
                                });
                                InitSplCards();
                                ApplyCardTextModeToEditor();
                            }
                        }, SubWindows.InputInfoWithSearchWindow_PRESET.CARDS).ShowDialog();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"BattleCardGridButtonClickEvents_Error_1"));
            }
        }
        #endregion
        #region EDIT MENU - Stage Infos
        private void InitSplStages()
        {
            SplStages.Children.Clear();
            DM.EditGameData_StageInfo.StaticStageInfo.rootDataNode.ActionXmlDataNodesByPath("Stage", (DM.XmlDataNode xmlDataNode) =>
            {
AddEditorControl(SplStages, xmlDataNode, () => new UC.EditStage(xmlDataNode, InitSplStages));
            });
        }

        private void StageGridButtonClickEvents(object sender, RoutedEventArgs e)
        {

            Button clickButton = sender as Button;
            try
            {
                if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                {
                    MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                    return;
                }

                switch (clickButton.Name)
                {
                    case "BtnAddStage":
                        DM.EditGameData_StageInfo.StaticStageInfo.rootDataNode.subNodes.Add(
                        DM.EditGameData_StageInfo.MakeNewStageInfoBase());
                        InitSplStages();
                        ApplyStageTextModeToEditor();
                        break;
                    case "BtnStageModeData":
                        SetStageTextMode("Data");
                        break;
                    case "BtnStageModeCn":
                        SetStageTextMode("cn");
                        break;
                    case "BtnStageModeEn":
                        SetStageTextMode("en");
                        break;
                    case "BtnStageModeKr":
                        SetStageTextMode("kr");
                        break;
                    case "BtnStageModeJp":
                        SetStageTextMode("jp");
                        break;
                    case "BtnLoadStage":
                        new SubWindows.Global_InputInfoWithSearchWindow((string selectedItem) =>
                        {
                            List<DM.XmlDataNode> foundStageIds = DM.GameInfos.staticInfos["StageInfo"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Stage",
                                    attributeToCheck: new Dictionary<string, string>() { { "id", selectedItem } });
                            if (foundStageIds.Count <= 0)
                                foundStageIds = DM.EditGameData_StageInfo.StaticStageInfo.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Stage",
                                    attributeToCheck: new Dictionary<string, string>() { { "id", selectedItem } });

                            if (foundStageIds.Count > 0)
                            {
                                DM.XmlDataNode STAGE_NODE_TO_USE = foundStageIds[0].Copy();
                                DM.EditGameData_StageInfo.StaticStageInfo.rootDataNode.subNodes.Add(STAGE_NODE_TO_USE);

                                List <DM.XmlDataNode> foundLocalizeStageNames = DM.GameInfos.localizeInfos["StageName"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Name",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });
                                if (foundLocalizeStageNames.Count > 0)
                                {
                                    STAGE_NODE_TO_USE.SetXmlInfoByPath("Name", foundLocalizeStageNames[0].innerText);
                                    if (IsStageLocalizeTextMode()
                                        && !DM.EditGameData_StageInfo.LocalizedStageName.rootDataNode.CheckIfGivenPathWithXmlInfoExists("Name",
                                               attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } }))
                                    {
                                        DM.EditGameData_StageInfo.LocalizedStageName.rootDataNode.subNodes.Add(foundLocalizeStageNames[0].Copy());
                                    }
                                }
                                InitSplStages();
                                ApplyStageTextModeToEditor();
                            }
                        }, SubWindows.InputInfoWithSearchWindow_PRESET.EPISODE).ShowDialog();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"BattleCardGridButtonClickEvents_Error_1"));
            }
        }
        #endregion
        #region EDIT MENU - Enemy Infos
        private void InitSplEnemy()
        {
            SplEnemy.Children.Clear();
            DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo.rootDataNode.ActionXmlDataNodesByPath("Enemy", (DM.XmlDataNode xmlDataNode) =>
            {
AddEditorControl(SplEnemy, xmlDataNode, () => new UC.EditEnemyUnit(xmlDataNode, InitSplEnemy));
            });
        }

        private void EnemyGridButtonClickEvents(object sender, RoutedEventArgs e)
        {

            Button clickButton = sender as Button;
            try
            {
                if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                {
                    MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                    return;
                }

                switch (clickButton.Name)
                {
                    case "BtnAddEnemy":
                        DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo.rootDataNode.subNodes.Add(
                        DM.EditGameData_EnemyInfo.MakeNewEnemyUnitInfoBase());
                        InitSplEnemy();
                        ApplyEnemyTextModeToEditor();
                        break;
                    case "BtnEnemyModeData":
                        SetEnemyTextMode("Data");
                        break;
                    case "BtnEnemyModeCn":
                        SetEnemyTextMode("cn");
                        break;
                    case "BtnEnemyModeEn":
                        SetEnemyTextMode("en");
                        break;
                    case "BtnEnemyModeKr":
                        SetEnemyTextMode("kr");
                        break;
                    case "BtnEnemyModeJp":
                        SetEnemyTextMode("jp");
                        break;
                    case "BtnLoadEnemy":
                        new SubWindows.Global_InputInfoWithSearchWindow((string selectedItem) =>
                        {
                            List<DM.XmlDataNode> foundEnemyIds = DM.GameInfos.staticInfos["EnemyUnitInfo"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Enemy",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });
                            if (foundEnemyIds.Count <= 0)
                                foundEnemyIds = DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Enemy",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });

                            if (foundEnemyIds.Count > 0)
                            {
                                DM.XmlDataNode ENEMY_NODE_TO_USE = foundEnemyIds[0].Copy();
                                DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo.rootDataNode.subNodes.Add(ENEMY_NODE_TO_USE);

                                List<DM.XmlDataNode> foundLocalizeCharNames = DM.GameInfos.localizeInfos["CharactersName"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Name",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", ENEMY_NODE_TO_USE.GetInnerTextByPath("NameID") } });
                                if (foundLocalizeCharNames.Count > 0)
                                {
                                    if (IsEnemyLocalizeTextMode()
                                        && !DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.CheckIfGivenPathWithXmlInfoExists("Name",
                                               attributeToCheck: new Dictionary<string, string>() { { "ID", ENEMY_NODE_TO_USE.GetInnerTextByPath("NameID") } }))
                                    {
                                        DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.subNodes.Add(foundLocalizeCharNames[0].Copy());
                                    }
                                }
                                InitSplEnemy();
                                ApplyEnemyTextModeToEditor();
                            }
                        }, SubWindows.InputInfoWithSearchWindow_PRESET.ENEMIES).ShowDialog();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"BattleCardGridButtonClickEvents_Error_1"));
            }
        }
        #endregion
        #region EDIT MENU - Deck Infos
        private void InitSplDecks()
        {
            SplDecks.Children.Clear();
            DM.EditGameData_DeckInfo.StaticDeckInfo.rootDataNode.ActionXmlDataNodesByPath("Deck", (DM.XmlDataNode xmlDataNode) =>
            {
AddEditorControl(SplDecks, xmlDataNode, () => new UC.EditDeck(xmlDataNode, InitSplDecks));
            });
        }

        private void DecksGridButtonClickEvents(object sender, RoutedEventArgs e)
        {

            Button clickButton = sender as Button;
            try
            {
                if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                {
                    MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                    return;
                }

                switch (clickButton.Name)
                {
                    case "BtnAddDecks":
                        DM.EditGameData_DeckInfo.StaticDeckInfo.rootDataNode.subNodes.Add(
                        DM.EditGameData_DeckInfo.MakeNewDeckInfoBase());
                        InitSplDecks();
                        break;
                    case "BtnLoadDecks":
                        new SubWindows.Global_InputInfoWithSearchWindow((string selectedItem) =>
                        {
                            List<DM.XmlDataNode> foundDeckIds = DM.GameInfos.staticInfos["Deck"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Deck",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });
                            if (foundDeckIds.Count <= 0)
                                foundDeckIds = DM.EditGameData_DeckInfo.StaticDeckInfo.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Deck",
                                                attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });

                            if (foundDeckIds.Count > 0)
                            {
                                DM.XmlDataNode DECK_NODE_TO_USE = foundDeckIds[0].Copy();
                                DECK_NODE_TO_USE.RemoveXmlInfosByPath("Random");
                                DM.EditGameData_DeckInfo.StaticDeckInfo.rootDataNode.subNodes.Add(DECK_NODE_TO_USE);
                                InitSplDecks();
                            }
                        }, SubWindows.InputInfoWithSearchWindow_PRESET.DECKS).ShowDialog();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"BattleCardGridButtonClickEvents_Error_1"));
            }
        }
        #endregion
        #region EDIT MENU - Drop Book Infos
        private void InitSplDropBooks()
        {
            SplDropBooks.Children.Clear();
            DM.EditGameData_DropBookInfo.StaticDropBookInfo.rootDataNode.ActionXmlDataNodesByPath("BookUse", (DM.XmlDataNode xmlDataNode) =>
            {
AddEditorControl(SplDropBooks, xmlDataNode, () => new UC.EditDropBook(xmlDataNode, InitSplDropBooks));
            });
        }

        private void DropBookGridButtonClickEvents(object sender, RoutedEventArgs e)
        {

            Button clickButton = sender as Button;
            try
            {
                if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                {
                    MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                    return;
                }

                switch (clickButton.Name)
                {
                    case "BtnAddDropBooks":
                        DM.EditGameData_DropBookInfo.StaticDropBookInfo.rootDataNode.subNodes.Add(
                        DM.EditGameData_DropBookInfo.MakeNewDropBookInfoBase());
                        InitSplDropBooks();
                        ApplyDropBookTextModeToEditor();
                        break;
                    case "BtnDropBookModeData":
                        SetDropBookTextMode("Data");
                        break;
                    case "BtnDropBookModeCn":
                        SetDropBookTextMode("cn");
                        break;
                    case "BtnDropBookModeEn":
                        SetDropBookTextMode("en");
                        break;
                    case "BtnDropBookModeKr":
                        SetDropBookTextMode("kr");
                        break;
                    case "BtnDropBookModeJp":
                        SetDropBookTextMode("jp");
                        break;
                    case "BtnLoadDropBooks":
                        new SubWindows.Global_InputInfoWithSearchWindow((string selectedItem) =>
                        {
                            List<DM.XmlDataNode> foundDropBookIds = DM.GameInfos.staticInfos["DropBook"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BookUse",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });
                            if (foundDropBookIds.Count <= 0)
                                foundDropBookIds = DM.EditGameData_BookInfos.StaticDropBook.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BookUse",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });

                            if (foundDropBookIds.Count > 0)
                            {
                                DM.XmlDataNode DROP_BOOK_NODE_TO_USE = foundDropBookIds[0].Copy();
                                DM.EditGameData_DropBookInfo.StaticDropBookInfo.rootDataNode.subNodes.Add(DROP_BOOK_NODE_TO_USE);


                                #region Add localized book name
                                List<DM.XmlDataNode> foundLocalizeBookName = DM.GameInfos.localizeInfos["etc"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("text",
                                                                                                   attributeToCheck: new Dictionary<string, string>() { { "id", DROP_BOOK_NODE_TO_USE.GetInnerTextByPath("TextId") } });
                                if (foundLocalizeBookName.Count > 0)
                                {
                                    if (IsDropBookLocalizeTextMode()
                                        && !DM.EditGameData_DropBookInfo.HasLocalizedDropBookName(DROP_BOOK_NODE_TO_USE.GetInnerTextByPath("TextId")))
                                    {
                                        DM.EditGameData_DropBookInfo.LocalizedDropBookName.rootDataNode.subNodes.Add(foundLocalizeBookName[0].Copy());
                                    }
                                }
                                #endregion
                                #region Add additionanl card table info
                                List<DM.XmlDataNode> foundCardDropTables = DM.GameInfos.staticInfos["CardDropTable"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("DropTable",
                                        attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });

                                if (foundCardDropTables.Count > 0)
                                {
                                    if (!DM.EditGameData_DropBookInfo.StaticCardDropTableInfo.rootDataNode.CheckIfGivenPathWithXmlInfoExists("DropTable",
                                            attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } }))
                                    {
                                        DM.XmlDataNode CARD_DROP_TABLE_TO_USE = foundCardDropTables[0].Copy();
                                        DM.EditGameData_DropBookInfo.StaticCardDropTableInfo.rootDataNode.subNodes.Add(CARD_DROP_TABLE_TO_USE);
                                    }
                                }
                                #endregion

                                InitSplDropBooks();
                                ApplyDropBookTextModeToEditor();
                            }
                        }, SubWindows.InputInfoWithSearchWindow_PRESET.DROP_BOOK).ShowDialog();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"BattleCardGridButtonClickEvents_Error_1"));
            }
        }
        #endregion
        #region EDIT MENU - Passive Infos
        private void InitSplPassives()
        {
            SqlPassives.Children.Clear();
            DM.EditGameData_PassiveInfo.StaticPassiveList.rootDataNode.ActionXmlDataNodesByPath("Passive", (DM.XmlDataNode xmlDataNode) =>
            {
AddEditorControl(SqlPassives, xmlDataNode, () => new UC.EditPassive(xmlDataNode, InitSplPassives));
            });
        }

        private void PassiveGridButtonClickEvents(object sender, RoutedEventArgs e)
        {

            Button clickButton = sender as Button;
            try
            {
                if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                {
                    MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                    return;
                }

                switch (clickButton.Name)
                {
                    case "BtnPassiveModeCn":
                        SetEditorTextMode(EditorTextModeTarget.Passive, "cn");
                        break;
                    case "BtnPassiveModeEn":
                        SetEditorTextMode(EditorTextModeTarget.Passive, "en");
                        break;
                    case "BtnPassiveModeKr":
                        SetEditorTextMode(EditorTextModeTarget.Passive, "kr");
                        break;
                    case "BtnPassiveModeJp":
                        SetEditorTextMode(EditorTextModeTarget.Passive, "jp");
                        break;
                    case "BtnAddPassives":
                        DM.EditGameData_PassiveInfo.StaticPassiveList.rootDataNode.subNodes.Add(
                        DM.EditGameData_PassiveInfo.MakeNewPassiveListBase());
                        InitSplPassives();
                        break;
                    case "BtnLoadPassives":
                        new SubWindows.Global_InputInfoWithSearchWindow((string selectedItem) =>
                        {
                            List<DM.XmlDataNode> foundPassiveIds = DM.GameInfos.staticInfos["PassiveList"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Passive",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });
                            if (foundPassiveIds.Count <= 0)
                                foundPassiveIds = DM.EditGameData_PassiveInfo.StaticPassiveList.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Passive",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });

                            if (foundPassiveIds.Count > 0)
                            {
                                DM.XmlDataNode PASSIVE_NODE_TO_USE = foundPassiveIds[0].Copy();
                                DM.EditGameData_PassiveInfo.StaticPassiveList.rootDataNode.subNodes.Add(PASSIVE_NODE_TO_USE);


                                #region Add localized book name
                                List<DM.XmlDataNode> foundLocalizePassiveDesc = DM.GameInfos.localizeInfos["PassiveDesc"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("PassiveDesc",
                                                                                                   attributeToCheck: new Dictionary<string, string>() { { "ID", PASSIVE_NODE_TO_USE.GetAttributesSafe("ID") } });
                                if (foundLocalizePassiveDesc.Count > 0)
                                {
                                    if (!DM.EditGameData_PassiveInfo.LocalizedPassiveDesc.rootDataNode.CheckIfGivenPathWithXmlInfoExists("PassiveDesc",
                                               attributeToCheck: new Dictionary<string, string>() { { "ID", PASSIVE_NODE_TO_USE.GetAttributesSafe("ID") } }))
                                    {
                                        DM.EditGameData_PassiveInfo.LocalizedPassiveDesc.rootDataNode.subNodes.Add(foundLocalizePassiveDesc[0].Copy());
                                    }
                                }
                                #endregion

                                InitSplPassives();
                            }
                        }, SubWindows.InputInfoWithSearchWindow_PRESET.PASSIVE).ShowDialog();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"BattleCardGridButtonClickEvents_Error_1"));
            }
        }
        #endregion
        #region EDIT MENU - Card Ability Infos
        private void InitSplCardAbilities()
        {
            SqlCardAbilies.Children.Clear();
            DM.EditGameData_CardAbilityInfo.LocalizedCardAbility.rootDataNode.ActionXmlDataNodesByPath("BattleCardAbility", (DM.XmlDataNode xmlDataNode) =>
            {
AddEditorControl(SqlCardAbilies, xmlDataNode, () => new UC.EditCardAbility(xmlDataNode, InitSplCardAbilities));
            });
        }

        private void CardAbilityGridButtonClickEvents(object sender, RoutedEventArgs e)
        {

            Button clickButton = sender as Button;
            try
            {
                if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                {
                    MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                    return;
                }

                switch (clickButton.Name)
                {
                    case "BtnAddCardAbility":
                        DM.EditGameData_CardAbilityInfo.LocalizedCardAbility.rootDataNode.subNodes.Add(
                        DM.EditGameData_CardAbilityInfo.MakeNewCardAbilityInfoBase());
                        InitSplCardAbilities();
                        break;
                    case "BtnLoadCardAbility":
                        new SubWindows.Global_InputInfoWithSearchWindow((string selectedItem) =>
                        {
                            List<DM.XmlDataNode> foundCardAbilityIds = DM.GameInfos.localizeInfos["BattleCardAbilities"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BattleCardAbility",
                           attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });
                            if (foundCardAbilityIds.Count <= 0)
                                foundCardAbilityIds = DM.EditGameData_CardAbilityInfo.LocalizedCardAbility.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BattleCardAbility",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });

                            if (foundCardAbilityIds.Count > 0)
                            {
                                DM.XmlDataNode CARD_ABILITY_NODE_TO_USE = foundCardAbilityIds[0].Copy();
                                DM.EditGameData_CardAbilityInfo.LocalizedCardAbility.rootDataNode.subNodes.Add(CARD_ABILITY_NODE_TO_USE);
                                InitSplCardAbilities();
                            }
                        }, SubWindows.InputInfoWithSearchWindow_PRESET.ALL_ABILITES).ShowDialog();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"BattleCardGridButtonClickEvents_Error_1"));
            }
        }
        #endregion
        #region EDIT MENU - Buff Infos
        private void InitSplBuff()
        {
            SqlBuffs.Children.Clear();
            DM.EditGameData_Buff.LocalizedBuff.rootDataNode.ActionXmlDataNodesByPath("effectTextList/BattleEffectText", (DM.XmlDataNode xmlDataNode) =>
            {
AddEditorControl(SqlBuffs, xmlDataNode, () => new UC.EditBuff(xmlDataNode, InitSplBuff));
            });
        }

        private void BuffGridButtonClickEvents(object sender, RoutedEventArgs e)
        {

            Button clickButton = sender as Button;
            try
            {
                if (string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
                {
                    MainWindowButtonClickEvents(BtnSetWorkingSpace, null);
                    return;
                }

                switch (clickButton.Name)
                {
                    case "BtnAddBuff":
                        DM.EditGameData_Buff.LocalizedBuff.rootDataNode.ActionXmlDataNodesByPath("effectTextList", (DM.XmlDataNode effectTextList) => {
                            effectTextList.subNodes.Add(
                                DM.EditGameData_Buff.MakeNewBuffInfoBase());
                        });
                        InitSplBuff();
                        break;
                    case "BtnLoadBuff":
                        new SubWindows.Global_InputInfoWithSearchWindow((string selectedItem) =>
                        {
                            List<DM.XmlDataNode> foundBuffIds = DM.GameInfos.localizeInfos["EffectTexts"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("effectTextList/BattleEffectText",
                           attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });
                            if (foundBuffIds.Count <= 0)
                                foundBuffIds = DM.EditGameData_Buff.LocalizedBuff.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("effectTextList/BattleEffectText",
                                    attributeToCheck: new Dictionary<string, string>() { { "ID", selectedItem } });

                            if (foundBuffIds.Count > 0)
                            {
                                DM.XmlDataNode BUFF_NODE_TO_USE = foundBuffIds[0].Copy();
                                DM.EditGameData_Buff.LocalizedBuff.rootDataNode.ActionXmlDataNodesByPath("effectTextList", (DM.XmlDataNode effectTextList) => {
                                    effectTextList.subNodes.Add(
                                        BUFF_NODE_TO_USE);
                                });
                                InitSplBuff();
                            }
                        }, SubWindows.InputInfoWithSearchWindow_PRESET.BUFFS).ShowDialog();
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"BattleCardGridButtonClickEvents_Error_1"));
            }
        }
        #endregion


        #region Text editor functions
        public static List<string> EDITOR_SELECTION_MENU = new List<string>();

        private void InitLbxTextEditor()
        {
            LbxTextEditor.Items.Clear();
            if (DM.ExternalModWorkspace.IsCurrent)
            {
                var models = new[] { DM.EditGameData_BookInfos.StaticEquipPage, DM.EditGameData_BookInfos.StaticDropBook, DM.EditGameData_BookInfos.LocalizedBooks,
                    DM.EditGameData_CardInfos.StaticCard, DM.EditGameData_CardInfos.StaticCardDropTable, DM.EditGameData_CardInfos.LocalizedBattleCards,
                    DM.EditGameData_StageInfo.StaticStageInfo, DM.EditGameData_StageInfo.LocalizedStageName, DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo,
                    DM.EditGameData_EnemyInfo.LocalizedCharactersName, DM.EditGameData_DeckInfo.StaticDeckInfo, DM.EditGameData_DropBookInfo.StaticDropBookInfo,
                    DM.EditGameData_DropBookInfo.StaticCardDropTableInfo, DM.EditGameData_DropBookInfo.LocalizedDropBookName,
                    DM.EditGameData_PassiveInfo.StaticPassiveList, DM.EditGameData_PassiveInfo.LocalizedPassiveDesc,
                    DM.EditGameData_CardAbilityInfo.LocalizedCardAbility, DM.EditGameData_Buff.LocalizedBuff };
                for (int i = 0; i < models.Length; i++)
                {
                    string source = models[i]?.currentXmlFilePaths.FirstOrDefault(path => !string.IsNullOrEmpty(DM.Config.GetWorkspaceRelativePath(path)));
                    LbxTextEditor.Items.Add(source == null ? EDITOR_SELECTION_MENU[i] : DM.Config.GetWorkspaceRelativePath(source));
                }
                LbxTextEditor.SelectedIndex = 0;
                return;
            }
            EDITOR_SELECTION_MENU.ForEach((string menu) =>
            {
                LbxTextEditor.Items.Add(menu);
            });
            if (LbxTextEditor.Items.Count > 0)
                LbxTextEditor.SelectedIndex = 0;
        }

        public bool IsCriticalPageLocalizeTextMode()
        {
            return !DM.Config.IsCriticalPageDataTextMode();
        }

        public bool IsCardLocalizeTextMode()
        {
            return !DM.Config.IsCardDataTextMode();
        }

        public bool IsStageLocalizeTextMode()
        {
            return !DM.Config.IsStageDataTextMode();
        }

        public bool IsEnemyLocalizeTextMode()
        {
            return !DM.Config.IsEnemyDataTextMode();
        }

        public bool IsDropBookLocalizeTextMode()
        {
            return !DM.Config.IsDropBookDataTextMode();
        }

        private enum EditorTextModeTarget
        {
            CriticalPage,
            Card,
            Stage,
            Enemy,
            DropBook,
            Passive
        }

        private void SetCriticalPageTextMode(string mode)
        {
            SetEditorTextMode(EditorTextModeTarget.CriticalPage, mode);
        }

        private void SetCardTextMode(string mode)
        {
            SetEditorTextMode(EditorTextModeTarget.Card, mode);
        }

        private void SetStageTextMode(string mode)
        {
            SetEditorTextMode(EditorTextModeTarget.Stage, mode);
        }

        private void SetEnemyTextMode(string mode)
        {
            SetEditorTextMode(EditorTextModeTarget.Enemy, mode);
        }

        private void SetDropBookTextMode(string mode)
        {
            SetEditorTextMode(EditorTextModeTarget.DropBook, mode);
        }

        private void SetEditorTextMode(EditorTextModeTarget target, string mode)
        {
            string oldMode = GetEditorTextMode(target);
            if (!string.Equals(oldMode, mode, StringComparison.OrdinalIgnoreCase))
            {
                UpdateDebugInfo();
                bool wasLoading = DM.Config.IsLoadingWorkspace;
                DM.Config.IsLoadingWorkspace = true;
                try
                {
                    SetEditorTextModeConfig(target, mode);
                    DM.Config.SaveData();
                    LoadEditorTextDataForMode(target);
                    ReloadAllStackDatas();
                    ApplyTextModeToEditor(target);
                }
                finally { DM.Config.IsLoadingWorkspace = wasLoading; }
            }

            ApplyTextModeToEditor(target);
            UpdateDebugInfo();
        }

        private string GetEditorTextMode(EditorTextModeTarget target)
        {
            switch (target)
            {
                case EditorTextModeTarget.Card:
                    return DM.Config.config.cardTextMode;
                case EditorTextModeTarget.Stage:
                    return DM.Config.config.stageTextMode;
                case EditorTextModeTarget.Enemy:
                    return DM.Config.config.enemyTextMode;
                case EditorTextModeTarget.DropBook:
                    return DM.Config.config.dropBookTextMode;
                case EditorTextModeTarget.Passive:
                    return DM.Config.config.passiveTextMode;
                default:
                    return DM.Config.config.criticalPageTextMode;
            }
        }

        private void SetEditorTextModeConfig(EditorTextModeTarget target, string mode)
        {
            switch (target)
            {
                case EditorTextModeTarget.Card:
                    DM.Config.config.cardTextMode = mode;
                    break;
                case EditorTextModeTarget.Stage:
                    DM.Config.config.stageTextMode = mode;
                    break;
                case EditorTextModeTarget.Enemy:
                    DM.Config.config.enemyTextMode = mode;
                    break;
                case EditorTextModeTarget.DropBook:
                    DM.Config.config.dropBookTextMode = mode;
                    break;
                case EditorTextModeTarget.Passive:
                    DM.Config.config.passiveTextMode = mode;
                    break;
                default:
                    DM.Config.config.criticalPageTextMode = mode;
                    break;
            }
        }

        private void LoadEditorTextDataForMode(EditorTextModeTarget target)
        {
            switch (target)
            {
                case EditorTextModeTarget.Card:
                    DM.Config.LoadCardBattleCardsTextForMode();
                    break;
                case EditorTextModeTarget.Stage:
                    DM.Config.LoadStageNameTextForMode();
                    break;
                case EditorTextModeTarget.Enemy:
                    DM.Config.LoadEnemyCharactersNameTextForMode();
                    break;
                case EditorTextModeTarget.DropBook:
                    DM.Config.LoadDropBookNameTextForMode();
                    break;
                case EditorTextModeTarget.Passive:
                    DM.Config.LoadPassiveDescTextForMode();
                    break;
                default:
                    DM.Config.LoadCriticalPageBooksTextForMode();
                    break;
            }
        }

        private bool IsEditorLocalizeTextMode(EditorTextModeTarget target)
        {
            switch (target)
            {
                case EditorTextModeTarget.Card:
                    return IsCardLocalizeTextMode();
                case EditorTextModeTarget.Stage:
                    return IsStageLocalizeTextMode();
                case EditorTextModeTarget.Enemy:
                    return IsEnemyLocalizeTextMode();
                case EditorTextModeTarget.DropBook:
                    return IsDropBookLocalizeTextMode();
                case EditorTextModeTarget.Passive:
                    return true;
                default:
                    return IsCriticalPageLocalizeTextMode();
            }
        }

        private void ApplyCriticalPageTextModeToEditor()
        {
            ApplyTextModeToEditor(EditorTextModeTarget.CriticalPage);
        }

        private void ApplyCardTextModeToEditor()
        {
            ApplyTextModeToEditor(EditorTextModeTarget.Card);
        }

        private void ApplyStageTextModeToEditor()
        {
            ApplyTextModeToEditor(EditorTextModeTarget.Stage);
        }

        private void ApplyEnemyTextModeToEditor()
        {
            ApplyTextModeToEditor(EditorTextModeTarget.Enemy);
        }

        private void ApplyDropBookTextModeToEditor()
        {
            ApplyTextModeToEditor(EditorTextModeTarget.DropBook);
        }

        private void ApplyCurrentVisibleTextModeToEditor()
        {
            UpdateAllTextModeMenusAndButtons();
            if (GrdCriticalPage.Visibility == Visibility.Visible)
                ChangeDebugLocation(IsCriticalPageLocalizeTextMode() ? DEBUG_LOCATION.LOCALIZED_BOOKS : DEBUG_LOCATION.STATIC_EQUIP_PAGE);
            else if (GrdCards.Visibility == Visibility.Visible)
                ChangeDebugLocation(IsCardLocalizeTextMode() ? DEBUG_LOCATION.LOCALIZED_BATTLE_CARDS : DEBUG_LOCATION.STATIC_CARD);
            else if (GrdStages.Visibility == Visibility.Visible)
                ChangeDebugLocation(IsStageLocalizeTextMode() ? DEBUG_LOCATION.LOCALIZED_STAGE_NAME : DEBUG_LOCATION.STATIC_STAGE_INFO);
            else if (GrdEmemy.Visibility == Visibility.Visible)
                ChangeDebugLocation(IsEnemyLocalizeTextMode() ? DEBUG_LOCATION.LOCALIZED_CHAR_NAME : DEBUG_LOCATION.STATIC_ENEMY_INFO);
            else if (GrdDropBooks.Visibility == Visibility.Visible)
                ChangeDebugLocation(IsDropBookLocalizeTextMode() ? DEBUG_LOCATION.LOCALIZED_DROP_BOOK_NAME : DEBUG_LOCATION.STATIC_DROP_BOOK_INFO);
            else if (GrdPassives.Visibility == Visibility.Visible)
                ChangeDebugLocation(DEBUG_LOCATION.LOCALIZED_PASSIVE_DESC);
        }

        private void ApplyTextModeToEditor(EditorTextModeTarget target)
        {
            UpdateAllTextModeMenusAndButtons();
            ChangeDebugLocation(IsEditorLocalizeTextMode(target)
                ? GetLocalizeDebugLocation(target)
                : GetDataDebugLocation(target));
        }

        private DEBUG_LOCATION GetDataDebugLocation(EditorTextModeTarget target)
        {
            switch (target)
            {
                case EditorTextModeTarget.Card:
                    return DEBUG_LOCATION.STATIC_CARD;
                case EditorTextModeTarget.Stage:
                    return DEBUG_LOCATION.STATIC_STAGE_INFO;
                case EditorTextModeTarget.Enemy:
                    return DEBUG_LOCATION.STATIC_ENEMY_INFO;
                case EditorTextModeTarget.DropBook:
                    return DEBUG_LOCATION.STATIC_DROP_BOOK_INFO;
                default:
                    return DEBUG_LOCATION.STATIC_EQUIP_PAGE;
            }
        }

        private DEBUG_LOCATION GetLocalizeDebugLocation(EditorTextModeTarget target)
        {
            switch (target)
            {
                case EditorTextModeTarget.Card:
                    return DEBUG_LOCATION.LOCALIZED_BATTLE_CARDS;
                case EditorTextModeTarget.Stage:
                    return DEBUG_LOCATION.LOCALIZED_STAGE_NAME;
                case EditorTextModeTarget.Enemy:
                    return DEBUG_LOCATION.LOCALIZED_CHAR_NAME;
                case EditorTextModeTarget.DropBook:
                    return DEBUG_LOCATION.LOCALIZED_DROP_BOOK_NAME;
                case EditorTextModeTarget.Passive:
                    return DEBUG_LOCATION.LOCALIZED_PASSIVE_DESC;
                default:
                    return DEBUG_LOCATION.LOCALIZED_BOOKS;
            }
        }

        private void UpdateAllTextModeMenusAndButtons()
        {
            UpdateTextModeMenu(DEBUG_LOCATION.LOCALIZED_BOOKS,
                DM.Config.GetCriticalPageBooksTextPathToSave("", returnOnlyRelativePath: true));
            UpdateTextModeMenu(DEBUG_LOCATION.LOCALIZED_BATTLE_CARDS,
                DM.Config.GetCardBattleCardsTextPathToSave("", returnOnlyRelativePath: true));
            UpdateTextModeMenu(DEBUG_LOCATION.LOCALIZED_STAGE_NAME,
                DM.Config.GetStageNameTextPathToSave("", returnOnlyRelativePath: true));
            UpdateTextModeMenu(DEBUG_LOCATION.LOCALIZED_CHAR_NAME,
                DM.Config.GetEnemyCharactersNameTextPathToSave("", returnOnlyRelativePath: true));
            UpdateTextModeMenu(DEBUG_LOCATION.LOCALIZED_DROP_BOOK_NAME,
                DM.Config.GetDropBookNameTextPathToSave("", returnOnlyRelativePath: true));
            UpdateTextModeMenu(DEBUG_LOCATION.LOCALIZED_PASSIVE_DESC,
                DM.Config.GetPassiveDescTextPathToSave("", returnOnlyRelativePath: true));

            UpdateTextModeButtons();
        }

        private void UpdateTextModeMenu(DEBUG_LOCATION debugLocation, string relativePath)
        {
            if (EDITOR_SELECTION_MENU.Count > (int)debugLocation)
                EDITOR_SELECTION_MENU[(int)debugLocation] = relativePath;

            if (LbxTextEditor.Items.Count > (int)debugLocation)
                LbxTextEditor.Items[(int)debugLocation] = relativePath;
        }

        private void UpdateTextModeButtons()
        {
            SetTextModeButton(BtnCriticalBookModeData, DM.Config.config.criticalPageTextMode, "Data");
            SetTextModeButton(BtnCriticalBookModeCn, DM.Config.config.criticalPageTextMode, "cn");
            SetTextModeButton(BtnCriticalBookModeEn, DM.Config.config.criticalPageTextMode, "en");
            SetTextModeButton(BtnCriticalBookModeKr, DM.Config.config.criticalPageTextMode, "kr");
            SetTextModeButton(BtnCriticalBookModeJp, DM.Config.config.criticalPageTextMode, "jp");

            SetTextModeButton(BtnCardModeData, DM.Config.config.cardTextMode, "Data");
            SetTextModeButton(BtnCardModeCn, DM.Config.config.cardTextMode, "cn");
            SetTextModeButton(BtnCardModeEn, DM.Config.config.cardTextMode, "en");
            SetTextModeButton(BtnCardModeKr, DM.Config.config.cardTextMode, "kr");
            SetTextModeButton(BtnCardModeJp, DM.Config.config.cardTextMode, "jp");

            SetTextModeButton(BtnStageModeData, DM.Config.config.stageTextMode, "Data");
            SetTextModeButton(BtnStageModeCn, DM.Config.config.stageTextMode, "cn");
            SetTextModeButton(BtnStageModeEn, DM.Config.config.stageTextMode, "en");
            SetTextModeButton(BtnStageModeKr, DM.Config.config.stageTextMode, "kr");
            SetTextModeButton(BtnStageModeJp, DM.Config.config.stageTextMode, "jp");

            SetTextModeButton(BtnEnemyModeData, DM.Config.config.enemyTextMode, "Data");
            SetTextModeButton(BtnEnemyModeCn, DM.Config.config.enemyTextMode, "cn");
            SetTextModeButton(BtnEnemyModeEn, DM.Config.config.enemyTextMode, "en");
            SetTextModeButton(BtnEnemyModeKr, DM.Config.config.enemyTextMode, "kr");
            SetTextModeButton(BtnEnemyModeJp, DM.Config.config.enemyTextMode, "jp");

            SetTextModeButton(BtnDropBookModeData, DM.Config.config.dropBookTextMode, "Data");
            SetTextModeButton(BtnDropBookModeCn, DM.Config.config.dropBookTextMode, "cn");
            SetTextModeButton(BtnDropBookModeEn, DM.Config.config.dropBookTextMode, "en");
            SetTextModeButton(BtnDropBookModeKr, DM.Config.config.dropBookTextMode, "kr");
            SetTextModeButton(BtnDropBookModeJp, DM.Config.config.dropBookTextMode, "jp");
            SetTextModeButton(BtnPassiveModeCn, DM.Config.config.passiveTextMode, "cn");
            SetTextModeButton(BtnPassiveModeEn, DM.Config.config.passiveTextMode, "en");
            SetTextModeButton(BtnPassiveModeKr, DM.Config.config.passiveTextMode, "kr");
            SetTextModeButton(BtnPassiveModeJp, DM.Config.config.passiveTextMode, "jp");
        }

        private void SetTextModeButton(Button button, string currentMode, string mode)
        {
            bool isSelected = string.Equals(currentMode, mode, StringComparison.OrdinalIgnoreCase)
                || (string.IsNullOrEmpty(currentMode) && mode == "Data");
            button.Background = Tools.ColorTools.GetSolidColorBrushByHexStr(isSelected ? "#FFFFFFFF" : "#54000000");
            button.Foreground = Tools.ColorTools.GetSolidColorBrushByHexStr(isSelected ? "#FF000000" : "#FFFFD9A3");
            button.BorderBrush = Tools.ColorTools.GetSolidColorBrushByHexStr(isSelected ? "#FFFDC61B" : "#54FFFFFF");
        }

        /// <summary>
        /// Update debugging info
        /// </summary>
        public void UpdateDebugInfo()
        {
            if (DM.Config.IsLoadingWorkspace || !DM.Config.WorkspaceLoaded)
                return;
            if (DM.WorkspaceAccess.IsReadOnly)
            {
                if (LbxTextEditor.SelectedItem != null)
                {
                    string path = Path.Combine(DM.Config.CurrentWorkingDirectory, LbxTextEditor.SelectedItem.ToString());
                    TbxTextEditor.Text = File.Exists(path) ? DM.ExternalModWorkspace.ReadSource(File.ReadAllBytes(path)) : "此分类未提供可识别的源文件。";
                }
                TbxTextEditorLog.Text = "只读模式：可选择原编辑面板浏览。\n" + DM.ExternalModWorkspace.Current?.Summary;
                return;
            }
            if (!string.IsNullOrEmpty(DM.Config.CurrentWorkingDirectory))
            {
                string LOG_MESSAGES = "";

                try
                {
                    if (GrdCriticalPage.Visibility == Visibility.Visible)
                    {
                        SaveCriticalPageData();
                    }
                    if (GrdCards.Visibility == Visibility.Visible)
                    {
                        SaveCardData();
                    }
                    if (GrdStages.Visibility == Visibility.Visible)
                    {
                        SaveStageData();
                    }
                    if (GrdEmemy.Visibility == Visibility.Visible)
                    {
                        SaveEnemyData();
                    }
                    if (GrdDecks.Visibility == Visibility.Visible)
                    {
                        DM.EditGameData_DeckInfo.StaticDeckInfo.SaveNodeData(DM.Config.GetStaticPathToSave(DM.EditGameData_DeckInfo.StaticDeckInfo, DM.Config.CurrentWorkingDirectory));

                    }
                    if (GrdDropBooks.Visibility == Visibility.Visible)
                    {
                        SaveDropBookData();
                    }
                    if (GrdPassives.Visibility == Visibility.Visible)
                    {
                        DM.EditGameData_PassiveInfo.StaticPassiveList.SaveNodeData(DM.Config.GetStaticPathToSave(DM.EditGameData_PassiveInfo.StaticPassiveList, DM.Config.CurrentWorkingDirectory));
                        DM.EditGameData_PassiveInfo.LocalizedPassiveDesc.SaveNodeData(DM.Config.GetPassiveDescTextPathToSave(DM.Config.CurrentWorkingDirectory));
                    }
                    if (GrdCardAbilities.Visibility == Visibility.Visible)
                        DM.EditGameData_CardAbilityInfo.LocalizedCardAbility.SaveNodeData(DM.Config.GetLocalizePathToSave(DM.EditGameData_CardAbilityInfo.LocalizedCardAbility, DM.Config.CurrentWorkingDirectory));
                    if (GrdBuff.Visibility == Visibility.Visible)
                        DM.EditGameData_Buff.LocalizedBuff.SaveNodeData(DM.Config.GetLocalizePathToSave(DM.EditGameData_Buff.LocalizedBuff, DM.Config.CurrentWorkingDirectory));

                    string debugFileName = "";
                    if (LbxTextEditor.SelectedItem != null)
                    {
                        debugFileName = DM.Config.GetPathFromRelativePath(LbxTextEditor.SelectedItem.ToString(), DM.Config.CurrentWorkingDirectory);
                        if (File.Exists(debugFileName))
                            TbxTextEditor.Text = File.ReadAllText(debugFileName);
                        else if (DM.ExternalModWorkspace.IsCurrent)
                            TbxTextEditor.Text = "此分类未提供可识别的源文件。";
                    }

                    LOG_MESSAGES += $"[*] {DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.LOGGING, $"Output_Logging_Complete_1")}\n";

                }
                catch (Exception ex)
                {
                    LOG_MESSAGES += $"[!] {DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.LOGGING, $"Output_Logging_Error_1")} \n> {ex.Message}\n"; ;
                }

                try
                {
                    LOG_MESSAGES += DM.ExternalModWorkspace.IsCurrent
                        ? "已保留原始结构、未知字段和 DLL。\n" + string.Join("\n", DM.ExternalModWorkspace.Current.Warnings)
                        : DM.CheckDatas.CheckAllDatas();
                }
                catch (Exception ex)
                {
                    LOG_MESSAGES += $"[!] {DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.LOGGING, $"Output_Logging_Error_2")} \n> {ex.Message}\n";
                }

                TbxTextEditorLog.Text = LOG_MESSAGES;
                TbxTextEditorLog.ToolTip = LOG_MESSAGES;
            }
        }

        /// <summary>
        /// Change debug location
        /// </summary>
        /// <param name="DEBUG_INDEX">Debug index to use</param>
        public void ChangeDebugLocation(DEBUG_LOCATION DEBUG_INDEX)
        {
            LbxTextEditor.SelectedIndex = (int)DEBUG_INDEX;
        }
        /// <summary>
        /// Debug information index
        /// </summary>
        public enum DEBUG_LOCATION
        { 
            STATIC_EQUIP_PAGE = 0,
            STATIC_DROP_BOOK = 1,
            LOCALIZED_BOOKS = 2,

            STATIC_CARD = 3,
            STATIC_CARD_DROP_TABLE=4,
            LOCALIZED_BATTLE_CARDS=5,

            STATIC_STAGE_INFO=6,
            LOCALIZED_STAGE_NAME=7,

            STATIC_ENEMY_INFO=8,
            LOCALIZED_CHAR_NAME=9,

            STATIC_DECKS=10,

            STATIC_DROP_BOOK_INFO=11,
            STATIC_CARD_DROP_TABLE_INFO=12,
            LOCALIZED_DROP_BOOK_NAME=13,

            STATIC_PASSIVE_INTO=14,
            LOCALIZED_PASSIVE_DESC=15,

            LOCALIZED_CARD_ABILITY_DESC=16,
            
            LOCALIZED_BUFF_DESC=17
        }


        private void EditorButtonClickEvents(object sender, RoutedEventArgs e)
        {
            if (DM.ExternalModWorkspace.IsCurrent) return;
            Button clickButton = sender as Button;
            try
            {
                switch (clickButton.Name)
                {
                    case "BtnReverseLoad":
                        if (LbxTextEditor.SelectedItem != null)
                        {
                            string FILE_NAME_TO_RELOAD = DM.Config.GetPathFromRelativePath(LbxTextEditor.SelectedItem.ToString(), DM.Config.CurrentWorkingDirectory);
                            if (File.Exists(FILE_NAME_TO_RELOAD))
                            {
                                System.Xml.XmlDocument validation = new System.Xml.XmlDocument();
                                validation.LoadXml(TbxTextEditor.Text);
                                Tools.AtomicFile.WriteAllBytes(FILE_NAME_TO_RELOAD, System.Text.Encoding.UTF8.GetBytes(TbxTextEditor.Text));
                                DM.XmlData RELOADED_XML_DATA = new DM.XmlData(FILE_NAME_TO_RELOAD);

                                switch(LbxTextEditor.SelectedIndex)
                                {
                                    case 0: DM.EditGameData_BookInfos.StaticEquipPage = RELOADED_XML_DATA; break;
                                    case 1: DM.EditGameData_BookInfos.StaticDropBook = RELOADED_XML_DATA; break;
                                    case 2: DM.EditGameData_BookInfos.LocalizedBooks = RELOADED_XML_DATA; break;

                                    case 3: DM.EditGameData_CardInfos.StaticCard = RELOADED_XML_DATA; break;
                                    case 4: DM.EditGameData_CardInfos.StaticCardDropTable = RELOADED_XML_DATA; break;
                                    case 5: DM.EditGameData_CardInfos.LocalizedBattleCards = RELOADED_XML_DATA; break;

                                    case 6: DM.EditGameData_StageInfo.StaticStageInfo = RELOADED_XML_DATA; break;
                                    case 7: DM.EditGameData_StageInfo.LocalizedStageName = RELOADED_XML_DATA; break;

                                    case 8: DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo = RELOADED_XML_DATA; break;
                                    case 9: DM.EditGameData_EnemyInfo.LocalizedCharactersName = RELOADED_XML_DATA; break;

                                    case 10: DM.EditGameData_DeckInfo.StaticDeckInfo = RELOADED_XML_DATA; break;

                                    case 11: DM.EditGameData_DropBookInfo.StaticDropBookInfo = RELOADED_XML_DATA; break;
                                    case 12: DM.EditGameData_DropBookInfo.StaticCardDropTableInfo = RELOADED_XML_DATA; break;
                                    case 13: DM.EditGameData_DropBookInfo.LocalizedDropBookName = RELOADED_XML_DATA; break;

                                    case 14: DM.EditGameData_PassiveInfo.StaticPassiveList = RELOADED_XML_DATA; break;
                                    case 15: DM.EditGameData_PassiveInfo.LocalizedPassiveDesc = RELOADED_XML_DATA; break;

                                    case 16: DM.EditGameData_CardAbilityInfo.LocalizedCardAbility = RELOADED_XML_DATA; break;

                                    case 17: DM.EditGameData_Buff.LocalizedBuff = RELOADED_XML_DATA; break;
                                }
                                DM.Config.LoadExistingModFilesIntoEditData();
                                ReloadAllStackDatas();
                            }
                            TbxTextEditor.Text = File.ReadAllText(FILE_NAME_TO_RELOAD);
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                Tools.MessageBoxTools.ShowErrorMessageBox(ex,
                    DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.MAIN_WINDOW, $"MainWindowButtonClickEvents_Error_7"));
            }
        }
        #endregion

        private void LbxTextEditor_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (LbxTextEditor.SelectedItem != null)
            {
                LblTextEditor.Content = LbxTextEditor.SelectedItem.ToString();
                LblTextEditor.ToolTip = LbxTextEditor.SelectedItem.ToString();
            }
            UpdateDebugInfo();
        }

        private void SaveCriticalPageData()
        {
            if (!DM.ExternalModWorkspace.IsCurrent && IsCriticalPageLocalizeTextMode())
                foreach (DM.XmlDataNode book in DM.EditGameData_BookInfos.StaticEquipPage.rootDataNode.GetXmlDataNodesByPath("Book"))
                    if (string.IsNullOrEmpty(book.GetInnerTextByPath("TextId")) || book.GetInnerTextByPath("TextId") == "-1")
                        book.SetXmlInfoByPath("TextId", book.GetAttributesSafe("ID"));
            DM.EditGameData_BookInfos.StaticEquipPage.SaveNodeData(
                DM.Config.GetStaticPathToSave(DM.EditGameData_BookInfos.StaticEquipPage, DM.Config.CurrentWorkingDirectory));
            DM.EditGameData_BookInfos.StaticDropBook.SaveNodeData(
                DM.Config.GetStaticPathToSave(DM.EditGameData_BookInfos.StaticDropBook, DM.Config.CurrentWorkingDirectory));

            if (IsCriticalPageLocalizeTextMode() || HasCriticalPageBooksTextData())
            {
                DM.EditGameData_BookInfos.LocalizedBooks.SaveNodeData(
                    DM.Config.GetCriticalPageBooksTextPathToSave(DM.Config.CurrentWorkingDirectory));
            }
        }

        private bool HasCriticalPageBooksTextData()
        {
            return DM.EditGameData_BookInfos.LocalizedBooks.rootDataNode
                .GetXmlDataNodesByPath("bookDescList/BookDesc").Count > 0;
        }

        private void SaveCardData()
        {
            DM.EditGameData_CardInfos.StaticCard.SaveNodeData(
                DM.Config.GetStaticPathToSave(DM.EditGameData_CardInfos.StaticCard, DM.Config.CurrentWorkingDirectory));
            DM.EditGameData_CardInfos.StaticCardDropTable.SaveNodeData(
                DM.Config.GetStaticPathToSave(DM.EditGameData_CardInfos.StaticCardDropTable, DM.Config.CurrentWorkingDirectory));

            if (IsCardLocalizeTextMode()
                || (DM.Config.IsLoadedFromCurrentWorkspace(DM.EditGameData_CardInfos.LocalizedBattleCards) && HasCardBattleCardsTextData()))
            {
                DM.EditGameData_CardInfos.LocalizedBattleCards.SaveNodeData(
                    DM.Config.GetCardBattleCardsTextPathToSave(DM.Config.CurrentWorkingDirectory));
            }
        }

        private bool HasCardBattleCardsTextData()
        {
            return DM.EditGameData_CardInfos.LocalizedBattleCards.rootDataNode
                .GetXmlDataNodesByPath("cardDescList/BattleCardDesc").Count > 0;
        }

        private void SaveStageData()
        {
            DM.EditGameData_StageInfo.StaticStageInfo.SaveNodeData(
                DM.Config.GetStaticPathToSave(DM.EditGameData_StageInfo.StaticStageInfo, DM.Config.CurrentWorkingDirectory));

            if (IsStageLocalizeTextMode()
                || (DM.Config.IsLoadedFromCurrentWorkspace(DM.EditGameData_StageInfo.LocalizedStageName) && HasStageNameTextData()))
            {
                DM.EditGameData_StageInfo.LocalizedStageName.SaveNodeData(
                    DM.Config.GetStageNameTextPathToSave(DM.Config.CurrentWorkingDirectory));
            }
        }

        private bool HasStageNameTextData()
        {
            return DM.EditGameData_StageInfo.LocalizedStageName.rootDataNode
                .GetXmlDataNodesByPath("Name").Count > 0;
        }

        private void SaveEnemyData()
        {
            DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo.SaveNodeData(
                DM.Config.GetStaticPathToSave(DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo, DM.Config.CurrentWorkingDirectory));

            if (IsEnemyLocalizeTextMode()
                || (DM.Config.IsLoadedFromCurrentWorkspace(DM.EditGameData_EnemyInfo.LocalizedCharactersName) && HasEnemyCharactersNameTextData()))
            {
                DM.EditGameData_EnemyInfo.LocalizedCharactersName.SaveNodeData(
                    DM.Config.GetEnemyCharactersNameTextPathToSave(DM.Config.CurrentWorkingDirectory));
            }
        }

        private bool HasEnemyCharactersNameTextData()
        {
            return DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode
                .GetXmlDataNodesByPath("Name").Count > 0;
        }

        private void SaveDropBookData()
        {
            DM.EditGameData_DropBookInfo.StaticDropBookInfo.SaveNodeData(
                DM.Config.GetStaticPathToSave(DM.EditGameData_DropBookInfo.StaticDropBookInfo, DM.Config.CurrentWorkingDirectory));
            DM.EditGameData_DropBookInfo.StaticCardDropTableInfo.SaveNodeData(
                DM.Config.GetStaticPathToSave(DM.EditGameData_DropBookInfo.StaticCardDropTableInfo, DM.Config.CurrentWorkingDirectory));

            if (IsDropBookLocalizeTextMode()
                || (DM.Config.IsLoadedFromCurrentWorkspace(DM.EditGameData_DropBookInfo.LocalizedDropBookName) && HasDropBookNameTextData()))
            {
                DM.EditGameData_DropBookInfo.LocalizedDropBookName.SaveNodeData(
                    DM.Config.GetDropBookNameTextPathToSave(DM.Config.CurrentWorkingDirectory));
            }
        }

        private bool HasDropBookNameTextData()
        {
            return DM.EditGameData_DropBookInfo.GetLocalizedDropBookNameCount() > 0;
        }
    }
}
