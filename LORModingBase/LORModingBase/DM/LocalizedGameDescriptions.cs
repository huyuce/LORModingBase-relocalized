using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LORModingBase.DM
{
    /// <summary>
    /// Get localized description
    /// </summary>
    class LocalizedGameDescriptions
    {
        private static List<XmlDataNode> GetNodesByAttribute(XmlData xmlData, string path, string attribute, string value)
        {
            if (xmlData == null || xmlData.rootDataNode == null)
                return new List<XmlDataNode>();
            return xmlData.rootDataNode.GetXmlDataNodesByPathWithXmlInfo(path,
                attributeToCheck: new Dictionary<string, string>() { { attribute, value } });
        }

        private static XmlDataNode GetFirstNodeByAttribute(XmlData gameData, XmlData editData, string path, string attribute, string value)
        {
            List<XmlDataNode> nodes = GetNodesByAttribute(gameData, path, attribute, value);
            if (nodes.Count <= 0)
                nodes = GetNodesByAttribute(editData, path, attribute, value);
            return nodes.Count > 0 ? nodes[0] : null;
        }

        private static string FirstText(params string[] textList)
        {
            foreach (string text in textList)
                if (!string.IsNullOrEmpty(text) && text != "-1")
                    return text;
            return "";
        }

        public static bool IsFallbackText(string text, params string[] prefixes)
        {
            if (string.IsNullOrEmpty(text)) return true;
            foreach (string prefix in prefixes)
                if (text.StartsWith(prefix)) return true;
            return false;
        }

        /// <summary>
        /// Get description of Stage
        /// </summary>
        /// <param name="stageID">Stage ID to get</param>
        /// <returns>Stage desciption</returns>
        public static string GetDescriptionForStage(string stageID)
        {
            if (string.IsNullOrEmpty(stageID)) return "";
            string LOC_STAGE_NAME = DM.GameInfos.localizeInfos["StageName"].rootDataNode.GetInnerTextByAttributeWithPath("Name", "ID", stageID);   
            if(string.IsNullOrEmpty(LOC_STAGE_NAME))
                LOC_STAGE_NAME = DM.EditGameData_StageInfo.LocalizedStageName.rootDataNode.GetInnerTextByAttributeWithPath("Name", "ID", stageID);
            if (string.IsNullOrEmpty(LOC_STAGE_NAME))
            {
                XmlDataNode stageNode = GetFirstNodeByAttribute(DM.GameInfos.staticInfos["StageInfo"], DM.EditGameData_StageInfo.StaticStageInfo,
                    "Stage", "id", stageID);
                if (stageNode != null)
                    LOC_STAGE_NAME = stageNode.GetInnerTextByPath("Name");
            }

            return string.IsNullOrEmpty(LOC_STAGE_NAME) ? $"STAGE ID :{stageID}" : LOC_STAGE_NAME;
        }

        /// <summary>
        /// Get description of Chpater
        /// </summary>
        /// <param name="chapterNum">Chapter num to get</param>
        /// <returns>Chapter description</returns>
        public static string GetDescriptionForChapter(string chapterNum)
        {
            if (string.IsNullOrEmpty(chapterNum)) return "";
            string LOC_CHAPTER_NAME = GetDescriptionForETC($"ui_maintitle_citystate_{chapterNum}");
            return (string.IsNullOrEmpty(LOC_CHAPTER_NAME) ? $"Chpater :{chapterNum}" : LOC_CHAPTER_NAME);
        }
    
        /// <summary>
        /// Get description of ETC name
        /// </summary>
        /// <param name="etcName">Name in etc</param>
        /// <returns>Description</returns>
        public static string GetDescriptionForETC(string etcName)
        {
            if (string.IsNullOrEmpty(etcName)) return "";
            string ETC_NAME = DM.GameInfos.localizeInfos["etc"].rootDataNode.GetInnerTextByAttributeWithPath("text", "id", etcName);
            if (string.IsNullOrEmpty(ETC_NAME))
                ETC_NAME = DM.EditGameData_DropBookInfo.GetLocalizedDropBookName(etcName);
            if (string.IsNullOrEmpty(ETC_NAME))
            {
                XmlDataNode dropBookNode = GetFirstNodeByAttribute(DM.GameInfos.staticInfos["DropBook"], DM.EditGameData_DropBookInfo.StaticDropBookInfo,
                    "BookUse", "ID", etcName);
                if (dropBookNode == null)
                    dropBookNode = GetFirstNodeByAttribute(DM.GameInfos.staticInfos["DropBook"], DM.EditGameData_DropBookInfo.StaticDropBookInfo,
                        "BookUse", "TextId", etcName);
                if (dropBookNode != null)
                    ETC_NAME = dropBookNode.GetInnerTextByPath("Name");
            }
            return string.IsNullOrEmpty(ETC_NAME) ? $"ETC NAME :{etcName}" : ETC_NAME;
        }
    
        /// <summary>
        /// Get description for Books.txt
        /// </summary>
        /// <param name="bookID">Books.txt ID</param>
        /// <returns>Books description</returns>
        public static string GetDescriptionForBooks(string bookID)
        {
            if (string.IsNullOrEmpty(bookID)) return "";

            int KEY_PAGE_ID = 0;
            int.TryParse(bookID, out KEY_PAGE_ID);
            if (KEY_PAGE_ID > 9000000 && KEY_PAGE_ID < 9999999)
                return GetDescriptionForCharacter(bookID);
            else
            {
                List<XmlDataNode> BooksNodes = DM.GameInfos.localizeInfos["Books"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("bookDescList/BookDesc",
                    attributeToCheck: new Dictionary<string, string>() { { "BookID", bookID } });
                if (BooksNodes.Count <= 0)
                    BooksNodes = DM.EditGameData_BookInfos.LocalizedBooks.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("bookDescList/BookDesc",
                    attributeToCheck: new Dictionary<string, string>() { { "BookID", bookID } });

                if (BooksNodes.Count > 0)
                {
                    string BOOK_NAME = BooksNodes[0].GetInnerTextByPath("BookName");
                    return string.IsNullOrEmpty(BOOK_NAME) ? $"Book ID :{bookID}" : BOOK_NAME;
                }
                XmlDataNode bookNode = null;
                if (bookID != "-1")
                    bookNode = GetFirstNodeByAttribute(DM.GameInfos.staticInfos["EquipPage"], DM.EditGameData_BookInfos.StaticEquipPage,
                        "Book", "TextId", bookID);
                if (bookNode == null)
                    bookNode = GetFirstNodeByAttribute(DM.GameInfos.staticInfos["EquipPage"], DM.EditGameData_BookInfos.StaticEquipPage,
                        "Book", "ID", bookID);
                if (bookNode != null)
                {
                    string BOOK_NAME = bookNode.GetInnerTextByPath("Name");
                    return string.IsNullOrEmpty(BOOK_NAME) ? $"Book ID :{bookID}" : BOOK_NAME;
                }
                else
                    return $"Book ID :{bookID}";
            }
        }
        
        /// <summary>
        /// Get description for character ID
        /// </summary>
        /// <param name="characterID">Character ID to use</param>
        /// <returns>Character name description</returns>
        public static string GetDescriptionForCharacter(string characterID)
        {
            if (string.IsNullOrEmpty(characterID)) return "";
            string characterName = DM.GameInfos.localizeInfos["CharactersName"].rootDataNode.GetInnerTextByAttributeWithPath("Name", "ID", characterID);
            if (string.IsNullOrEmpty(characterName))
                characterName = DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.GetInnerTextByAttributeWithPath("Name", "ID", characterID);
            if (string.IsNullOrEmpty(characterName))
            {
                XmlDataNode enemyNode = GetFirstNodeByAttribute(DM.GameInfos.staticInfos["EnemyUnitInfo"], DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo,
                    "Enemy", "ID", characterID);
                if (enemyNode != null)
                {
                    characterName = FirstText(enemyNode.GetInnerTextByPath("Name"));
                    string bookID = enemyNode.GetInnerTextByPath("BookId");
                    if (string.IsNullOrEmpty(characterName) && !string.IsNullOrEmpty(bookID) && bookID != characterID)
                        characterName = GetDescriptionForBooks(bookID);
                }
            }
            return string.IsNullOrEmpty(characterName) ? $"ChID :{characterID}" : characterName;
        }
    
        /// <summary>
        /// Get description for passive ID
        /// </summary>
        /// <param name="passiveID">Passive ID to use</param>
        /// <returns>Passive des</returns>
        public static string GetDescriptionForPassive(string passiveID, bool nameOnly = false)
        {
            if (string.IsNullOrEmpty(passiveID)) return "";
            List<XmlDataNode> PassiveNodes = DM.GameInfos.localizeInfos["PassiveDesc"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("PassiveDesc",
                attributeToCheck: new Dictionary<string, string>() { { "ID", passiveID } });
            if (PassiveNodes.Count <= 0)
                PassiveNodes = DM.EditGameData_PassiveInfo.LocalizedPassiveDesc.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("PassiveDesc",
                    attributeToCheck: new Dictionary<string, string>() { { "ID", passiveID } });

            if (PassiveNodes.Count > 0)
            {
                string PASSIVE_NAME = PassiveNodes[0].GetInnerTextByPath("Name");
                string PASSIVE_DESC = PassiveNodes[0].GetInnerTextByPath("Desc");
                if (string.IsNullOrEmpty(PASSIVE_NAME)) return $"Passive ID :{passiveID}";
                if (nameOnly)
                    return PASSIVE_NAME;
                else
                    return $"{PASSIVE_NAME} / {PASSIVE_DESC}";
            }

            XmlDataNode passiveNode = GetFirstNodeByAttribute(DM.GameInfos.staticInfos["PassiveList"], DM.EditGameData_PassiveInfo.StaticPassiveList,
                "Passive", "ID", passiveID);
            if (passiveNode != null)
            {
                string PASSIVE_NAME = passiveNode.GetInnerTextByPath("Name");
                string PASSIVE_DESC = passiveNode.GetInnerTextByPath("Desc");
                if (!string.IsNullOrEmpty(PASSIVE_NAME))
                    return nameOnly ? PASSIVE_NAME : $"{PASSIVE_NAME} / {PASSIVE_DESC}";
            }
            return $"Passive ID :{passiveID}";
        }
    
        /// <summary>
        /// Get description for Card ID
        /// </summary>
        /// <param name="cardID">Card id to use</param>
        /// <returns>Card description</returns>
        public static string GetDecriptionForCard(string cardID)
        {
            if (string.IsNullOrEmpty(cardID)) return "";
            List<XmlDataNode> cardNodes = DM.GameInfos.localizeInfos["BattlesCards"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("cardDescList/BattleCardDesc",
                attributeToCheck: new Dictionary<string, string>() { { "ID", cardID } });
            if (cardNodes.Count <= 0)
                cardNodes = DM.EditGameData_CardInfos.LocalizedBattleCards.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("cardDescList/BattleCardDesc",
                        attributeToCheck: new Dictionary<string, string>() { { "ID", cardID } });

            if (cardNodes.Count > 0)
            {
                string CARD_NAME = cardNodes[0].GetInnerTextByPath("LocalizedName");
                if (string.IsNullOrEmpty(CARD_NAME)) return $"Card ID :{cardID}";
                else return CARD_NAME;
            }

            XmlDataNode cardNode = GetFirstNodeByAttribute(DM.GameInfos.staticInfos["Card"], DM.EditGameData_CardInfos.StaticCard,
                "Card", "ID", cardID);
            if (cardNode != null)
            {
                string CARD_NAME = cardNode.GetInnerTextByPath("Name");
                if (!string.IsNullOrEmpty(CARD_NAME)) return CARD_NAME;
            }
            return $"Card ID :{cardID}";
        }
    
        /// <summary>
        /// Get description for Passive name
        /// </summary>
        /// <param name="passiveName">Passive name to use</param>
        /// <returns>Card passive description</returns>
        public static string GetDescriptionForCardPassive(string passiveName)
        {
            if (string.IsNullOrEmpty(passiveName)) return "";
            List<XmlDataNode> cardPassiveNodes = DM.GameInfos.localizeInfos["BattleCardAbilities"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BattleCardAbility",
                attributeToCheck: new Dictionary<string, string>() { { "ID", passiveName } });
            if(cardPassiveNodes.Count <= 0)
                cardPassiveNodes = DM.EditGameData_CardAbilityInfo.LocalizedCardAbility.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BattleCardAbility",
                    attributeToCheck: new Dictionary<string, string>() { { "ID", passiveName } });

            if (cardPassiveNodes.Count > 0)
            {
                string PASSIVE_DESC = cardPassiveNodes[0].GetInnerTextByPath("Desc");
                if (string.IsNullOrEmpty(PASSIVE_DESC)) return $"Passive Name :{passiveName}";
                else return PASSIVE_DESC;
            }
            else
                return $"Passive Name :{passiveName}";
        }
    
        /// <summary>
        /// Get description for resistName
        /// </summary>
        /// <param name="resistName">Resist name to use</param>
        /// <returns>Localized resist name</returns>
        public static string GetDescriptionForResist(string resistName)
        {
            return GetDescriptionForETC($"ui_resistance_{resistName.ToLower()}");
        }
    
        /// <summary>
        /// Get description for enemyID
        /// </summary>
        /// <param name="enemyID">Enemy ID</param>
        /// <returns></returns>
        public static string GetDescriptionForEnemy(string enemyID)
        {
            if (string.IsNullOrEmpty(enemyID)) return "";
            List<XmlDataNode> foundEnemyNodes = DM.GameInfos.staticInfos["EnemyUnitInfo"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Enemy",
             attributeToCheck: new Dictionary<string, string>() { { "ID", enemyID } });
            if(foundEnemyNodes.Count <= 0)
                foundEnemyNodes = DM.EditGameData_EnemyInfo.StaticEnemyUnitInfo.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Enemy",
                    attributeToCheck: new Dictionary<string, string>() { { "ID", enemyID } });

            if (foundEnemyNodes.Count > 0)
            {
                string NAME_ID = foundEnemyNodes[0].GetInnerTextByPath("NameID");
                List<XmlDataNode> charNameNodes = DM.GameInfos.localizeInfos["CharactersName"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Name",
                    attributeToCheck: new Dictionary<string, string>() { { "ID", NAME_ID } });
                if(charNameNodes.Count <= 0)
                    charNameNodes = DM.EditGameData_EnemyInfo.LocalizedCharactersName.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Name",
                        attributeToCheck: new Dictionary<string, string>() { { "ID", NAME_ID } });

                if (charNameNodes.Count > 0)
                    return charNameNodes[0].innerText;
                string enemyName = foundEnemyNodes[0].GetInnerTextByPath("Name");
                if (!string.IsNullOrEmpty(enemyName) && enemyName != "-1")
                    return enemyName;
                string bookID = foundEnemyNodes[0].GetInnerTextByPath("BookId");
                string bookName = bookID == enemyID ? "" : GetDescriptionForBooks(bookID);
                if (!IsFallbackText(bookName, "Book ID :", "ChID :"))
                    return bookName;
                else
                    return $"Enemy ID :{enemyID}";
            }
            else
                return $"Enemy ID :{enemyID}";
        }
    
        /// <summary>
        /// Get description for formation
        /// </summary>
        /// <param name="formationID"></param>
        /// <returns></returns>
        public static string GetDescriptionForFormation(string formationID)
        {
            List<XmlDataNode> formationNodes = DM.GameInfos.staticInfos["FormationInfo"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Formation",
                                                    attributeToCheck: new Dictionary<string, string>() { { "ID", formationID } });
            if (formationNodes.Count > 0)
            {
                XmlDataNode FORMATION_NODE = formationNodes[0];
                string NUM_OF_PEOPLE_WORD = DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.GLOBAL_WINDOW, $"NUM_OF_PEOPLE");

                List<XmlDataNode> positionNodes = FORMATION_NODE.GetXmlDataNodesByPath("Position");
                string postionDes = "";
                foreach(XmlDataNode positionNode in positionNodes)
                {
                    positionNode.ActionXmlDataNodesByPath("Vector", (XmlDataNode vector) => {
                        postionDes += $"x({vector.GetAttributesSafe("x")}) y({vector.GetAttributesSafe("y")}),";
                    });
                }
                postionDes = postionDes.Trim(',');
                return $"{NUM_OF_PEOPLE_WORD}:{positionNodes.Count} - {postionDes}:{formationID}";
            }
            else
                return $"Formation ID :{formationID}";
        }
    
        /// <summary>
        /// Get description for Map Info Name
        /// </summary>
        /// <param name="mapInfoName"></param>
        /// <returns></returns>
        public static string GetDescriptionForMapInfo(string mapInfoName)
        {
            List<XmlDataNode> stageNodes = DM.GameInfos.staticInfos["StageInfo"].rootDataNode.GetXmlDataNodesByPath("Stage");
            stageNodes.AddRange(DM.EditGameData_StageInfo.StaticStageInfo.rootDataNode.GetXmlDataNodesByPath("Stage"));
            if (stageNodes.Count > 0)
            {
                foreach (XmlDataNode staegNode in stageNodes)
                {
                    if(staegNode.CheckIfGivenPathWithXmlInfoExists("MapInfo", mapInfoName))
                        return $"{GetDescriptionForStage(staegNode.GetAttributesSafe("id"))} :{mapInfoName}";
                }
                return $"Map Info Name :{mapInfoName}";
            }
            else
                return $"Map Info Name :{mapInfoName}";
        }
    
        /// <summary>
        /// Get description for Deck ID
        /// </summary>
        /// <param name="deckID"></param>
        /// <returns></returns>
        public static string GetDecriptionForDeck(string deckID)
        {
            List<XmlDataNode> deckNodes = DM.GameInfos.staticInfos["Deck"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Deck",
                attributeToCheck:new Dictionary<string, string>() { { "ID", deckID } });
            if (deckNodes.Count <= 0)
                deckNodes = DM.EditGameData_DeckInfo.StaticDeckInfo.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Deck",
                            attributeToCheck: new Dictionary<string, string>() { { "ID", deckID } });

            if (deckNodes.Count > 0)
            {
                string deckDetailDes = "";
                foreach (XmlDataNode cardNode in deckNodes[0].GetXmlDataNodesByPathWithXmlInfo("Card"))
                {
                    deckDetailDes += $"{GetDecriptionForCard(cardNode.innerText)},";
                }
                deckDetailDes.Trim(',');

                if (!string.IsNullOrEmpty(deckDetailDes))
                    return $"{deckDetailDes} :{deckID}";
                else
                    return $"Deck ID :{deckID}";
            }
            else
                return $"Deck ID :{deckID}";
        }

        /// <summary>
        /// Get description for buff
        /// </summary>
        /// <param name="passiveName">buff name to use</param>
        /// <returns>Buff description</returns>
        public static string GetDescriptionForBuff(string buffID)
        {
            if (string.IsNullOrEmpty(buffID)) return "";
            List<XmlDataNode> buffNodes = DM.GameInfos.localizeInfos["EffectTexts"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("effectTextList/BattleEffectText",
                attributeToCheck: new Dictionary<string, string>() { { "ID", buffID } });
            if (buffNodes.Count <= 0)
                buffNodes = DM.EditGameData_Buff.LocalizedBuff.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("effectTextList/BattleEffectText",
                    attributeToCheck: new Dictionary<string, string>() { { "ID", buffID } });

            if (buffNodes.Count > 0)
            {
                string BUFF_NAME = buffNodes[0].GetInnerTextByPath("Name");
                if (string.IsNullOrEmpty(BUFF_NAME)) return $"Buff ID :{buffID}";
                else return BUFF_NAME;
            }
            else
                return $"Buff ID :{buffID}";
        }
    }

    /// <summary>
    /// Fully constructed localized description
    /// </summary>
    class FullyLoclalizedGameDescriptions
    {
        /// <summary>
        /// Get full description of stage
        /// </summary>
        /// <param name="stageID">Stage ID to use</param>
        /// <returns>Full description for stage</returns>
        public static string GetFullDescriptionForStage(string stageID)
        {
            List<XmlDataNode> foundDataNodes = DM.GameInfos.staticInfos["StageInfo"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Stage", 
                attributeToCheck:new Dictionary<string, string>() { {"id", stageID } });
            if(foundDataNodes.Count <= 0)
                foundDataNodes = DM.EditGameData_StageInfo.StaticStageInfo.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Stage",
                        attributeToCheck: new Dictionary<string, string>() { { "id", stageID } });

            if (foundDataNodes.Count > 0)
            {
                XmlDataNode STAGE_NODE = foundDataNodes[0];
                string STAGE_ID = STAGE_NODE.GetAttributesSafe("id");
                string CHPATER_NUM = STAGE_NODE.GetInnerTextByPath("Chapter");

                string STAGE_DES = LocalizedGameDescriptions.GetDescriptionForStage(STAGE_ID);
                string CHAPTER_DES = LocalizedGameDescriptions.GetDescriptionForChapter(CHPATER_NUM);
                return $"{CHAPTER_DES} / {STAGE_DES}:{STAGE_ID}";
            }
            else
                return $"Stage ID :{stageID}";
        }

        /// <summary>
        /// Get full description of story type
        /// </summary>
        /// <param name="stageID">Story type name to use</param>
        /// <returns>Full description for story type</returns>
        public static string GetFullDescriptionForStoryType(string storyTypeName)
        {
            List<XmlDataNode> foundBookNodes = DM.GameInfos.staticInfos["EquipPage"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Book");
            foundBookNodes.AddRange(DM.EditGameData_BookInfos.StaticEquipPage.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Book"));
            if (foundBookNodes.Count > 0)
            {
                foreach(XmlDataNode bookNode in foundBookNodes)
                {
                    if (bookNode.GetXmlDataNodesByPathWithXmlInfo("BookIcon", storyTypeName).Count > 0)
                        return GetFullDescriptionForStage(bookNode.GetInnerTextByPath("Episode"));
                }
                return $"Story Type Name :{storyTypeName}";
            }
            else
                return $"Story Type Name :{storyTypeName}";
        }

        /// <summary>
        /// Get full description of Key Book
        /// </summary>
        /// <param name="bookID"></param>
        /// <returns></returns>
        public static string GetFullDescriptionForKeyBook(string bookID)
        {
            List<XmlDataNode> foundDataNodes = DM.GameInfos.staticInfos["EquipPage"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Book",
                attributeToCheck: new Dictionary<string, string>() { { "ID", bookID } });
            if (foundDataNodes.Count <= 0)
                foundDataNodes = DM.EditGameData_BookInfos.StaticEquipPage.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Book",
                attributeToCheck: new Dictionary<string, string>() { { "ID", bookID } });

            if (foundDataNodes.Count > 0)
            {
                XmlDataNode STAGE_NODE = foundDataNodes[0];
                string TEXT_ID = STAGE_NODE.GetInnerTextByPath("TextId");
                string CHPATER_NUM = STAGE_NODE.GetInnerTextByPath("Chapter");

                string BOOK_DES = "";

                int KEY_PAGE_ID = Convert.ToInt32(bookID);
                if (KEY_PAGE_ID > 9000000 && KEY_PAGE_ID < 9999999)
                    BOOK_DES = LocalizedGameDescriptions.GetDescriptionForBooks(bookID);
                else if (!string.IsNullOrEmpty(TEXT_ID) && TEXT_ID != "-1")
                    BOOK_DES = LocalizedGameDescriptions.GetDescriptionForBooks(TEXT_ID);
                else
                    BOOK_DES = STAGE_NODE.GetInnerTextByPath("Name");

                if (LocalizedGameDescriptions.IsFallbackText(BOOK_DES, "Book ID :", "ChID :"))
                    BOOK_DES = STAGE_NODE.GetInnerTextByPath("Name");

                string CHAPTER_DES = LocalizedGameDescriptions.GetDescriptionForChapter(CHPATER_NUM);
                string DIV_INFO_DES = GetDivideInfo.GetDividedKeyPageInfo(bookID);

                return $"{DIV_INFO_DES} {CHAPTER_DES} / {BOOK_DES}:{bookID}";
            }
            else
                return $"Book ID :{bookID}";
        }

        /// <summary>
        /// Get full description of Books
        /// </summary>
        /// <param name="bookID">Book ID to use</param>
        /// <returns>Full description of book</returns>
        public static string GetFullDescriptionForBooks(string bookID)
        {
            List<XmlDataNode> foundDataNodes = DM.GameInfos.staticInfos["StageInfo"].rootDataNode.GetXmlDataNodesByPath("Stage");
            foundDataNodes.AddRange(DM.EditGameData_StageInfo.StaticStageInfo.rootDataNode.GetXmlDataNodesByPath("Stage"));
            if (foundDataNodes.Count > 0)
            {
                foreach(XmlDataNode foundDataNode in foundDataNodes)
                {
                    if(foundDataNode.CheckIfGivenPathWithXmlInfoExists("Invitation/Book", bookID))
                    {
                        string CHPATER_NUM = foundDataNode.GetInnerTextByPath("Chapter");

                        string CHAPTER_DES = LocalizedGameDescriptions.GetDescriptionForChapter(CHPATER_NUM);
                        string BOOK_DES = LocalizedGameDescriptions.GetDescriptionForBooks(bookID);
                        return $"{CHAPTER_DES} / {BOOK_DES}:{bookID}";
                    }
                }
                return $"Book ID :{bookID}";

            }
            else
                return $"Book ID :{bookID}";
        }

        /// <summary>
        /// Get full description for DropBook
        /// </summary>
        /// <param name="dropBookID">Drop book ID to use</param>
        /// <returns>Dropbook description</returns>
        public static string GetFullDescriptionForDropBook(string dropBookID)
        {
            List<XmlDataNode> foundDataNodes = DM.GameInfos.staticInfos["DropBook"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BookUse",
                attributeToCheck: new Dictionary<string, string>() { { "ID", dropBookID } });
            if (foundDataNodes.Count <= 0)
                foundDataNodes = DM.EditGameData_DropBookInfo.StaticDropBookInfo.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BookUse",
                    attributeToCheck: new Dictionary<string, string>() { { "ID", dropBookID } });

            if (foundDataNodes.Count > 0)
            {
                XmlDataNode DROP_BOOK_NODE = foundDataNodes[0];
                string DROP_BOOK_DES = "";
                string TEXT_ID = DROP_BOOK_NODE.GetInnerTextByPath("TextId");
                if (!string.IsNullOrEmpty(TEXT_ID) && TEXT_ID != "-1")
                    DROP_BOOK_DES = LocalizedGameDescriptions.GetDescriptionForETC(TEXT_ID);
                if (string.IsNullOrEmpty(DROP_BOOK_DES) || DROP_BOOK_DES.StartsWith("ETC NAME :"))
                    DROP_BOOK_DES = DROP_BOOK_NODE.GetInnerTextByPath("Name");
                string CHAPTER_DES = LocalizedGameDescriptions.GetDescriptionForChapter(DROP_BOOK_NODE.GetInnerTextByPath("Chapter"));

                return $"{CHAPTER_DES} / {DROP_BOOK_DES}:{dropBookID}";
            }
            else
                return $"Drop Book ID :{dropBookID}";
        }
    
        /// <summary>
        /// Get full description for Card
        /// </summary>
        /// <param name="cardID">Card id to use</param>
        /// <returns>Card full desscription</returns>
        public static string GetFullDescriptionForCard(string cardID)
        {
            List<XmlDataNode> foundDataNodes = DM.GameInfos.staticInfos["Card"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Card",
                attributeToCheck: new Dictionary<string, string>() { { "ID", cardID } });
            if (foundDataNodes.Count <= 0)
                foundDataNodes = DM.EditGameData_CardInfos.StaticCard.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("Card",
                        attributeToCheck: new Dictionary<string, string>() { { "ID", cardID } });

            if (foundDataNodes.Count > 0)
            {
                XmlDataNode CARD_NODE = foundDataNodes[0];
                string CARD_NAME_DES = LocalizedGameDescriptions.GetDecriptionForCard(CARD_NODE.GetAttributesSafe("ID"));
                string CHAPTER_DES = LocalizedGameDescriptions.GetDescriptionForChapter(CARD_NODE.GetInnerTextByPath("Chapter"));
                string DIV_INFO_DES = GetDivideInfo.GetDividedCardInfo(cardID);

                return $"{DIV_INFO_DES} {CHAPTER_DES} / {CARD_NAME_DES}:{cardID}";
            }
            else
                return $"Card ID :{cardID}";
        }
    
        /// <summary>
        /// Get full description for DropTable
        /// </summary>
        /// <param name="dropTableID">Drop table ID to use</param>
        /// <returns>DropTable full description</returns>
        public static string GetFullDescriptionForDropTable(string dropTableID)
        {
            List<XmlDataNode> foundDataNodes = DM.GameInfos.staticInfos["DropBook"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BookUse",
             attributeToCheck: new Dictionary<string, string>() { { "ID", dropTableID } });
            if (foundDataNodes.Count <= 0)
                foundDataNodes = DM.EditGameData_DropBookInfo.StaticDropBookInfo.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BookUse",
                 attributeToCheck: new Dictionary<string, string>() { { "ID", dropTableID } });
            if (foundDataNodes.Count > 0)
            {
                XmlDataNode CARD_NODE = foundDataNodes[0];
                string DROP_BOOK_DES = "";
                string TEXT_ID = CARD_NODE.GetInnerTextByPath("TextId");
                if (!string.IsNullOrEmpty(TEXT_ID) && TEXT_ID != "-1")
                    DROP_BOOK_DES = LocalizedGameDescriptions.GetDescriptionForETC(TEXT_ID);
                if (string.IsNullOrEmpty(DROP_BOOK_DES) || DROP_BOOK_DES.StartsWith("ETC NAME :"))
                    DROP_BOOK_DES = CARD_NODE.GetInnerTextByPath("Name");
                string CHAPTER_DES = LocalizedGameDescriptions.GetDescriptionForChapter(CARD_NODE.GetInnerTextByPath("Chapter"));

                return $"{CHAPTER_DES} / {DROP_BOOK_DES}:{dropTableID}";
            }
            else
                return $"Drop Table ID :{dropTableID}";
        }

        /// <summary>
        /// Get full description for Buff
        /// </summary>
        /// <param name="cardID">Buff id to use</param>
        /// <returns>Buff full desscription</returns>
        public static string GetFullDescriptionForBuff(string buffID)
        {
            List<XmlDataNode> foundDataNodes = DM.GameInfos.localizeInfos["EffectTexts"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("effectTextList/BattleEffectText",
                attributeToCheck: new Dictionary<string, string>() { { "ID", buffID } });
            if (foundDataNodes.Count <= 0)
                foundDataNodes = DM.EditGameData_Buff.LocalizedBuff.rootDataNode.GetXmlDataNodesByPathWithXmlInfo("effectTextList/BattleEffectText",
                        attributeToCheck: new Dictionary<string, string>() { { "ID", buffID } });

            if (foundDataNodes.Count > 0)
            {
                XmlDataNode BUFF_NODE = foundDataNodes[0];
                string BUFF_NAME_DES = BUFF_NODE.GetInnerTextByPath("Name");
                string BUFF_DESC = BUFF_NODE.GetInnerTextByPath("Desc");

                return $"{BUFF_NAME_DES} / {BUFF_DESC}:{buffID}";
            }
            else
                return $"Buff ID :{buffID}";
        }
    }

    /// <summary>
    /// Get localized filter list
    /// </summary>
    class GetLocalizedFilterList
    {
        /// <summary>
        /// Get localized chpater lists
        /// </summary>
        /// <returns></returns>
        public static List<string> GetLocalizedChapters(int maxChapterNum=7)
        {
            List<string> chapters = new List<string>();
            for(int chpaterNum=1; chpaterNum<=maxChapterNum; chpaterNum++)
                chapters.Add(LocalizedGameDescriptions.GetDescriptionForChapter(chpaterNum.ToString()));
            return chapters;
        }

        /// <summary>
        /// Get localized passives
        /// </summary>
        /// <returns></returns>
        public static List<string> GetLocalizedPassives()
        {
            List<string> passives = new List<string>();
            List<string> ETC_PASSIVE_NAMES = new List<string>() {
                "ui_ability_speeddice",
                "ui_filter_dice",
                "ui_dice_slash",
                "ui_dice_penetrate",
                "ui_dice_hit",
                "ui_dice_guard",
                "ui_dice_evasion",
                "ui_buf_burn",
                "ui_buf_paralysis",
                "ui_buf_bleeding",
                "ui_buf_vulnerable",
                "ui_buf_weak",
                "ui_buf_disarm",
                "ui_buf_binding",
                "ui_buf_protection",
                "ui_buf_strength",
                "ui_buf_endurance",
                "ui_buf_quickness",
                "ui_ability_energy"
            };
            ETC_PASSIVE_NAMES.ForEach((string ETC_PASSIVE_NAME) =>
            {
                passives.Add(LocalizedGameDescriptions.GetDescriptionForETC(ETC_PASSIVE_NAME));
            });
            return passives;
        }
    
        /// <summary>
        /// Get localized '[On Use]' string
        /// </summary>
        /// <returns></returns>
        public static string GetOnUseString()
        {
            List<XmlDataNode> onUsePassive = DM.GameInfos.localizeInfos["BattleCardAbilities"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BattleCardAbility",
             attributeToCheck: new Dictionary<string, string>() { { "ID", "recoverHp1" } });
            if (onUsePassive.Count > 0)
                return onUsePassive[0].GetInnerTextByPath("Desc").Split('[')[1].Split(']')[0];
            else
                return "";
        }
    
        /// <summary>
        /// Get filtered string for all UI
        /// </summary>
        /// <param name="nameToUse"></param>
        /// <returns></returns>
        public static string ViewNameFilter(string nameToUse)
        {
            if (nameToUse.Length < 20)
                return nameToUse.PadRight(20 - nameToUse.Length);
            else
                return nameToUse.Substring(0, 20);
        }
    }
}
