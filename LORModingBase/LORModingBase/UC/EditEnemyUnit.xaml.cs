using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace LORModingBase.UC
{
    /// <summary>
    /// EditEnemyUnit.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class EditEnemyUnit : UserControl
    {
        DM.XmlDataNode innerEnemyNode = null;
        Action initStack = null;
        bool isInitializing = false;

        #region Init controls
        public EditEnemyUnit(DM.XmlDataNode innerEnemyNode, Action initStack)
        {
            InitializeComponent();
            Tools.WindowControls.LocalizeWindowControls(this, DM.LANGUAGE_FILE_NAME.ENEMY_INFO);
            this.innerEnemyNode = innerEnemyNode;
            this.initStack = initStack;

            isInitializing = true;
            TbxEnemyUniqueID.Text = innerEnemyNode.GetAttributesSafe("ID");
            TbxNameID.Text = innerEnemyNode.GetInnerTextByPath("NameID");
            TbxEnemyName.Text = GetEnemyNameForCurrentTextMode();
            TbxMinHeight.Text = innerEnemyNode.GetInnerTextByPath("MinHeight");
            TbxMaxHeight.Text = innerEnemyNode.GetInnerTextByPath("MaxHeight");
            isInitializing = false;


            innerEnemyNode.ActionIfInnertTextIsNotNullOrEmpty("BookId", (string innerText) =>
            {
                string BOOK_WORD = DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.ENEMY_INFO, $"BOOK");

                BtnBookID.ToolTip = $"{BOOK_WORD} : {DM.FullyLoclalizedGameDescriptions.GetFullDescriptionForKeyBook(innerText)}";

                LblBookID.Content = $"{BOOK_WORD} : {DM.FullyLoclalizedGameDescriptions.GetFullDescriptionForKeyBook(innerText)}";
                BtnBookID.Content = "          ";
            });
            innerEnemyNode.ActionIfInnertTextIsNotNullOrEmpty("DeckId", (string innerText) =>
            {
                string DECK_WORD = DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.ENEMY_INFO, $"DECK");

                BtnDeckID.ToolTip = $"{DECK_WORD} : {DM.LocalizedGameDescriptions.GetDecriptionForDeck(innerText)}";

                LblDeckID.Content = $"{DECK_WORD} : {DM.LocalizedGameDescriptions.GetDecriptionForDeck(innerText)}";
                BtnDeckID.Content = "          ";
            });

            InitRetreatButton();
            InitRewards();
            MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
        }

        private string GetEnemyNameForCurrentTextMode()
        {
            string dataName = innerEnemyNode.GetInnerTextByPath("Name");
            string localizedName = GetLocalizedEnemyName();

            if (MainWindow.mainWindow.IsEnemyLocalizeTextMode())
                return string.IsNullOrEmpty(localizedName) ? dataName : localizedName;
            return string.IsNullOrEmpty(dataName) ? localizedName : dataName;
        }

        private string GetLocalizedEnemyName()
        {
            string nameID = innerEnemyNode.GetInnerTextByPath("NameID");
            if (string.IsNullOrEmpty(nameID))
                return "";

            if (DM.EditGameData_EnemyInfo.LocalizedCharactersName != null
                && DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode != null)
            {
                List<DM.XmlDataNode> foundLocalizeCharNames = DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Name",
                    attributeToCheck: new Dictionary<string, string>() { { "ID", nameID } });
                if (foundLocalizeCharNames.Count > 0)
                    return foundLocalizeCharNames[0].innerText;
            }

            List<DM.XmlDataNode> foundGameCharNames = DM.GameInfos.localizeInfos["CharactersName"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Name",
                attributeToCheck: new Dictionary<string, string>() { { "ID", nameID } });
            if (foundGameCharNames.Count > 0)
                return foundGameCharNames[0].innerText;
            return "";
        }

        private void InitRetreatButton()
        {
            if(innerEnemyNode.GetInnerTextByPath("Retreat") == "true")
            {
                BtnRetreat.Background = Tools.ColorTools.GetImageBrushFromPath(this, "../Resources/IconYesRetreat.png");
                BtnRetreat.ToolTip = $"{DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.ENEMY_INFO, $"%BtnRetreat_ToolTip%")} (ON)";
            }
            else
            {
                BtnRetreat.Background = Tools.ColorTools.GetImageBrushFromPath(this, "../Resources/IconNoRetreat.png");
                BtnRetreat.ToolTip = $"{DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.ENEMY_INFO, $"%BtnRetreat_ToolTip%")} (OFF)";
            }
        }

        private void InitRewards()
        {
            SqlRewards.Children.Clear();
            innerEnemyNode.ActionXmlDataNodesByPath("DropTable", (DM.XmlDataNode dropTableNode) =>
            {
                string EMOTION_LEVEL = dropTableNode.GetAttributesSafe("Level");
                dropTableNode.ActionXmlDataNodesByPath("DropItem", (DM.XmlDataNode dropItem) =>
                {
                    SqlRewards.Children.Add(new EditEmotionReward(dropItem, EMOTION_LEVEL));
                });
            });
        } 
        #endregion

        /// <summary>
        /// Reflect text chagnes in TextBox
        /// </summary>
        private void ReflectTextChangeInTextBox(object sender, TextChangedEventArgs e)
        {
            if (DM.Config.IsLoadingWorkspace) return;
            if (innerEnemyNode == null || isInitializing)
                return;

            TextBox tbx = sender as TextBox;
            switch (tbx.Name)
            {
                case "TbxNameID":
                    #region Add new name ID if not exist
                    string PREV_NAME_ID = innerEnemyNode.GetInnerTextByPath("NameID");
                    innerEnemyNode.SetXmlInfoByPath("NameID", tbx.Text);
                    if (MainWindow.mainWindow.IsEnemyLocalizeTextMode())
                    {
                        List<DM.XmlDataNode> foundLocalizeCharNamesNameID = DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Name",
                            attributeToCheck: new Dictionary<string, string>() { { "ID", innerEnemyNode.GetInnerTextByPath("NameID") } });
                        if (foundLocalizeCharNamesNameID.Count <= 0 && !string.IsNullOrEmpty(tbx.Text))
                            DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.subNodes.Add(DM.EditGameData_EnemyInfo.MakeNewCharactersNameBase(tbx.Text, TbxEnemyName.Text));
                    }
                    #endregion
                    #region Remove prev name ID if not exist
                    if(MainWindow.mainWindow.IsEnemyLocalizeTextMode()
                        && !DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo.rootDataNode.CheckIfGivenPathWithXmlInfoExists("Enemy/NameID", PREV_NAME_ID))
                        DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.RemoveXmlInfosByPath("Name",
                            attributeToCheck: new Dictionary<string, string>() { { "ID" , PREV_NAME_ID } });
                    #endregion


                    MainWindow.mainWindow.UpdateDebugInfo();
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.mainWindow.IsEnemyLocalizeTextMode()
                        ? MainWindow.DEBUG_LOCATION.LOCALIZED_CHAR_NAME
                        : MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                    break;
                case "TbxEnemyName":
                    if (MainWindow.mainWindow.IsEnemyLocalizeTextMode())
                    {
                        List<DM.XmlDataNode> foundLocalizeCharNames = DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Name",
                            attributeToCheck: new Dictionary<string, string>() { { "ID", innerEnemyNode.GetInnerTextByPath("NameID") } });
                        if(foundLocalizeCharNames.Count > 0)
                            foundLocalizeCharNames[0].innerText = tbx.Text;
                        else if (!string.IsNullOrEmpty(innerEnemyNode.GetInnerTextByPath("NameID")))
                            DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.subNodes.Add(DM.EditGameData_EnemyInfo.MakeNewCharactersNameBase(TbxNameID.Text, tbx.Text));
                    }
                    else
                        innerEnemyNode.SetXmlInfoByPathAndEmptyWillRemove("Name", tbx.Text);
                    MainWindow.mainWindow.UpdateDebugInfo();
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.mainWindow.IsEnemyLocalizeTextMode()
                        ? MainWindow.DEBUG_LOCATION.LOCALIZED_CHAR_NAME
                        : MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                    break;
                case "TbxMinHeight":
                    innerEnemyNode.SetXmlInfoByPath("MinHeight", tbx.Text);
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                    break;
                case "TbxMaxHeight":
                    innerEnemyNode.SetXmlInfoByPath("MaxHeight", tbx.Text);
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                    break;
                case "TbxEnemyUniqueID":
                    innerEnemyNode.attribute["ID"] = tbx.Text;
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                    break;
            }
            MainWindow.mainWindow.UpdateDebugInfo();
        }

        private void SelectItemButtonEvents(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            switch (btn.Name)
            {
                case "BtnBookID":
                    new SubWindows.Global_InputInfoWithSearchWindow(null, SubWindows.InputInfoWithSearchWindow_PRESET.CRITICAL_BOOKS,
                        (string selectedItem, string packageId) =>
                    {
                        innerEnemyNode.SetXmlInfoByPath("BookId", selectedItem,
                            new Dictionary<string, string> { { "Pid", packageId } });
                        string BOOK_WORD = DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.ENEMY_INFO, $"BOOK");

                        BtnBookID.ToolTip = $"{BOOK_WORD} : {DM.FullyLoclalizedGameDescriptions.GetFullDescriptionForKeyBook(selectedItem)}";

                        LblBookID.Content = $"{BOOK_WORD} : {DM.FullyLoclalizedGameDescriptions.GetFullDescriptionForKeyBook(selectedItem)}";
                        BtnBookID.Content = "          ";
                    }).ShowDialog();
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                    break;
                case "BtnDeckID":
                    new SubWindows.Global_InputInfoWithSearchWindow(null, SubWindows.InputInfoWithSearchWindow_PRESET.DECKS,
                        (string selectedItem, string packageId) =>
                    {
                        innerEnemyNode.SetXmlInfoByPath("DeckId", selectedItem,
                            new Dictionary<string, string> { { "Pid", packageId } });
                        string DECK_WORD = DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.ENEMY_INFO, $"DECK");

                        BtnDeckID.ToolTip = $"{DECK_WORD} : {DM.LocalizedGameDescriptions.GetDecriptionForDeck(selectedItem)}";

                        LblDeckID.Content = $"{DECK_WORD} : {DM.LocalizedGameDescriptions.GetDecriptionForDeck(selectedItem)}";
                        BtnDeckID.Content = "          ";
                    }).ShowDialog();
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_DECKS);
                    break;

                case "BtnRewardLevel_0":
                case "BtnRewardLevel_1":
                case "BtnRewardLevel_2":
                case "BtnRewardLevel_3":
                    string DROP_BOOK_LEVEL = btn.Name.Split('_').Last();
                    List<string> dropTableItems = new List<string>();
                    innerEnemyNode.ActionXmlDataNodesByAttributeWithPath("DropTable", "Level", DROP_BOOK_LEVEL, (DM.XmlDataNode dropTableNode) =>
                    {
                        dropTableNode.ActionXmlDataNodesByPath("DropItem", (DM.XmlDataNode dropItemNode) =>
                        {
                            dropTableItems.Add(DM.FullyLoclalizedGameDescriptions.GetFullDescriptionForDropBook(dropItemNode.innerText));
                        });
                    });
                    new SubWindows.Global_AddItemToListWindow((string addedDropBookItemID) =>
                    {
                        if (!innerEnemyNode.CheckIfGivenPathWithXmlInfoExists("DropTable",
                            attributeToCheck: new Dictionary<string, string>() { { "Level", DROP_BOOK_LEVEL } }))
                        {
                            innerEnemyNode.AddXmlInfoByPath("DropTable",
                                attributePairsToSet: new Dictionary<string, string>() { { "Level", DROP_BOOK_LEVEL } });
                        }

                        innerEnemyNode.ActionXmlDataNodesByAttributeWithPath("DropTable", "Level", DROP_BOOK_LEVEL, (DM.XmlDataNode dropTableNode) =>
                        {
                            dropTableNode.AddXmlInfoByPath("DropItem", valueToSet: addedDropBookItemID,
                                attributePairsToSet: new Dictionary<string, string>() { { "Prob", "1" } });
                        });

                        MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                        MainWindow.mainWindow.UpdateDebugInfo();
                    }, (string deletedDropBookItemID) =>
                    {
                        innerEnemyNode.ActionXmlDataNodesByAttributeWithPath("DropTable", "Level", DROP_BOOK_LEVEL, (DM.XmlDataNode dropTableNode) =>
                        {
                            dropTableNode.RemoveXmlInfosByPath("DropItem", deletedDropBookItemID);
                        });

                        List<string> dropIDs = new List<string>();
                        innerEnemyNode.ActionXmlDataNodesByAttributeWithPath("DropTable", "Level", DROP_BOOK_LEVEL, (DM.XmlDataNode dropTableNode) =>
                        {
                            dropTableNode.ActionXmlDataNodesByPath("DropItem", (DM.XmlDataNode dropItemNode) =>
                            {
                                dropIDs.Add(dropItemNode.innerText);
                            });
                        });
                        if (dropIDs.Count <= 0)
                            innerEnemyNode.RemoveXmlInfosByPath("DropTable",
                                attributeToCheck: new Dictionary<string, string>() { { "Level", DROP_BOOK_LEVEL } });

                        MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                        MainWindow.mainWindow.UpdateDebugInfo();
                    }, dropTableItems, SubWindows.AddItemToListWindow_PRESET.DROP_BOOK).ShowDialog();
                    InitRewards();
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                    break;
            }
        }

        /// <summary>
        /// Right menu button events
        /// </summary>
        private void RightMenuButtonEvents(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            switch (btn.Name)
            {
                case "BtnRetreat":
                    if (innerEnemyNode.CheckIfGivenPathWithXmlInfoExists("Retreat"))
                        innerEnemyNode.RemoveXmlInfosByPath("Retreat");
                    else
                        innerEnemyNode.AddXmlInfoByPath("Retreat", "true");
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                    InitRetreatButton();
                    break;
                case "BtnCopyEnemy":
                    DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo.rootDataNode.subNodes.Add(innerEnemyNode.Copy());
                    initStack();
                    MainWindow.mainWindow.UpdateDebugInfo();
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                    break;
                case "BtnDelete":
                    if (DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.CheckIfGivenPathWithXmlInfoExists("Name",
                       attributeToCheck: new Dictionary<string, string>() { { "ID", innerEnemyNode.GetInnerTextByPath("NameID") } }))
                        DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.RemoveXmlInfosByPath("Name",
                        attributeToCheck: new Dictionary<string, string>() { { "ID", innerEnemyNode.GetInnerTextByPath("NameID") } });
                    DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo.rootDataNode.subNodes.Remove(innerEnemyNode);
                    initStack();
                    MainWindow.mainWindow.UpdateDebugInfo();
                    MainWindow.mainWindow.ChangeDebugLocation(MainWindow.DEBUG_LOCATION.STATIC_ENEMY_INFO);
                    break;
            }
        }
    }
}
