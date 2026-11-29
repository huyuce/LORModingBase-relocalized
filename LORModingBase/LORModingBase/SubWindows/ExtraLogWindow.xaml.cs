using System;
using System.Linq;
using System.Threading;
using System.Windows;

namespace LORModingBase.SubWindows
{
    /// <summary>
    /// ExtraLogWindow.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class ExtraLogWindow : Window
    {
        bool threadContinue = true;

        public ExtraLogWindow()
        {
            InitializeComponent();
            this.Owner = Application.Current.MainWindow;
            Tools.WindowControls.LocalizeWindowControls(this, DM.LANGUAGE_FILE_NAME.ETC);

            Tools.ThreadTools.MakeSTAThreadAndStart(() =>
            {
                while(threadContinue)
                {
                    try
                    {
                        string INFO_LOG = Tools.GameLog.ReadTail(Tools.GameLog.PlayerLogPath);
                        Tools.ThreadTools.ExecuteSafeUIUpdate(() =>
                        {
                            TbxLogInfo.Text = INFO_LOG;
                        });
                    }
                    catch
                    {

                    }

                    try
                    {
                        string ERROR_LOG = string.Join("\n", Tools.GameLog.ReadTail(Tools.GameLog.PlayerLogPath).Split('\n')
                            .Where(line => line.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0
                                || line.IndexOf("exception", StringComparison.OrdinalIgnoreCase) >= 0));
                        Tools.ThreadTools.ExecuteSafeUIUpdate(() =>
                        {
                            TbxLogError.Text = ERROR_LOG;
                        });
                    }
                    catch
                    {

                    }

                    Thread.Sleep(3000);
                }
            });
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            threadContinue = false;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
