using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Newtonsoft.Json;

namespace LORModingBase.SubWindows
{
    public partial class Global_MapPositionPicker : Window
    {
        // 横纵坐标、原版图标和自定义图标使用相同的缩放比例。
        private const double MAP_SCALE = 0.2;
        private readonly StoryMapData mapData;
        private readonly Action<string> afterSelect;
        private readonly Action<string> afterIconSelect;
        private double selectedX;
        private double selectedY;
        private string iconPath;

        public Global_MapPositionPicker(Action<string> afterSelect) : this(afterSelect, "", "", null) { }

        public Global_MapPositionPicker(Action<string> afterSelect, string position, string iconPath, Action<string> afterIconSelect)
        {
            InitializeComponent();
            Owner = Application.Current.MainWindow;
            this.afterSelect = afterSelect;
            this.afterIconSelect = afterIconSelect;
            mapData = JsonConvert.DeserializeObject<StoryMapData>(File.ReadAllText(System.IO.Path.Combine(DS.PROGRAM_RESOURCE_PATHS.DIC_RESOURCE, "StoryMap", "Coordinates.json")));
            MapCanvas.Width = (mapData.XMax - mapData.XMin) * MAP_SCALE;
            MapCanvas.Height = (mapData.YMax - mapData.YMin) * MAP_SCALE;
            DrawReferences();
            string[] parts = (position ?? "").Split(',');
            selectedX = 0;
            selectedY = 5556;
            double x, y;
            if (parts.Length == 2 && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
            {
                selectedX = x;
                selectedY = y;
            }
            SetIcon(iconPath);
            UpdateIndicator();
            Loaded += (sender, e) => MapScroll.ScrollToVerticalOffset(CanvasY(selectedY) - MapScroll.ViewportHeight / 2);
        }

        private double CanvasX(double x) { return (x - mapData.XMin) * MAP_SCALE; }
        private double CanvasY(double y) { return (mapData.YMax - y) * MAP_SCALE; }

        private void DrawReferences()
        {
            foreach (StoryMapNode chapter in mapData.Chapters)
            {
                double y = CanvasY(chapter.Y + chapter.Layers[0].Y);
                ReferenceCanvas.Children.Add(new Line { X1 = 0, X2 = MapCanvas.Width, Y1 = y, Y2 = y, Stroke = Brushes.DarkGoldenrod, Opacity = 0.5 });
                ReferenceCanvas.Children.Add(At(new TextBlock { Text = chapter.Name, Foreground = Brushes.Wheat, FontSize = 12 }, CanvasX(80), y - 8));
                CbxChapter.Items.Add(chapter.Name);
                DrawNode(chapter);
            }
            foreach (StoryMapNode node in mapData.Nodes) DrawNode(node);
        }

        private void DrawNode(StoryMapNode node)
        {
            foreach (StoryMapLayer layer in node.Layers)
            {
                if (!layer.Image.EndsWith("-Icon.png", StringComparison.OrdinalIgnoreCase)) continue;
                Image image = new Image { Source = LoadImage(System.IO.Path.Combine(DS.PROGRAM_RESOURCE_PATHS.DIC_RESOURCE, "StoryMap", layer.Image)),
                    Width = layer.Width * MAP_SCALE, Height = layer.Height * MAP_SCALE, Stretch = Stretch.Fill };
                ReferenceCanvas.Children.Add(At(image, CanvasX(node.X + layer.X) - image.Width / 2, CanvasY(node.Y + layer.Y) - image.Height / 2));
            }
        }

        private static T At<T>(T element, double x, double y) where T : UIElement
        {
            Canvas.SetLeft(element, x); Canvas.SetTop(element, y);
            return element;
        }

        private static BitmapImage LoadImage(string path)
        {
            BitmapImage image = new BitmapImage();
            image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(System.IO.Path.GetFullPath(path));
            image.EndInit(); image.Freeze();
            return image;
        }

        private void SetIcon(string path)
        {
            iconPath = path ?? "";
            string absolute = System.IO.Path.Combine(DM.Config.CurrentWorkingDirectory, iconPath);
            SelectedIcon.Source = File.Exists(absolute) ? LoadImage(absolute) : null;
            LblIcon.Text = SelectedIcon.Source == null ? "尚未选择图标" : iconPath;
            LblIcon.ToolTip = iconPath;
        }

        private void ImportIcon(string source)
        {
            // 先验证图片，再复制到模组资源目录，避免覆盖用户已有的同名资源。
            LoadImage(source);
            string directory = System.IO.Path.Combine(DM.Config.CurrentWorkingDirectory, "Resource", "StoryIcons");
            Directory.CreateDirectory(directory);
            string destination = System.IO.Path.Combine(directory, System.IO.Path.GetFileName(source));
            if (!string.Equals(System.IO.Path.GetFullPath(source), destination, StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 1; File.Exists(destination); i++)
                    destination = System.IO.Path.Combine(directory, System.IO.Path.GetFileNameWithoutExtension(source) + "_" + i + System.IO.Path.GetExtension(source));
                File.Copy(source, destination);
            }
            SetIcon("Resource/StoryIcons/" + System.IO.Path.GetFileName(destination));
            UpdateIndicator();
        }

        private void BtnImportIcon_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(DM.Config.CurrentWorkingDirectory))
            {
                MessageBox.Show(this, "请先创建或打开一个模组工程。", "导入图标"); return;
            }
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "图标图片 (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
            if (dialog.ShowDialog(this) != true) return;
            try { ImportIcon(dialog.FileName); }
            catch (Exception ex) { MessageBox.Show(this, "无法导入图标：" + ex.Message, "导入图标"); }
        }

        private void CbxChapter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (mapData != null && CbxChapter.SelectedIndex >= 0)
                MapScroll.ScrollToVerticalOffset(CanvasY(mapData.Chapters[CbxChapter.SelectedIndex].Y) - MapScroll.ViewportHeight + 100);
        }

        private void MapCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var pos = e.GetPosition(MapCanvas); UpdateSelection(pos.X, pos.Y);
        }

        private void MapCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                var pos = e.GetPosition(MapCanvas); UpdateSelection(pos.X, pos.Y);
            }
        }

        private void UpdateSelection(double x, double y)
        {
            selectedX = Math.Round(mapData.XMin + Math.Max(0, Math.Min(MapCanvas.Width, x)) / MAP_SCALE - mapData.CustomIconOffsetX);
            selectedY = Math.Round(mapData.YMax - Math.Max(0, Math.Min(MapCanvas.Height, y)) / MAP_SCALE - mapData.CustomIconOffsetY);
            UpdateIndicator();
        }

        private void UpdateIndicator()
        {
            double x = CanvasX(selectedX + mapData.CustomIconOffsetX), y = CanvasY(selectedY + mapData.CustomIconOffsetY);
            double size = mapData.CustomIconMaxSize * MAP_SCALE;
            At(SelectIndicator, x - size / 2, y - size / 2); SelectIndicator.Width = SelectIndicator.Height = size;
            At(SelectedIcon, x - size / 2, y - size / 2); SelectedIcon.Width = SelectedIcon.Height = size;
            CrossH.X1 = 0; CrossH.X2 = MapCanvas.Width; CrossH.Y1 = CrossH.Y2 = y;
            CrossV.Y1 = 0; CrossV.Y2 = MapCanvas.Height; CrossV.X1 = CrossV.X2 = x;
            LblPos.Text = string.Format(CultureInfo.InvariantCulture, "节点坐标  X: {0}   Y: {1}    ·    地图比例 20%", selectedX, selectedY);
        }

        private void BtnOK_Click(object sender, RoutedEventArgs e)
        {
            afterSelect?.Invoke(string.Format(CultureInfo.InvariantCulture, "{0},{1}", selectedX, selectedY));
            if (SelectedIcon.Source != null) afterIconSelect?.Invoke(iconPath);
            Close();
        }

        private class StoryMapData
        {
            public double XMin { get; set; }
            public double XMax { get; set; }
            public double YMin { get; set; }
            public double YMax { get; set; }
            public double CustomIconOffsetX { get; set; }
            public double CustomIconOffsetY { get; set; }
            public double CustomIconMaxSize { get; set; }
            public List<StoryMapNode> Nodes { get; set; }
            public List<StoryMapNode> Chapters { get; set; }
        }
        private class StoryMapNode
        {
            public string Name { get; set; }
            public double X { get; set; }
            public double Y { get; set; }
            public List<StoryMapLayer> Layers { get; set; }
        }
        private class StoryMapLayer
        {
            public string Image { get; set; }
            public double X { get; set; }
            public double Y { get; set; }
            public double Width { get; set; }
            public double Height { get; set; }
        }
    }
}
