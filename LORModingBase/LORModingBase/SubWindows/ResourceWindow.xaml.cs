using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LORModingBase.CustomExtensions;

namespace LORModingBase.SubWindows
{
    /// <summary>
    /// ResourceWindow.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class ResourceWindow : Window
    {
        string IMAGE_DIRECTORY = "";
        string SOUND_DIRECTORY = "";
        public static string prevSelectedPath = DM.Config.config.LORFolderPath;

        public ResourceWindow()
        {
            InitializeComponent();
            this.Owner = Application.Current.MainWindow;
            Tools.WindowControls.LocalizeWindowControls(this, DM.LANGUAGE_FILE_NAME.GLOBAL_WINDOW);

            IMAGE_DIRECTORY = $"{DM.Config.CurrentWorkingDirectory}\\ArtWork";
            if (!Directory.Exists(IMAGE_DIRECTORY))
                Directory.CreateDirectory(IMAGE_DIRECTORY);
            InitLbxImages();

            SOUND_DIRECTORY = $"{DM.Config.CurrentWorkingDirectory}\\Sounds";
            if (!Directory.Exists(SOUND_DIRECTORY))
                Directory.CreateDirectory(SOUND_DIRECTORY);
            InitLbxSounds();
        }

        #region Controls for images
        private void InitLbxImages()
        {
            LbxImages.Items.Clear();
            DM.Config.GetModImageResourceFiles().ForEachSafe((string imagePath) =>
            {
                string relativePath = DM.Config.GetWorkspaceRelativePath(imagePath);
                if (!string.IsNullOrEmpty(relativePath))
                    LbxImages.Items.Add(relativePath);
            });
        }

        private void EditButtonClickEvents_Images(object sender, RoutedEventArgs e)
        {
            Button editButton = sender as Button;
            switch (editButton.Name)
            {
                case "BtnAddImage":
                    Tools.Dialog.ShowOpenMultipleFileDialog(DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.GLOBAL_WINDOW, $"RESOURCE_DIALOG_TITLE"),
                        "Image Files|*.png;*.jpg", (string selectedFile) =>
                        {
                            if (File.Exists(selectedFile))
                            {
                                File.Copy(selectedFile, $"{IMAGE_DIRECTORY}\\{selectedFile.Split('\\').Last()}");
                                InitLbxImages();
                            }

                            List<string> PATH_SPLIT = selectedFile.Split('\\').ToList();
                            PATH_SPLIT.RemoveAt(PATH_SPLIT.Count - 1);
                            prevSelectedPath = String.Join("\\", PATH_SPLIT.ToArray());
                        }, prevSelectedPath);
                    break;
                case "BtnDeleteImage":
                    if (LbxImages.SelectedItem != null)
                    {
                        string selectedPath = Path.Combine(DM.Config.CurrentWorkingDirectory, LbxImages.SelectedItem.ToString());
                        if (File.Exists(selectedPath))
                        {
                            File.Delete(selectedPath);
                            InitLbxImages();
                        }
                    }
                    break;
            }
        }
        #endregion

        #region Controls for sounds
        private void InitLbxSounds()
        {
            LbxSounds.Items.Clear();
            DM.Config.GetModSoundResourceFiles().ForEachSafe((string soundPath) =>
            {
                string relativePath = DM.Config.GetWorkspaceRelativePath(soundPath);
                if (!string.IsNullOrEmpty(relativePath))
                    LbxSounds.Items.Add(relativePath);
            });
        }

        private void EditButtonClickEvents_Sounds(object sender, RoutedEventArgs e)
        {
            Button editButton = sender as Button;
            switch (editButton.Name)
            {
                case "BtnAddSound":
                    Tools.Dialog.ShowOpenMultipleFileDialog(DM.LocalizeCore.GetLanguageData(DM.LANGUAGE_FILE_NAME.GLOBAL_WINDOW, $"RESOURCE_DIALOG_TITLE2"),
                        "Sound Files|*.wav", (string selectedFile) =>
                        {
                            if (File.Exists(selectedFile))
                            {
                                File.Copy(selectedFile, $"{SOUND_DIRECTORY}\\{selectedFile.Split('\\').Last()}");
                                InitLbxSounds();
                            }

                            List<string> PATH_SPLIT = selectedFile.Split('\\').ToList();
                            PATH_SPLIT.RemoveAt(PATH_SPLIT.Count - 1);
                            prevSelectedPath = String.Join("\\", PATH_SPLIT.ToArray());
                        }, prevSelectedPath);
                    break;
                case "BtnDeleteSound":
                    if (LbxSounds.SelectedItem != null)
                    {
                        string selectedPath = Path.Combine(DM.Config.CurrentWorkingDirectory, LbxSounds.SelectedItem.ToString());
                        if (File.Exists(selectedPath))
                        {
                            File.Delete(selectedPath);
                            InitLbxSounds();
                        }
                    }
                    break;
            }
        } 
        #endregion

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
