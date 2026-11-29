using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LORModingBase.DM
{
    class EditGameData_DropBookInfo
    {
        /// <summary>
        /// Editing data for Drop Book info
        /// </summary>
        public static XmlData StaticDropBookInfo
        {
            get { return EditGameData_BookInfos.StaticDropBook; }
            set { EditGameData_BookInfos.StaticDropBook = value; }
        }
        /// <summary>
        /// Editing data for Card Drop Table info
        /// </summary>
        public static XmlData StaticCardDropTableInfo
        {
            get { return EditGameData_CardInfos.StaticCardDropTable; }
            set { EditGameData_CardInfos.StaticCardDropTable = value; }
        }
        /// <summary>
        /// Editing data for Localized Drop Book name
        /// </summary>
        public static XmlData LocalizedDropBookName = null;


        /// <summary>
        /// Initial each XmlDatas
        /// </summary>
        public static void InitDatas()
        {
            LocalizedDropBookName = new XmlData(DM.GameInfos.localizeInfos["etc"]);

            MainWindow.EDITOR_SELECTION_MENU.Add(DM.Config.GetStaticPathToSave(StaticDropBookInfo, "", returnOnlyRelativePath: true));
            MainWindow.EDITOR_SELECTION_MENU.Add(DM.Config.GetStaticPathToSave(StaticCardDropTableInfo, "", returnOnlyRelativePath: true));
            MainWindow.EDITOR_SELECTION_MENU.Add(DM.Config.GetDropBookNameTextPathToSave("", returnOnlyRelativePath: true));
        }


        /// <summary>
        /// Make new drop book info base by basic node in game data
        /// </summary>
        /// <returns>Created new equip page</returns>
        public static XmlDataNode MakeNewDropBookInfoBase()
        {
            List<XmlDataNode> baseBookUseNode = DM.GameInfos.staticInfos["DropBook"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("BookUse",
                    attributeToCheck: new Dictionary<string, string>() { { "ID", "230002" } });
            if (baseBookUseNode.Count > 0)
            {
                XmlDataNode bookUseIdBase = baseBookUseNode[0].Copy();
                bookUseIdBase.attribute["ID"] = Tools.MathTools.GetRandomNumber(1000000, 9999999).ToString();
                bookUseIdBase.SetXmlInfoByPath("TextId", "0");
                bookUseIdBase.SetXmlInfoByPath("BookIcon", "");
                bookUseIdBase.SetXmlInfoByPath("Chapter", "1");
                bookUseIdBase.RemoveXmlInfosByPath("DropItem");
                return bookUseIdBase;
            }
            else
                return null;
        }

        /// <summary>
        /// Make new drop book info base by basic node in game data
        /// </summary>
        /// <returns>Created new equip page</returns>
        public static XmlDataNode MakeNewCardDropTableBase()
        {
            List<XmlDataNode> cardDropTableNodes = DM.GameInfos.staticInfos["CardDropTable"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("DropTable",
                    attributeToCheck: new Dictionary<string, string>() { { "ID", "200001" } });
            if (cardDropTableNodes.Count > 0)
            {
                XmlDataNode caedDropTableBase = cardDropTableNodes[0].Copy();
                caedDropTableBase.attribute["ID"] = Tools.MathTools.GetRandomNumber(1000000, 9999999).ToString();
                caedDropTableBase.RemoveXmlInfosByPath("Card");
                return caedDropTableBase;
            }
            else
                return null;
        }


        /// <summary>
        /// Make new book name base by basic node in game data
        /// </summary>
        /// <returns>Created new book book name</returns>
        public static XmlDataNode MakeNewDropBookNameBase(string dropBookIdToSet = "", string nameToSet = "")
        {
            List<XmlDataNode> foundXmlDataNodes = DM.GameInfos.localizeInfos["etc"].rootDataNode.GetXmlDataNodesByPathWithXmlInfo("text",
            attributeToCheck: new Dictionary<string, string>() { { "id", "dropbook_rat" } });

            if (foundXmlDataNodes.Count > 0)
            {
                XmlDataNode xmlDataNodeToAdd = foundXmlDataNodes[0].Copy();

                xmlDataNodeToAdd.attribute["id"] = dropBookIdToSet;
                xmlDataNodeToAdd.innerText = nameToSet;

                return xmlDataNodeToAdd;
            }
            else
                return null;
        }

        public static string GetLocalizedDropBookName(string dropBookId)
        {
            string name = LocalizedDropBookName.rootDataNode.GetInnerTextByAttributeWithPath("text", "id", dropBookId);
            if (string.IsNullOrEmpty(name))
                name = LocalizedDropBookName.rootDataNode.GetInnerTextByAttributeWithPath("Name", "ID", dropBookId);
            return name;
        }

        public static bool HasLocalizedDropBookName(string dropBookId)
        {
            return LocalizedDropBookName.rootDataNode.CheckIfGivenPathWithXmlInfoExists("text",
                    attributeToCheck: new Dictionary<string, string>() { { "id", dropBookId } })
                || LocalizedDropBookName.rootDataNode.CheckIfGivenPathWithXmlInfoExists("Name",
                    attributeToCheck: new Dictionary<string, string>() { { "ID", dropBookId } });
        }

        public static void SetLocalizedDropBookName(string dropBookId, string name)
        {
            bool isUpdated = false;
            LocalizedDropBookName.rootDataNode.ActionXmlDataNodesByAttributeWithPath("text", "id", dropBookId, (XmlDataNode nameNode) =>
            {
                nameNode.innerText = name;
                isUpdated = true;
            });
            LocalizedDropBookName.rootDataNode.ActionXmlDataNodesByAttributeWithPath("Name", "ID", dropBookId, (XmlDataNode nameNode) =>
            {
                nameNode.innerText = name;
                isUpdated = true;
            });

            if (isUpdated || string.IsNullOrEmpty(dropBookId))
                return;

            XmlDataNode newNameNode = MakeNewDropBookNameNode(dropBookId, name);
            if (newNameNode != null)
                LocalizedDropBookName.rootDataNode.subNodes.Add(newNameNode);
        }

        public static void RenameLocalizedDropBookNameID(string oldDropBookId, string newDropBookId)
        {
            LocalizedDropBookName.rootDataNode.ActionXmlDataNodesByAttributeWithPath("text", "id", oldDropBookId, (XmlDataNode nameNode) =>
            {
                nameNode.attribute["id"] = newDropBookId;
            });
            LocalizedDropBookName.rootDataNode.ActionXmlDataNodesByAttributeWithPath("Name", "ID", oldDropBookId, (XmlDataNode nameNode) =>
            {
                nameNode.attribute["ID"] = newDropBookId;
            });
        }

        public static void RemoveLocalizedDropBookName(string dropBookId)
        {
            LocalizedDropBookName.rootDataNode.RemoveXmlInfosByPath("text",
                attributeToCheck: new Dictionary<string, string>() { { "id", dropBookId } });
            LocalizedDropBookName.rootDataNode.RemoveXmlInfosByPath("Name",
                attributeToCheck: new Dictionary<string, string>() { { "ID", dropBookId } });
        }

        public static int GetLocalizedDropBookNameCount()
        {
            return LocalizedDropBookName.rootDataNode.GetXmlDataNodesByPath("text").Count
                + LocalizedDropBookName.rootDataNode.GetXmlDataNodesByPath("Name").Count;
        }

        private static XmlDataNode MakeNewDropBookNameNode(string dropBookIdToSet, string nameToSet)
        {
            bool useNameNode = LocalizedDropBookName.rootDataNode.name == "CharactersNameRoot"
                || LocalizedDropBookName.rootDataNode.GetXmlDataNodesByPath("Name").Count > 0;
            if (useNameNode)
                return new XmlDataNode("Name", nameToSet,
                    new Dictionary<string, string>() { { "ID", dropBookIdToSet } });

            return MakeNewDropBookNameBase(dropBookIdToSet, nameToSet);
        }
    }
}
