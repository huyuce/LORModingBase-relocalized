using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace LORModingBase
{
    /// <summary>
    /// App.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            System.IO.Directory.CreateDirectory(DS.PROGRAM_PATHS.USER_DATA_DIRECTORY);
            Environment.CurrentDirectory = DS.PROGRAM_PATHS.APPLICATION_DIRECTORY;
            base.OnStartup(e);
        }
    }
}
