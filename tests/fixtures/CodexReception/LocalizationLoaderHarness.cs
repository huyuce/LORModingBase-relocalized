using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml.Serialization;
using LOR_XML;
using Mod;
using Workshop;

public static class LocalizationLoaderHarness
{
    private const string Package = "codex.lormodingbase.reception.20261128";
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static List<ModContent> _contents;
    private static Assembly _baseMod;

    private static T Read<T>(string path)
    {
        using (var reader = new StreamReader(path)) return (T)new XmlSerializer(typeof(T)).Deserialize(reader);
    }

    public static void Initialize(string root, string baseModDll)
    {
        // This process has no Unity player; disable only its logger's native output sink.
        UnityEngine.Debug.unityLogger.logEnabled = false;
        _baseMod = Assembly.LoadFrom(baseModDll);
        Singleton<BattleCardDescXmlList>.Instance.Init(new Dictionary<LorId, BattleCardDesc>());
        Singleton<PassiveDescXmlList>.Instance.Init(new PassiveDescRoot { descList = new List<PassiveDesc>() });
        var books = Read<BookXmlRoot>(Path.Combine(root, "Data", "EquipPage_Enemy.xml")).bookXmlList;
        books.AddRange(Read<BookXmlRoot>(Path.Combine(root, "Data", "EquipPage_Librarian.xml")).bookXmlList);
        foreach (var book in books) book.workshopID = Package;
        Singleton<BookXmlList>.Instance.Init(books);
        var cards = Read<LOR_DiceSystem.DiceCardXmlRoot>(Path.Combine(root, "Data", "CardInfo.xml")).cardXmlList;
        foreach (var card in cards) card.workshopID = Package;
        ItemXmlDataList.instance.InitCardInfo(cards);
        var stage = Read<StageXmlRoot>(Path.Combine(root, "Data", "StageInfo.xml")).list;
        foreach (var item in stage) { item.workshopID = Package; item.InitializeIds(Package); }
        Singleton<StageClassInfoList>.Instance.Init(new List<StageClassInfo>());
        Singleton<StageClassInfoList>.Instance.AddStageByMod(Package, stage);
        var invitation = Read<NormalInvitation>(Path.Combine(root, "StageModInfo.xml"));
        var info = new ModContentInfo(ModSourceType.Local, invitation, new DirectoryInfo(root));
        var content = new ModContent();
        typeof(ModContent).GetField("_modInfo", All).SetValue(content, info);
        typeof(ModContent).GetField("_dirInfo", All).SetValue(content, new DirectoryInfo(root));
        typeof(ModContent).GetField("_itemUniqueId", All).SetValue(content, Package);
        _contents = new List<ModContent> { content };
        typeof(ModContentManager).GetField("_allMods", All).SetValue(Singleton<ModContentManager>.Instance, new List<ModContentInfo> { info });
        Singleton<BookDescXmlList>.Instance.AddBookTextByMod(Package, Read<BookDescRoot>(Path.Combine(root, "Data", "BookStory.xml")).bookDescList);
        Singleton<BookDescXmlList>.Instance.AddBookTextByMod("other.mod", new List<BookDesc> { new BookDesc { bookID = 930202, bookName = "Other mod unchanged" } });
        var runtime = Assembly.LoadFrom(Path.Combine(root, "Assemblies", "CodexReceptionProbe.dll"));
        var support = (ModInitializer)Activator.CreateInstance(runtime.GetType("CodexReceptionProbe.LocalizationSupportInitializer", true));
        support.OnInitializeMod();
    }

    private static string PrefixName(string method, object model)
    {
        object[] arguments = { model, "" };
        bool useOriginal = (bool)_baseMod.GetType("BaseMod.Harmony_Patch").GetMethod(method, All).Invoke(null, arguments);
        if (useOriginal) throw new InvalidOperationException("Localization did not resolve: " + method);
        return (string)arguments[1];
    }

    public static Dictionary<string, string> Load(string language)
    {
        typeof(TextDataModel).GetField("_currentLanguage", All).SetValue(null, language);
        typeof(TextDataModel).GetField("_isLoaded", All).SetValue(null, true);
        TextDataModel.textDic.Clear();
        Type loader = _baseMod.GetType("BaseMod.LocalizedTextLoader_New");
        object configuration = _baseMod.GetType("GTMDProjectMoon.BasemodConfig").GetMethod("FindBasemodConfig", All).Invoke(null, new object[] { Package });
        if ((bool)configuration.GetType().GetField("IgnoreLocalize", All).GetValue(configuration))
            throw new InvalidOperationException("BaseMod ignored localization for this package.");
        string fallback = (string)configuration.GetType().GetField("DefaultLocale", All).GetValue(configuration);
        object bookTracker = null;
        // Execute the unmodified path selector and file readers used by LoadModFiles.
        // The outer wrapper contains Unity Application.dataPath calls and needs a running player.
        foreach (string[] entry in new[] {
            new[] {"etc", "LoadLocalizeFile_MOD_Checking"},
            new[] {"BattlesCards", "LoadBattleCardDescriptions_MOD_Checking"},
            new[] {"PassiveDesc", "LoadPassiveDesc_MOD_Checking"},
            new[] {"CharactersName", "LoadCharactersName_MOD_Checking"},
            new[] {"StageName", "LoadStageName_MOD_Checking"},
            new[] {"Books", "LoadBookDescriptions_MOD_Checking"}})
        {
            string root = ((DirectoryInfo)typeof(ModContent).GetField("_dirInfo", All).GetValue(_contents[0])).FullName;
            string directory = (string)loader.GetMethod("GetModdingPath", All).Invoke(null, new object[] { new DirectoryInfo(root), entry[0], fallback });
            if (!Directory.Exists(directory)) throw new DirectoryNotFoundException(directory);
            MethodInfo reader = loader.GetMethod(entry[1], All);
            var arguments = new List<object> { new DirectoryInfo(directory) };
            if (reader.GetParameters().Length > 1)
                arguments.Add(entry[0] == "etc" ? (object)TextDataModel.textDic : Package);
            if (entry[0] == "Books")
            {
                bookTracker = Activator.CreateInstance(reader.GetParameters()[2].ParameterType, new object[] { new Comparison<string>(string.Compare) });
                arguments.Add(bookTracker);
            }
            reader.Invoke(null, arguments.ToArray());
        }
        loader.GetMethod("AddBookDescriptions_MOD", All).Invoke(null, new[] { bookTracker });
        _baseMod.GetType("BaseMod.Tools").GetMethod("CallOnLoadLocalize", All).Invoke(null, new object[] { language });
        var result = new Dictionary<string, string>();
        for (int i = 0; i < 3; i++)
        {
            var card = new LorId(Package, 930101 + i);
            var passive = new LorId(Package, 930601 + i);
            result["card." + (930101 + i)] = PrefixName("DiceCardXmlInfo_get_Name_Pre", ItemXmlDataList.instance.GetCardItem(card, false));
            result["passive." + (930601 + i)] = Singleton<PassiveDescXmlList>.Instance.GetName(passive);
            result["description." + (930601 + i)] = Singleton<PassiveDescXmlList>.Instance.GetDesc(passive);
        }
        result["core"] = PrefixName("BookXmlInfo_get_Name_Pre", Singleton<BookXmlList>.Instance.GetData(new LorId(Package, 930202), true));
        result["guestCore"] = PrefixName("BookXmlInfo_get_Name_Pre", Singleton<BookXmlList>.Instance.GetData(new LorId(Package, 930201), true));
        result["stage"] = PrefixName("StageNameXmlList_GetName_Pre", Singleton<StageClassInfoList>.Instance.GetData(new LorId(Package, 930401)));
        result["guest"] = PrefixName("CharactersNameXmlList_GetName_Pre", new LorId(Package, 930301));
        var drop = new DropBookXmlInfo { _id = 930501, workshopID = Package, _targetText = "codex.reception.book.930501" };
        result["dropBook"] = PrefixName("DropBookXmlInfo_get_Name_Pre", drop);
        result["language"] = TextDataModel.CurrentLanguage;
        result["other.mod"] = Singleton<BookDescXmlList>.Instance.GetBookName(new LorId("other.mod", 930202));
        return result;
    }
}
