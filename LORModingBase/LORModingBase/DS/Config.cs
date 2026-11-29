namespace LORModingBase.DS
{
    /// <summary>
    /// Config data structure
    /// </summary>
    class Config
    {
        /// <summary>
        /// Library Of Lunia folder path
        /// </summary>
        public string LORFolderPath = "";

        public string DLLCompilerPath = "";

        public bool isDirectBaseModeExport = true;

        public bool isLogPlusMod = false;

        public bool isDeveloperMode = false;
        public bool isFirstLaunch = true;

        public string localizeOption = "cn";

        public bool preferLocalizeText = true;

        public string criticalPageTextMode = "Data";
        public string cardTextMode = "Data";
        public string stageTextMode = "Data";
        public string enemyTextMode = "Data";
        public string dropBookTextMode = "Data";
        public string passiveTextMode = "cn";

        public string nameSpaceToUse = "LOR_Moding_Base";
    }
}
