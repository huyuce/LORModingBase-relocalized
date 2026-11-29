using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace LORModingBase.SubWindows
{
    internal sealed class ExternalModWindow : Window
    {
        private readonly DM.ExternalModWorkspace workspace;
        private readonly ComboBox categories = new ComboBox { MinWidth = 160, Margin = new Thickness(4) };
        private readonly TextBox search = new TextBox { MinWidth = 180, Margin = new Thickness(4), ToolTip = "搜索 ID、名称、源文件或调用信息" };
        private readonly DataGrid entries = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false,
            SelectionMode = DataGridSelectionMode.Single, CanUserAddRows = false, CanUserDeleteRows = false };
        private readonly TextBox details = ReadOnlyText();
        private readonly TextBox source = ReadOnlyText();
        private readonly TextBlock status = new TextBlock { Margin = new Thickness(6), TextWrapping = TextWrapping.Wrap };
        private readonly Button edit = new Button { Content = "启用 XML 修改", Margin = new Thickness(4), Padding = new Thickness(10, 5, 10, 5) };
        private readonly Button save = new Button { Content = "保存原始 XML（带备份）", Margin = new Thickness(4), Padding = new Thickness(10, 5, 10, 5), IsEnabled = false };
        private readonly Button restoreEditor = new Button { Content = "恢复旧编辑器工程", Margin = new Thickness(4), Padding = new Thickness(10, 5, 10, 5) };
        private readonly TabControl tabs = new TabControl();
        private readonly TabItem sourceTab = new TabItem { Header = "原始 XML 文件" };
        private string selectedPath;
        private byte[] originalBytes;
        private string originalText;
        private DM.ExternalModEntry selectedEntry;
        private bool restoringSelection;

        public ExternalModWindow(string category = "全部")
        {
            workspace = DM.ExternalModWorkspace.Current;
            if (workspace == null) throw new InvalidOperationException("请先打开外部模组。");
            Title = "外部模组兼容浏览 — " + workspace.Title;
            Width = 1250; Height = 800; MinWidth = 900; MinHeight = 580;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            if (Application.Current?.MainWindow?.IsVisible == true) Owner = Application.Current.MainWindow;

            var root = new DockPanel { Margin = new Thickness(10) };
            var toolbar = new WrapPanel();
            toolbar.Children.Add(new TextBlock { Text = "分类", VerticalAlignment = VerticalAlignment.Center });
            toolbar.Children.Add(categories);
            toolbar.Children.Add(new TextBlock { Text = "搜索", VerticalAlignment = VerticalAlignment.Center });
            toolbar.Children.Add(search); toolbar.Children.Add(edit); toolbar.Children.Add(save);
            restoreEditor.Visibility = DM.WorkspaceAccess.IsExternal && !DM.WorkspaceAccess.IsWorkshopFolder(DM.Config.CurrentWorkingDirectory)
                && DM.WorkspaceAccess.HasLegacyEditorSource() ? Visibility.Visible : Visibility.Collapsed;
            toolbar.Children.Add(restoreEditor);
            DockPanel.SetDock(toolbar, Dock.Top); root.Children.Add(toolbar);
            DockPanel.SetDock(status, Dock.Bottom); root.Children.Add(status);

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) });
            foreach (var column in new[] { new[] { "分类", "Category", "145" }, new[] { "ID / 调用后缀", "Id", "150" },
                new[] { "名称 / 类型", "Name", "*" }, new[] { "语言", "Language", "65" }, new[] { "源文件", "Source", "250" } })
                entries.Columns.Add(new DataGridTextColumn { Header = column[0], Binding = new Binding(column[1]),
                    Width = column[2] == "*" ? new DataGridLength(1, DataGridLengthUnitType.Star) : new DataGridLength(int.Parse(column[2])) });
            grid.Children.Add(entries);
            var splitter = new GridSplitter { Height = 6, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.LightGray };
            Grid.SetRow(splitter, 1); grid.Children.Add(splitter);
            tabs.Items.Add(new TabItem { Header = "数据、文本与调用信息", Content = details });
            sourceTab.Content = source; tabs.Items.Add(sourceTab);
            var overview = ReadOnlyText(); overview.Text = workspace.Summary;
            tabs.Items.Add(new TabItem { Header = "模组概览与读取警告", Content = overview });
            Grid.SetRow(tabs, 2); grid.Children.Add(tabs); root.Children.Add(grid); Content = root;

            categories.Items.Add("全部");
            foreach (string name in workspace.Entries.Select(entry => entry.Category).Distinct()) categories.Items.Add(name);
            categories.SelectedItem = categories.Items.Contains(category) ? category : "全部";
            categories.SelectionChanged += (sender, args) => Filter();
            search.TextChanged += (sender, args) => Filter();
            entries.SelectionChanged += (sender, args) => SelectEntry();
            edit.Click += (sender, args) =>
            {
                if (DM.WorkspaceAccess.RequestExternalEditing(this)) { UpdateAccess(); tabs.SelectedItem = sourceTab; }
            };
            save.Click += (sender, args) => SaveSource();
            restoreEditor.Click += (sender, args) =>
            {
                if (!ConfirmDiscard()) return;
                try
                {
                    if (DM.WorkspaceAccess.RequestLegacyEditorEditing(this)) { originalText = null; Close(); }
                }
                catch (Exception ex) { Tools.MessageBoxTools.ShowErrorMessageBox(ex, "无法恢复旧工程"); }
            };
            Closing += (sender, args) => { if (!ConfirmDiscard()) args.Cancel = true; };
            UpdateAccess(); Filter();
        }

        private static TextBox ReadOnlyText()
        {
            return new TextBox { IsReadOnly = true, AcceptsReturn = true, AcceptsTab = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new FontFamily("Consolas"), FontSize = 14, Padding = new Thickness(8) };
        }

        private bool ConfirmDiscard()
        {
            return originalText == null || source.Text == originalText || MessageBox.Show(this,
                "原始 XML 有未保存的修改。是否放弃这些修改？", "未保存的 XML", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        private void Filter()
        {
            if (!ConfirmDiscard()) return;
            originalText = null;
            string category = categories.SelectedItem as string ?? "全部";
            string query = search.Text.Trim();
            entries.ItemsSource = workspace.Entries.Where(entry => (category == "全部" || entry.Category == category)
                && (query == "" || (entry.Id + " " + entry.Name + " " + entry.Source + " " + entry.Details).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
        }

        private void SelectEntry()
        {
            if (restoringSelection) return;
            var entry = entries.SelectedItem as DM.ExternalModEntry;
            if (!ConfirmDiscard())
            {
                restoringSelection = true;
                entries.SelectedItem = selectedEntry;
                restoringSelection = false;
                return;
            }
            selectedEntry = entry;
            source.Text = ""; selectedPath = null; originalBytes = null; originalText = null;
            if (entry == null) { details.Text = workspace.Summary; UpdateAccess(); return; }
            details.Text = "分类：" + entry.Category + "　ID：" + entry.Id + "　语言：" + entry.Language
                + "\n名称：" + entry.Name + "\n源文件：" + entry.Source + "\n\n" + entry.Details;
            if (entry.Xml != null)
            {
                try
                {
                    selectedPath = entry.Source;
                    originalBytes = File.ReadAllBytes(Path.Combine(workspace.Root, selectedPath));
                    originalText = DM.ExternalModWorkspace.ReadSource(originalBytes);
                    source.Text = originalText;
                }
                catch (Exception ex) { details.Text += "\n读取源文件失败：" + ex.Message; selectedPath = null; }
            }
            else source.Text = "这是已编译 DLL。仅提供类型、方法及约定 ID；没有可编辑的代码块工程。";
            UpdateAccess();
        }

        private void UpdateAccess()
        {
            bool readOnly = DM.WorkspaceAccess.IsReadOnly;
            edit.IsEnabled = readOnly;
            source.IsReadOnly = readOnly || selectedPath == null;
            save.IsEnabled = !readOnly && selectedPath != null;
            status.Text = (!DM.WorkspaceAccess.IsExternal ? "游戏 Mods / 本地工程：普通编辑模式。" : readOnly
                ? "只读模式：浏览不会保存或生成文件。" : "本次工作空间会话已允许修改；切换或重新打开工作空间后恢复只读。")
                + "　外部 DLL 无法还原为代码块；读取警告见概览。\n" + workspace.Root;
        }

        private void SaveSource()
        {
            if (selectedPath == null) return;
            try
            {
                workspace.SaveXml(selectedPath, originalBytes, source.Text);
                originalBytes = File.ReadAllBytes(Path.Combine(workspace.Root, selectedPath));
                originalText = DM.ExternalModWorkspace.ReadSource(originalBytes);
                source.Text = originalText;
                status.Text = "已保存并保留上一次备份：" + Tools.AtomicFile.GetBackupPath(Path.Combine(workspace.Root, selectedPath))
                    + "\n关闭浏览页后重新扫描，以更新列表和调用信息。";
            }
            catch (Exception ex) { Tools.MessageBoxTools.ShowErrorMessageBox(ex, "未保存 XML"); }
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
        }
    }
}
