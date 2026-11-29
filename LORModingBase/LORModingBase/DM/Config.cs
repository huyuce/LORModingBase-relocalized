using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Xml.Linq;

namespace LORModingBase.DM
{
    class Config
    {
        public static DS.Config config = new DS.Config();
        public static DS.GAME_RESOURCE_PATHS GAME_RESOURCE_PATHS = new DS.GAME_RESOURCE_PATHS();
        public static string CurrentWorkingDirectory = "";
        public static bool IsLoadingWorkspace;
        public static bool WorkspaceLoaded;
        public static string WorkshopModDirectory = "";

        public static string DetectWorkshopModDirectory(string gamePath)
        {
            if (string.IsNullOrEmpty(gamePath)) return "";
            var candidates = new List<string>();
            for (var directory = new DirectoryInfo(Path.GetFullPath(gamePath)); directory != null; directory = directory.Parent)
                if (directory.Name.Equals("steamapps", StringComparison.OrdinalIgnoreCase))
                {
                    candidates.Add(Path.Combine(directory.FullName, "workshop", "content", "1256670"));
                    break;
                }
            string drive = Path.GetPathRoot(Path.GetFullPath(gamePath));
            candidates.Add(Path.Combine(drive, "SteamLibrary", "steamapps", "workshop", "content", "1256670"));
            candidates.Add(Path.Combine(drive, "Steam", "steamapps", "workshop", "content", "1256670"));
            candidates.AddRange(Dependencies.GetSteamLibraries().Where(path => Path.GetPathRoot(path).Equals(drive, StringComparison.OrdinalIgnoreCase))
                .Select(path => Path.Combine(path, "steamapps", "workshop", "content", "1256670")));
            return candidates.Distinct(StringComparer.OrdinalIgnoreCase).FirstOrDefault(Directory.Exists) ?? "";
        }

        public static void LoadData()
        {
            Directory.CreateDirectory(DS.PROGRAM_PATHS.USER_DATA_DIRECTORY);
            string legacyConfig = Path.Combine(DS.PROGRAM_PATHS.APPLICATION_DIRECTORY, "config.json");
            if (!File.Exists(DS.PROGRAM_PATHS.CONFIG) && File.Exists(legacyConfig))
                File.Copy(legacyConfig, DS.PROGRAM_PATHS.CONFIG);

            config = Tools.JsonFile.LoadJsonFile<DS.Config>(DS.PROGRAM_PATHS.CONFIG) ?? new DS.Config();
            if (string.IsNullOrEmpty(config.LORFolderPath)
                || !File.Exists(Path.Combine(config.LORFolderPath, "LibraryOfRuina_Data", "Managed", "Assembly-CSharp.dll")))
                config.LORFolderPath = AutoDetectLORPath();

            config.DLLCompilerPath = AutoDetectCompilerPath();
            SaveData();
        }

        private static string AutoDetectLORPath()
        {
            foreach (string library in Dependencies.GetSteamLibraries())
            {
                string path = Path.Combine(library, "steamapps", "common", "Library Of Ruina");
                if (File.Exists(Path.Combine(path, "LibraryOfRuina_Data", "Managed", "Assembly-CSharp.dll")))
                    return path;
            }
            return "";
        }

        private static string AutoDetectCompilerPath()
        {
            return Dependencies.FindCompiler(config.DLLCompilerPath);
        }

        private static string AutoDetectHarmonyDll()
        {
            return Dependencies.ResolveGameReference("0Harmony.dll");
        }

        public static void InitGameResourcePaths()
        {
            WorkshopModDirectory = DetectWorkshopModDirectory(config.LORFolderPath);
            GAME_RESOURCE_PATHS.RESOURCE_ROOT_STATIC = Path.Combine(config.LORFolderPath, DS.GAME_RESOURCE_PATHS.RESOURCE_BASE_MODE, "StaticInfo");
            GAME_RESOURCE_PATHS.RESOURCE_ROOT_LOCALIZE = GetAvailableGameLanguageDirectory("Localize");
            GAME_RESOURCE_PATHS.RESOURCE_ROOT_STORY_EFFECT_INFO = Path.Combine(config.LORFolderPath, DS.GAME_RESOURCE_PATHS.RESOURCE_BASE_MODE, "Story", "EffectInfo");
            GAME_RESOURCE_PATHS.RESOURCE_ROOT_STORY_LOCALIZE = GetAvailableGameLanguageDirectory(Path.Combine("Story", "Localize"));
        }

        private static string GetAvailableGameLanguageDirectory(string relativeRoot)
        {
            string root = Path.Combine(config.LORFolderPath, DS.GAME_RESOURCE_PATHS.RESOURCE_BASE_MODE, relativeRoot);
            foreach (string language in GetLocalizeFallbackOrder())
            {
                string candidate = Path.Combine(root, language);
                if (DirectoryHasXmlFiles(candidate)) return candidate;
            }
            return Path.Combine(root, config.localizeOption ?? "cn");
        }

        public static void SaveData()
        {
            Tools.JsonFile.SaveJsonFile<DS.Config>(DS.PROGRAM_PATHS.CONFIG, config);
            InitGameResourcePaths();
        }

        public static void ChangeWorkingDirectory(string modeName)
        {
            WorkspaceAccess.Reset();
            ExternalModWorkspace.Clear();
            if (DM.Config.config.isDirectBaseModeExport)
                CurrentWorkingDirectory = Path.Combine(config.LORFolderPath, "LibraryOfRuina_Data", "Mods", modeName);
            else
                CurrentWorkingDirectory = Path.Combine(DS.PROGRAM_PATHS.DIC_EXPORT_DATAS, modeName);
            WorkspaceLoaded = false;
            if (!Directory.Exists(CurrentWorkingDirectory))
            {
                CreateModFolderStructure(CurrentWorkingDirectory);
                MessageBox.Show(DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.GLOBAL_WINDOW, "WORKING_SPACE_FOLDER_CREATED"), "LOR Moding Base", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        public static void CreateModFolderStructure(string modRootPath)
        {
            if (string.IsNullOrEmpty(modRootPath)) return;
            Directory.CreateDirectory(modRootPath);

            string[][] folders = new string[][]
            {
                new[] { modRootPath, "Assemblies" },
                new[] { modRootPath, "Assemblies", "ArtWork" },
                new[] { modRootPath, "Assemblies", "ArtWork", "Buff" },
                new[] { modRootPath, "Assemblies", "Artwork" },
                new[] { modRootPath, "Assemblies", "Artwork", "Buff" },
                new[] { modRootPath, "Assemblies", "AssetBundle" },
                new[] { modRootPath, "Assemblies", "BGM" },
                new[] { modRootPath, "Assemblies", "CustomEffect" },
                new[] { modRootPath, "Assemblies", "Data" },
                new[] { modRootPath, "Assemblies", "Dicestyle" },
                new[] { modRootPath, "Assemblies", "ManagerArtWork" },
                new[] { modRootPath, "Assemblies", "Sound" },
                new[] { modRootPath, "Assemblies", "Sounds" },
                new[] { modRootPath, "ArtWork" },
                new[] { modRootPath, "Sounds" },
                new[] { modRootPath, "CardPreviewData" },
                new[] { modRootPath, "Data" },
                new[] { modRootPath, "Data", "StoryEffect" },
                new[] { modRootPath, "Data", "StoryText" },
                new[] { modRootPath, "Resource" },
                new[] { modRootPath, "Resource", "AssetBundle" },
                new[] { modRootPath, "Resource", "BufIcons" },
                new[] { modRootPath, "Resource", "CharacterSkin" },
                new[] { modRootPath, "Resource", "CombatPageArtwork" },
                new[] { modRootPath, "Resource", "InvitationMap" },
                new[] { modRootPath, "Resource", "MotionSound" },
                new[] { modRootPath, "Resource", "StoryBgm" },
                new[] { modRootPath, "Resource", "StoryBgSprite" },
                new[] { modRootPath, "Resource", "StoryIcons" },
                new[] { modRootPath, "Resource", "StoryStanding" },
                new[] { modRootPath, "SampleCode" },
                new[] { modRootPath, "Source" },
                new[] { modRootPath, "Localize" },
            };

            foreach (string[] folderPath in folders)
                Directory.CreateDirectory(Path.Combine(folderPath));

            CreateModBaseFiles(modRootPath);
            File.WriteAllText(Path.Combine(modRootPath, WorkspaceAccess.MarkerFileName), Path.GetFullPath(modRootPath).TrimEnd('\\', '/'));
        }

        private static void CreateModBaseFiles(string modRootPath)
        {
            string baseModTemplate = Path.Combine(DS.PROGRAM_RESOURCE_PATHS.RESOURCE_TEMPLATES, "BasemodConfig_Template.xml");
            string baseModConfig = Path.Combine(modRootPath, "BasemodConfig.xml");
            if (!File.Exists(baseModConfig) && File.Exists(baseModTemplate))
                File.Copy(baseModTemplate, baseModConfig);
            string templatePath = Path.Combine(DS.PROGRAM_RESOURCE_PATHS.RESOURCE_TEMPLATES, "StageModInfo_Template.xml");
            string stageModPath = Path.Combine(modRootPath, "StageModInfo.xml");
            if (!File.Exists(stageModPath) && File.Exists(templatePath))
            {
                string template = File.ReadAllText(templatePath);
                string modName = Path.GetFileName(modRootPath);
                template = template.Replace("{MOD_NAME}", System.Security.SecurityElement.Escape(modName));
                File.WriteAllText(stageModPath, template);
            }
        }

        public static string GetStaticPathToSave(XmlData xmlData, string baseDic, bool returnOnlyRelativePath = false)
        {
            return GetModDataPathToSave(xmlData, baseDic, returnOnlyRelativePath, true);
        }

        public static string GetLocalizePathToSave(XmlData xmlData, string baseDic, bool returnOnlyRelativePath = false)
        {
            return GetModDataPathToSave(xmlData, baseDic, returnOnlyRelativePath, false);
        }

        public static string GetCriticalPageBooksTextPathToSave(string baseDic, bool returnOnlyRelativePath = false)
        {
            if (!IsCriticalPageDataTextMode())
                return GetEditorLocalizeTextPathToSave(EditGameData_BookInfos.LocalizedBooks, baseDic,
                    config.criticalPageTextMode, "Books", "Books.txt", returnOnlyRelativePath, "Books");
            string relativePath = GetManifestRelativePaths("BookDesc").FirstOrDefault() ?? Path.Combine("Data", "BookStory.xml");

            if (returnOnlyRelativePath) return relativePath;
            return Path.Combine(baseDic, relativePath);
        }

        public static bool IsCriticalPageDataTextMode()
        {
            return string.IsNullOrEmpty(config.criticalPageTextMode)
                || config.criticalPageTextMode.Equals("Data", System.StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsCardDataTextMode()
        {
            return IsDataTextMode(config.cardTextMode);
        }

        public static bool IsStageDataTextMode()
        {
            return IsDataTextMode(config.stageTextMode);
        }

        public static bool IsEnemyDataTextMode()
        {
            return IsDataTextMode(config.enemyTextMode);
        }

        public static bool IsDropBookDataTextMode()
        {
            return IsDataTextMode(config.dropBookTextMode);
        }

        public static string GetCardBattleCardsTextPathToSave(string baseDic, bool returnOnlyRelativePath = false)
        {
            return GetEditorLocalizeTextPathToSave(EditGameData_CardInfos.LocalizedBattleCards, baseDic,
                config.cardTextMode, "BattlesCards", "BattlesCards.txt", returnOnlyRelativePath, "BattlesCards");
        }

        public static string GetStageNameTextPathToSave(string baseDic, bool returnOnlyRelativePath = false)
        {
            return GetEditorLocalizeTextPathToSave(EditGameData_StageInfo.LocalizedStageName, baseDic,
                config.stageTextMode, "StageName", "StageName.txt", returnOnlyRelativePath, "StageName");
        }

        public static string GetEnemyCharactersNameTextPathToSave(string baseDic, bool returnOnlyRelativePath = false)
        {
            return GetEditorLocalizeTextPathToSave(EditGameData_EnemyInfo.LocalizedCharactersName, baseDic,
                config.enemyTextMode, "CharactersName", "CharactersName.txt", returnOnlyRelativePath, "CharactersName");
        }

        public static string GetDropBookNameTextPathToSave(string baseDic, bool returnOnlyRelativePath = false)
        {
            return GetEditorLocalizeTextPathToSave(EditGameData_DropBookInfo.LocalizedDropBookName, baseDic,
                config.dropBookTextMode, "etc", "etc.txt", returnOnlyRelativePath, "DropBooks", "etc");
        }

        public static void LoadCriticalPageBooksTextForMode()
        {
            if (ExternalModWorkspace.IsCurrent && IsCriticalPageDataTextMode()) return;
            if (string.IsNullOrEmpty(CurrentWorkingDirectory) || !Directory.Exists(CurrentWorkingDirectory))
                return;
            if (!IsCriticalPageDataTextMode())
            {
                LoadEditorLocalizeTextForMode(ref EditGameData_BookInfos.LocalizedBooks, config.criticalPageTextMode,
                    GameInfos.localizeInfos["Books"], new[] { "Books" }, "bookDescList");
                return;
            }

            string path = GetCriticalPageBooksTextPathToSave(CurrentWorkingDirectory);

            if (File.Exists(path))
                EditGameData_BookInfos.LocalizedBooks = new XmlData(path);
            else
                EditGameData_BookInfos.LocalizedBooks = new XmlData(GameInfos.localizeInfos["Books"]);

            EditGameData_BookInfos.LocalizedBooks.rootDataNode.MakeEmptyNodeGivenPathIfNotExist("bookDescList");
        }

        public static void LoadCardBattleCardsTextForMode()
        {
            LoadEditorLocalizeTextForMode(ref EditGameData_CardInfos.LocalizedBattleCards, config.cardTextMode,
                GameInfos.localizeInfos["BattlesCards"], new[] { "BattlesCards" }, "cardDescList");
        }

        public static void LoadStageNameTextForMode()
        {
            LoadEditorLocalizeTextForMode(ref EditGameData_StageInfo.LocalizedStageName, config.stageTextMode,
                GameInfos.localizeInfos["StageName"], new[] { "StageName" });
        }

        public static void LoadEnemyCharactersNameTextForMode()
        {
            LoadEditorLocalizeTextForMode(ref EditGameData_EnemyInfo.LocalizedCharactersName, config.enemyTextMode,
                GameInfos.localizeInfos["CharactersName"], new[] { "CharactersName" });
        }

        public static void LoadDropBookNameTextForMode()
        {
            LoadEditorLocalizeTextForMode(ref EditGameData_DropBookInfo.LocalizedDropBookName, config.dropBookTextMode,
                GameInfos.localizeInfos["etc"], new[] { "DropBooks", "etc" });
        }

        public static string GetPassiveDescTextPathToSave(string baseDic, bool returnOnlyRelativePath = false)
        {
            return GetEditorLocalizeTextPathToSave(EditGameData_PassiveInfo.LocalizedPassiveDesc, baseDic,
                config.passiveTextMode, "PassiveDesc", "PassiveDesc.txt", returnOnlyRelativePath, "PassiveDesc");
        }

        public static void LoadPassiveDescTextForMode()
        {
            LoadEditorLocalizeTextForMode(ref EditGameData_PassiveInfo.LocalizedPassiveDesc, config.passiveTextMode,
                GameInfos.localizeInfos["PassiveDesc"], new[] { "PassiveDesc" });
        }

        private static string GetModDataPathToSave(XmlData xmlData, string baseDic, bool returnOnlyRelativePath, bool isStatic)
        {
            if (xmlData == null) return "";
            string loadedRelativePath = GetLoadedWorkspaceRelativePath(xmlData);
            string relativePath = !string.IsNullOrEmpty(loadedRelativePath)
                ? loadedRelativePath
                : (isStatic ? GetStandardStaticRelativePath(xmlData) : GetStandardLocalizeRelativePath(xmlData));

            if (string.IsNullOrEmpty(relativePath)) return "";
            if (returnOnlyRelativePath) return relativePath;
            return Path.Combine(baseDic, relativePath);
        }

        private static bool IsDataTextMode(string mode)
        {
            return string.IsNullOrEmpty(mode)
                || mode.Equals("Data", System.StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeLocalizeTextMode(string mode)
        {
            if (IsDataTextMode(mode))
                return string.IsNullOrEmpty(config.localizeOption) ? "cn" : config.localizeOption;
            return mode;
        }

        private static string GetEditorLocalizeTextPathToSave(XmlData xmlData, string baseDic, string mode,
            string defaultFolder, string defaultFileName, bool returnOnlyRelativePath, params string[] acceptedFolders)
        {
            string relativePath = GetLoadedWorkspaceRelativePathForMode(xmlData, mode, acceptedFolders);
            if (string.IsNullOrEmpty(relativePath))
                relativePath = GetLocalizeRelativePath(NormalizeLocalizeTextMode(mode), defaultFolder, defaultFileName);

            if (returnOnlyRelativePath) return relativePath;
            return Path.Combine(baseDic, relativePath);
        }

        private static string GetLoadedWorkspaceRelativePathForMode(XmlData xmlData, string mode, params string[] acceptedFolders)
        {
            string loadedRelativePath = GetLoadedWorkspaceRelativePath(xmlData);
            if (string.IsNullOrEmpty(loadedRelativePath))
                return "";
            if (ExternalModWorkspace.IsCurrent) return loadedRelativePath;
            if (IsDataTextMode(mode))
                return loadedRelativePath;

            string normalizedPath = loadedRelativePath.Replace('/', '\\');
            string language = NormalizeLocalizeTextMode(mode);
            if (!new[] { "Assemblies\\Localize", "Localize", "LocalizeBase" }.Any(root =>
                normalizedPath.StartsWith(root + "\\" + language + "\\", StringComparison.OrdinalIgnoreCase)))
                return "";

            foreach (string folder in acceptedFolders)
            {
                string folderPart = "\\" + folder + "\\";
                if (normalizedPath.IndexOf(folderPart, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return loadedRelativePath;
            }
            return "";
        }

        private static string GetLocalizeRelativePath(string lang, string folderName, string fileName)
        {
            if (string.IsNullOrEmpty(lang))
                lang = string.IsNullOrEmpty(config.localizeOption) ? "cn" : config.localizeOption;
            return Path.Combine("Localize", lang, folderName, fileName);
        }

        private static void LoadEditorLocalizeTextForMode(ref XmlData target, string mode, XmlData fallbackData,
            string[] folderNames, params string[] emptyNodePaths)
        {
            if (ExternalModWorkspace.IsCurrent && !IsDataTextMode(mode))
            {
                target = ExternalModWorkspace.Current.LoadTextForMode(folderNames[0], mode) ?? new XmlData(fallbackData);
                EnsureEmptyTextRoots(target, emptyNodePaths);
                return;
            }
            if (IsDataTextMode(mode) || string.IsNullOrEmpty(CurrentWorkingDirectory) || !Directory.Exists(CurrentWorkingDirectory))
                return;

            string lang = NormalizeLocalizeTextMode(mode);
            foreach (string folderName in folderNames)
            {
                foreach (string dir in GetModLocalizeDirectories(lang, folderName))
                {
                    if (!DirectoryHasXmlFiles(dir)) continue;
                    target = new XmlData(dir);
                    EnsureEmptyTextRoots(target, emptyNodePaths);
                    return;
                }
            }

            target = new XmlData(fallbackData);
            EnsureEmptyTextRoots(target, emptyNodePaths);
        }

        private static void EnsureEmptyTextRoots(XmlData target, params string[] emptyNodePaths)
        {
            if (target == null || target.rootDataNode == null || emptyNodePaths == null)
                return;

            foreach (string path in emptyNodePaths)
                target.rootDataNode.MakeEmptyNodeGivenPathIfNotExist(path);
        }

        public static string GetPathFromRelativePath(string relativePath, string baseDic)
        {
            return Path.Combine(baseDic, relativePath);
        }

        public static void LoadExistingModFilesIntoEditData()
        {
            if (string.IsNullOrEmpty(CurrentWorkingDirectory) || !Directory.Exists(CurrentWorkingDirectory))
                return;

            bool wasLoading = IsLoadingWorkspace;
            IsLoadingWorkspace = true;
            WorkspaceLoaded = false;
            try
            {
                ResetEditDataToGameBase();

                if (WorkspaceAccess.IsExternal || !WorkspaceAccess.HasEditorMarker(CurrentWorkingDirectory))
                {
                    ExternalModWorkspace.OpenCurrent();
                    ExternalModWorkspace.Current.ApplyToEditData();
                    WorkspaceLoaded = true;
                    return;
                }
                ExternalModWorkspace.Clear();

                LoadXmlFilesIfExist(ref EditGameData_BookInfos.StaticEquipPage,
                    "Data\\EquipPage_Librarian.xml", "Data\\EquipPage_Enemy.xml",
                    "Assemblies\\Data\\EquipPage_Librarian.xml", "Assemblies\\Data\\EquipPage_Enemy.xml",
                    "StaticInfo\\EquipPage\\EquipPage.xml");
                LoadXmlFilesIfExist(ref EditGameData_BookInfos.StaticDropBook,
                    "Data\\Dropbook.xml", "Data\\DropBook.xml",
                    "Assemblies\\Data\\Dropbook.xml", "Assemblies\\Data\\DropBook.xml",
                    "StaticInfo\\DropBook\\DropBook.xml");
                LoadCriticalPageBooksTextForMode();

                LoadXmlFilesIfExist(ref EditGameData_CardInfos.StaticCard,
                    "Data\\CardInfo.xml", "Assemblies\\Data\\CardInfo.xml",
                    "StaticInfo\\Card\\CardInfo.xml");
                LoadXmlFilesIfExist(ref EditGameData_CardInfos.StaticCardDropTable,
                    "Data\\CardDropTable.xml", "Assemblies\\Data\\CardDropTable.xml",
                    "StaticInfo\\CardDropTable\\CardDropTable.xml");
                LoadCardBattleCardsTextForMode();

                LoadXmlFilesIfExist(ref EditGameData_StageInfo.StaticStageInfo,
                    "Data\\StageInfo.xml", "Assemblies\\Data\\StageInfo.xml",
                    "StaticInfo\\StageInfo\\StageInfo.xml");
                LoadStageNameTextForMode();

                LoadXmlFilesIfExist(ref EditGameData_EnemyInfo.StaticEnemyUnitInfo,
                    "Data\\EnemyUnitInfo.xml", "Assemblies\\Data\\EnemyUnitInfo.xml",
                    "StaticInfo\\EnemyUnitInfo\\EnemyUnitInfo.xml");
                LoadEnemyCharactersNameTextForMode();

                LoadXmlFilesIfExist(ref EditGameData_DeckInfo.StaticDeckInfo,
                    "Data\\Deck_Enemy.xml", "Assemblies\\Data\\Deck_Enemy.xml",
                    "StaticInfo\\Deck\\Deck.xml", "StaticInfo\\Deck\\Deck_Enemy.xml");

                LoadDropBookNameTextForMode();

                LoadXmlFilesIfExist(ref EditGameData_PassiveInfo.StaticPassiveList,
                    "Data\\PassiveList.xml", "Assemblies\\Data\\PassiveList.xml",
                    "StaticInfo\\PassiveList\\PassiveList.xml");
                LoadPassiveDescTextForMode();

                LoadLocalizeOrDataXmlIfExist(ref EditGameData_CardAbilityInfo.LocalizedCardAbility,
                    new[] { "BattleCardAbilities" },
                    "Data\\BattleCardAbilityText.xml");
                LoadLocalizeXmlIfExist(ref EditGameData_Buff.LocalizedBuff, "EffectTexts");
                WorkspaceLoaded = true;
            }
            finally
            {
                IsLoadingWorkspace = wasLoading;
            }
        }

        public static void ResetEditDataToGameBase()
        {
            bool wasLoading = IsLoadingWorkspace;
            IsLoadingWorkspace = true;
            try
            {
                LORModingBase.MainWindow.EDITOR_SELECTION_MENU.Clear();
                EditGameData_BookInfos.InitDatas();
                EditGameData_CardInfos.InitDatas();
                EditGameData_StageInfo.InitDatas();
                EditGameData_EnemyInfo.InitDatas();
                EditGameData_DeckInfo.InitDatas();
                EditGameData_DropBookInfo.InitDatas();
                EditGameData_PassiveInfo.InitDatas();
                EditGameData_CardAbilityInfo.InitDatas();
                EditGameData_Buff.InitDatas();
            }
            finally
            {
                IsLoadingWorkspace = wasLoading;
            }
        }

        public static List<string> GetModImageResourceFiles()
        {
            return GetModResourceFiles(GetModImageDirectories(), new[] { ".png", ".jpg", ".jpeg" });
        }

        public static List<string> GetModSoundResourceFiles()
        {
            return GetModResourceFiles(GetModSoundDirectories(), new[] { ".wav", ".ogg", ".mp3" });
        }

        public static string GetWorkspaceRelativePath(string fullPath)
        {
            if (string.IsNullOrEmpty(CurrentWorkingDirectory) || string.IsNullOrEmpty(fullPath))
                return "";

            string root = Path.GetFullPath(CurrentWorkingDirectory).TrimEnd('\\', '/');
            string file = Path.GetFullPath(fullPath);
            if (!file.StartsWith(root + Path.DirectorySeparatorChar, System.StringComparison.OrdinalIgnoreCase))
                return "";

            return file.Substring(root.Length + 1);
        }

        public static string GetBaseModRelativePath(string fullPath)
        {
            string relativePath = GetWorkspaceRelativePath(fullPath);
            if (string.IsNullOrEmpty(relativePath)) return "";
            return relativePath.Replace('\\', '/');
        }

        public static bool IsLoadedFromCurrentWorkspace(XmlData xmlData)
        {
            return !string.IsNullOrEmpty(GetLoadedWorkspaceRelativePath(xmlData));
        }

        private static List<string> GetModImageDirectories()
        {
            return ExistingDirectories(
                "ArtWork",
                "Artwork",
                "Assemblies\\ArtWork",
                "Assemblies\\Artwork",
                "Assemblies\\ManagerArtWork",
                "Resource\\BufIcons",
                "Resource\\CombatPageArtwork",
                "Resource\\InvitationMap",
                "Resource\\StoryBgSprite",
                "Resource\\StoryIcons",
                "Resource\\StoryStanding");
        }

        private static List<string> GetModSoundDirectories()
        {
            return ExistingDirectories(
                "Sounds",
                "Sound",
                "BGM",
                "Assemblies\\Sounds",
                "Assemblies\\Sound",
                "Assemblies\\BGM",
                "Resource\\InvitationMap",
                "Resource\\StoryBgm",
                "Resource\\MotionSound");
        }

        private static List<string> ExistingDirectories(params string[] relativePaths)
        {
            List<string> dirs = new List<string>();
            if (string.IsNullOrEmpty(CurrentWorkingDirectory)) return dirs;

            foreach (string relativePath in relativePaths)
            {
                string fullPath = Path.Combine(CurrentWorkingDirectory, relativePath);
                if (Directory.Exists(fullPath) && !dirs.Contains(fullPath, System.StringComparer.OrdinalIgnoreCase))
                    dirs.Add(fullPath);
            }
            return dirs;
        }

        private static List<string> GetModResourceFiles(List<string> dirs, string[] extensions)
        {
            List<string> files = new List<string>();
            foreach (string dir in dirs)
            {
                Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
                    .Where(path => extensions.Contains(Path.GetExtension(path).ToLower()))
                    .ToList()
                    .ForEach(path =>
                    {
                        if (!files.Contains(path, System.StringComparer.OrdinalIgnoreCase))
                            files.Add(path);
                    });
            }
            return files;
        }

        private static void LoadXmlFilesIfExist(ref XmlData target, params string[] relativePaths)
        {
            string fileName = Path.GetFileName(relativePaths[0]);
            string[] manifestNames;
            switch (fileName.ToLowerInvariant())
            {
                case "equippage_librarian.xml": manifestNames = new[] { "EquipPage_Librarian", "EquipPage_Enemy" }; break;
                case "dropbook.xml": manifestNames = new[] { "DropBook" }; break;
                case "cardinfo.xml": manifestNames = new[] { "CardInfo" }; break;
                case "carddroptable.xml": manifestNames = new[] { "CardDropTable" }; break;
                case "stageinfo.xml": manifestNames = new[] { "Stage" }; break;
                case "enemyunitinfo.xml": manifestNames = new[] { "EnemyUnit" }; break;
                case "deck_enemy.xml": manifestNames = new[] { "Deck" }; break;
                case "passivelist.xml": manifestNames = new[] { "Passive" }; break;
                case "battlecardabilitytext.xml": manifestNames = new[] { "CardAbility" }; break;
                default: manifestNames = new string[0]; break;
            }
            List<string> files = GetManifestRelativePaths(manifestNames)
                .Select(path => Path.Combine(CurrentWorkingDirectory, path)).Where(File.Exists)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            string selectedLayout = null;
            HashSet<string> searchedDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string relativePath in files.Count == 0 ? relativePaths : new string[0])
            {
                string layout = relativePath.Split('\\', '/')[0];
                if (selectedLayout != null && layout != selectedLayout) continue;
                string fullPath = Path.Combine(CurrentWorkingDirectory, relativePath);
                string directory = Path.GetDirectoryName(fullPath);
                IEnumerable<string> candidates = layout == "StaticInfo" && Directory.Exists(directory)
                    && searchedDirectories.Add(directory)
                    ? Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
                        .Where(path => path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                            || path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)).OrderBy(path => path)
                    : File.Exists(fullPath) ? new[] { fullPath } : Enumerable.Empty<string>();
                foreach (string candidate in candidates)
                    if (!files.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                    {
                        files.Add(candidate);
                        selectedLayout = layout;
                    }
            }
            if (files.Count > 0)
                target = new XmlData(files);
        }

        public static string GetCurrentModPackageId()
        {
            if (ExternalModWorkspace.IsCurrent && ExternalModWorkspace.Current != null
                && ExternalModWorkspace.Current.Root.Equals(Path.GetFullPath(CurrentWorkingDirectory), StringComparison.OrdinalIgnoreCase))
                return ExternalModWorkspace.Current.PackageId;
            string manifest = Path.Combine(CurrentWorkingDirectory, "StageModInfo.xml");
            if (File.Exists(manifest))
            {
                XElement workshop = XDocument.Load(manifest).Root?.Element("Workshop");
                string id = workshop?.Element("ID")?.Value.Trim();
                if (!string.IsNullOrEmpty(id) && id != "-1")
                    return id;
            }
            return Path.GetFileName(CurrentWorkingDirectory.TrimEnd('\\', '/'));
        }

        private static List<string> GetManifestRelativePaths(params string[] names)
        {
            if (WorkspaceAccess.IsExternal || (!string.IsNullOrEmpty(CurrentWorkingDirectory) && !WorkspaceAccess.HasEditorMarker(CurrentWorkingDirectory))) return new List<string>();
            List<string> paths = new List<string>();
            if (string.IsNullOrEmpty(CurrentWorkingDirectory)) return paths;
            string manifest = Path.Combine(CurrentWorkingDirectory, "StageModInfo.xml");
            if (!File.Exists(manifest)) return paths;
            XElement files = XDocument.Load(manifest).Root?.Element("InvitationFile");
            foreach (string name in names)
            {
                string relative = files?.Element(name)?.Element("Path")?.Value.Trim().TrimStart('\\', '/');
                if (string.IsNullOrEmpty(relative)) continue;
                string absolute = Path.GetFullPath(Path.Combine(CurrentWorkingDirectory, relative));
                string normalized = GetWorkspaceRelativePath(absolute);
                if (string.IsNullOrEmpty(normalized))
                    throw new InvalidDataException("模组清单路径超出工作区：" + relative);
                paths.Add(normalized);
            }
            return paths;
        }

        private static void LoadLocalizeXmlIfExist(ref XmlData target, params string[] names)
        {
            if (!config.preferLocalizeText)
                return;

            foreach (string lang in GetLocalizeFallbackOrder())
            {
                foreach (string name in names)
                {
                    foreach (string dir in GetModLocalizeDirectories(lang, name))
                    {
                        if (!DirectoryHasXmlFiles(dir)) continue;
                        target = new XmlData(dir);
                        return;
                    }
                }
            }
        }

        private static IEnumerable<string> GetModLocalizeDirectories(string language, string folder)
        {
            foreach (string root in new[] { "Localize", "Assemblies\\Localize", "LocalizeBase" })
                yield return Path.Combine(CurrentWorkingDirectory, root, language, folder);
        }

        private static void LoadLocalizeOrDataXmlIfExist(ref XmlData target, string[] localizeNames, params string[] dataRelativePaths)
        {
            XmlData currentTarget = target;
            LoadLocalizeXmlIfExist(ref currentTarget, localizeNames);
            if (currentTarget != target)
            {
                target = currentTarget;
                return;
            }

            LoadXmlFilesIfExist(ref target, dataRelativePaths);
        }

        private static List<string> GetLocalizeFallbackOrder()
        {
            List<string> langs = new List<string>();
            if (!string.IsNullOrEmpty(config.localizeOption))
                langs.Add(config.localizeOption);
            foreach (string lang in new[] { "cn", "en", "kr", "jp" })
                if (!langs.Contains(lang, System.StringComparer.OrdinalIgnoreCase))
                    langs.Add(lang);
            return langs;
        }

        private static bool DirectoryHasXmlFiles(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                return false;

            return Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
                .Any(path => path.EndsWith(".xml", System.StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".txt", System.StringComparison.OrdinalIgnoreCase));
        }

        private static string GetLoadedWorkspaceRelativePath(XmlData xmlData)
        {
            if (xmlData == null || xmlData.currentXmlFilePaths == null || xmlData.currentXmlFilePaths.Count == 0)
                return "";
            return GetWorkspaceRelativePath(xmlData.currentXmlFilePaths[0]);
        }

        private static string GetStandardStaticRelativePath(XmlData xmlData)
        {
            string sourcePath = GetFirstSourcePath(xmlData).ToLower();
            string rootName = xmlData != null && xmlData.rootDataNode != null ? xmlData.rootDataNode.name : "";

            if (sourcePath.Contains("carddroptable") || rootName == "CardDropTableXmlRoot") return "Data\\CardDropTable.xml";
            if (sourcePath.Contains("card") || rootName == "DiceCardXmlRoot") return "Data\\CardInfo.xml";
            if (sourcePath.Contains("dropbook") || rootName == "BookUseXmlRoot") return "Data\\Dropbook.xml";
            if (sourcePath.Contains("equippage") || rootName == "BookXmlRoot") return "Data\\EquipPage_Librarian.xml";
            if (sourcePath.Contains("stageinfo") || rootName == "StageXmlRoot") return "Data\\StageInfo.xml";
            if (sourcePath.Contains("enemyunitinfo") || rootName == "EnemyUnitClassRoot") return "Data\\EnemyUnitInfo.xml";
            if (sourcePath.Contains("deck") || rootName == "DeckXmlRoot") return "Data\\Deck_Enemy.xml";
            if (sourcePath.Contains("passivelist") || rootName == "PassiveXmlRoot") return "Data\\PassiveList.xml";
            return "";
        }

        private static string GetStandardLocalizeRelativePath(XmlData xmlData)
        {
            string sourcePath = GetFirstSourcePath(xmlData).ToLower();
            string rootName = xmlData != null && xmlData.rootDataNode != null ? xmlData.rootDataNode.name : "";
            string lang = string.IsNullOrEmpty(config.localizeOption) ? "cn" : config.localizeOption;

            if (sourcePath.Contains("battlecardabilities") || rootName == "BattleCardAbilityDescRoot") return Path.Combine("Localize", lang, "BattleCardAbilities", "BattleCardAbilities.txt");
            if (sourcePath.Contains("battlescards") || rootName == "BattleCardDescRoot") return Path.Combine("Localize", lang, "BattlesCards", "BattlesCards.txt");
            if (sourcePath.Contains("books") || rootName == "BookDescRoot") return Path.Combine("Localize", lang, "Books", "Books.txt");
            if (sourcePath.Contains("charactersname") || rootName == "CharactersNameRoot") return Path.Combine("Localize", lang, "CharactersName", "CharactersName.txt");
            if (sourcePath.Contains("dropbooks")) return Path.Combine("Localize", lang, "DropBooks", "DropBooks.txt");
            if (sourcePath.Contains("effecttexts") || rootName == "BattleEffectTextRoot") return Path.Combine("Localize", lang, "EffectTexts", "EffectTexts.txt");
            if (sourcePath.Contains("passivedesc") || rootName == "PassiveDescRoot") return Path.Combine("Localize", lang, "PassiveDesc", "PassiveDesc.txt");
            if (sourcePath.Contains("stagename") || rootName == "StageNameRoot") return Path.Combine("Localize", lang, "StageName", "StageName.txt");
            if (sourcePath.Contains("etc")) return Path.Combine("Localize", lang, "etc", "etc.txt");
            return "";
        }

        private static string GetFirstSourcePath(XmlData xmlData)
        {
            if (xmlData == null || xmlData.currentXmlFilePaths == null || xmlData.currentXmlFilePaths.Count == 0)
                return "";
            return xmlData.currentXmlFilePaths[0];
        }
    }
}
