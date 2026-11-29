using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LORModingBase.Tools
{
    internal static class WorkspaceEditorControls
    {
        private static readonly DependencyProperty OriginalEnabledProperty = DependencyProperty.RegisterAttached(
            "OriginalEnabled", typeof(bool?), typeof(WorkspaceEditorControls), new PropertyMetadata(null));

        public static void Apply(DependencyObject root)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root))
            {
                var element = child as DependencyObject;
                if (element == null) continue;
                var text = element as TextBox;
                if (text != null)
                    text.IsReadOnly = DM.WorkspaceAccess.IsReadOnly || (DM.WorkspaceAccess.IsExternal
                        && (text.Name.Contains("UniqueID") || text.Name.EndsWith("ID", StringComparison.Ordinal) || !CanEditText(text)));
                var button = element as Button;
                if (button != null)
                {
                    if (button.GetValue(OriginalEnabledProperty) == null) button.SetValue(OriginalEnabledProperty, (bool?)button.IsEnabled);
                    bool mode = button.Name.Contains("Mode");
                    bool protectedAction = button.Name == "BtnDelete" || button.Name.StartsWith("BtnCopy", StringComparison.Ordinal)
                        || (button.Name.StartsWith("BtnAdd", StringComparison.Ordinal) && !HasUserControlParent(button))
                        || button.Name.StartsWith("BtnLoad", StringComparison.Ordinal);
                    button.IsEnabled = (bool)button.GetValue(OriginalEnabledProperty)
                        && (mode || (!DM.WorkspaceAccess.IsReadOnly && (!DM.WorkspaceAccess.IsExternal || !protectedAction)));
                    if (button.Name == "BtnMakeDLL" && DM.ExternalModWorkspace.IsCurrent
                        && (DM.WorkspaceAccess.IsExternal || !HasSourceProject(button)))
                    {
                        button.IsEnabled = false;
                        button.ToolTip = "未还原外部 DLL。请通过上方的 DLL 详情查看类型与调用 ID；原程序集会保留。";
                    }
                    ToolTipService.SetShowOnDisabled(button, true);
                }
                var combo = element as ComboBox;
                if (combo != null) combo.IsEnabled = !DM.WorkspaceAccess.IsReadOnly;
                Apply(element);
            }
        }

        private static bool CanEditText(TextBox text)
        {
            DM.XmlData localized = null;
            switch (text.Name)
            {
                case "TbxPageName_Name": if (!DM.Config.IsCriticalPageDataTextMode()) localized = DM.EditGameData_BookInfos.LocalizedBooks; break;
                case "TbxCardName": if (!DM.Config.IsCardDataTextMode()) localized = DM.EditGameData_CardInfos.LocalizedBattleCards; break;
                case "TbxStageName": if (!DM.Config.IsStageDataTextMode()) localized = DM.EditGameData_StageInfo.LocalizedStageName; break;
                case "TbxEnemyName": if (!DM.Config.IsEnemyDataTextMode()) localized = DM.EditGameData_EnemyInfo.LocalizedCharactersName; break;
                case "TbxBookName": if (!DM.Config.IsDropBookDataTextMode()) localized = DM.EditGameData_DropBookInfo.LocalizedDropBookName; break;
                case "TbxPassiveName": case "TbxPassiveDes": localized = DM.EditGameData_PassiveInfo.LocalizedPassiveDesc; break;
            }
            return localized == null || localized.currentXmlFilePaths.Any(path => !string.IsNullOrEmpty(DM.Config.GetWorkspaceRelativePath(path)));
        }

        private static bool HasSourceProject(DependencyObject element)
        {
            for (var parent = LogicalTreeHelper.GetParent(element); parent != null; parent = LogicalTreeHelper.GetParent(parent))
            {
                var control = parent as UserControl;
                if (control == null) continue;
                foreach (var pair in new[] { new[] { "TbxPassiveID", "customPassive_" }, new[] { "TbxAbilityID", "customCardAbility_" }, new[] { "TbxBuffID", "customBuff_" } })
                {
                    var id = control.FindName(pair[0]) as TextBox;
                    if (id != null) return System.IO.File.Exists(System.IO.Path.Combine(DM.Config.CurrentWorkingDirectory, "SourceFiles", pair[1] + id.Text + ".json"));
                }
                return false;
            }
            return false;
        }

        private static bool HasUserControlParent(DependencyObject element)
        {
            for (var parent = LogicalTreeHelper.GetParent(element); parent != null; parent = LogicalTreeHelper.GetParent(parent))
                if (parent is UserControl) return true;
            return false;
        }
    }
}
