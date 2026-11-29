using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LORModingBase.DS
{
    class PROGRAM_PATHS
    {
        public static readonly string APPLICATION_DIRECTORY = Path.GetDirectoryName(typeof(PROGRAM_PATHS).Assembly.Location);
        public static readonly string USER_DATA_DIRECTORY = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LORModingBase");
        /// <summary>
        /// Export data directory
        /// </summary>
        public static readonly string DIC_EXPORT_DATAS = Path.Combine(USER_DATA_DIRECTORY, "exportedModes");

        /// <summary>
        /// Config file
        /// </summary>
        public static readonly string CONFIG = Path.Combine(USER_DATA_DIRECTORY, "config.json");

        /// <summary>
        /// Locaize dictionary
        /// </summary>
        public static readonly string LOCAIZE_DIC = Path.Combine(APPLICATION_DIRECTORY, "localize");

        /// <summary>
        /// Version info file
        /// </summary>
        public static readonly string VERSION = Path.Combine(APPLICATION_DIRECTORY, "version.txt");

        /// <summary>
        /// Debug test file
        /// </summary>
        public static readonly string DEBUG_TEST = Path.Combine(USER_DATA_DIRECTORY, "debugTest.txt");

        /// <summary>
        /// Code block group directory
        /// </summary>
        public static readonly string CODE_BLOCK_GROUP = Path.Combine(APPLICATION_DIRECTORY, "codeBlockGroup");

        /// <summary>
        /// Auto generate code block directory
        /// </summary>
        public static readonly string AUTO_GENERATE_CODE_BLOCK = Path.Combine(APPLICATION_DIRECTORY, "autoGenerateCodeBlock");

        /// <summary>
        /// Code block preset directory
        /// </summary>
        public static readonly string CODE_BLOCK_PRESET = Path.Combine(APPLICATION_DIRECTORY, "codeBlockPreset");
    }

    class PROGRAM_RESOURCE_PATHS
    {
        /// <summary>
        /// Resource dictionary
        /// </summary>
        public static string DIC_RESOURCE = Path.Combine(PROGRAM_PATHS.APPLICATION_DIRECTORY, "resources");
        public static string RESOURCE_ROOT_CODE_BLOCK_LIST = $"{DIC_RESOURCE}\\codeBlockRootShowList.json";

        public static string RESOURCE_COMPILE_DENPENDENCIES = $"{DIC_RESOURCE}\\compileDependencies.json";

        public static string RESOURCE_USING_GLOBAL = $"{DIC_RESOURCE}\\usingGlobal.json";

        public static string RESOURCE_SKIN_ITEMINFO = $"{DIC_RESOURCE}\\ItemInfo.xml";

        public static string RESOURCE_SKIN_MODEINFO = $"{DIC_RESOURCE}\\ModInfo.Xml";

        public static string RESOURCE_TEMPLATES = DIC_RESOURCE;
    }

    class GAME_RESOURCE_PATHS
    {
        /// <summary>
        /// Mode resource directory
        /// </summary>
        public const string RESOURCE_BASE_MODE = "LibraryOfRuina_Data\\Managed\\BaseMod";

        /// <summary>
        /// Static root directory
        /// </summary>
        public string RESOURCE_ROOT_STATIC = "";
        /// <summary>
        /// Localize root directory
        /// </summary>
        public string RESOURCE_ROOT_LOCALIZE = "";
        /// <summary>
        /// Story effect info directory
        /// </summary>
        public string RESOURCE_ROOT_STORY_EFFECT_INFO = "";
        /// <summary>
        /// Story localize directory
        /// </summary>
        public string RESOURCE_ROOT_STORY_LOCALIZE= "";
    }
}
