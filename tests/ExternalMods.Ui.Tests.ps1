param(
    [string]$ApplicationPath=(Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'),
    [string]$OutputDirectory=(Join-Path $PSScriptRoot '..\outputs\regression\external-mods-ui-20261130')
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$ApplicationPath=[IO.Path]::GetFullPath($ApplicationPath)
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$app=[Reflection.Assembly]::LoadFrom($ApplicationPath)
[Windows.Application]::ResourceAssembly=$app
$static=[Reflection.BindingFlags]'Public,NonPublic,Static'
$instance=[Reflection.BindingFlags]'Public,NonPublic,Instance'
function Set-Library([string]$Type,[string]$Name,$Value){$app.GetType('LORModingBase.'+$Type).GetField($Name,$static).SetValue($null,$Value)}
function Get-Library([string]$Type,[string]$Name){$t=$app.GetType('LORModingBase.'+$Type);$f=$t.GetField($Name,$static);if($f){return ,$f.GetValue($null)};return ,$t.GetProperty($Name,$static).GetValue($null,$null)}
function Invoke-Library([string]$Type,[string]$Name,[object[]]$Arguments=@()){return ,$app.GetType('LORModingBase.'+$Type).GetMethod($Name,$static).Invoke($null,$Arguments)}
function Field($Object,[string]$Name){return ,$Object.GetType().GetField($Name,$instance).GetValue($Object)}
$passed=0
function Check([bool]$Condition,[string]$Message){if(!$Condition){throw ('FAIL: '+$Message)};$script:passed++;Write-Output ('PASS: '+$Message)}
function Capture($Window,[string]$Name){
    $Window.UpdateLayout();$Window.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::Render)
    $image=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$Window.ActualWidth,[int]$Window.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $image.Render($Window);$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
    $stream=[IO.File]::Create((Join-Path $OutputDirectory ($Name+'.png')));try{$encoder.Save($stream)}finally{$stream.Dispose()}
}
# 仅响应本测试进程自己创建的警告窗口，不接触用户打开的其他程序。
Add-Type @'
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
public static class ExternalModDialogProbe {
    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder text, int count);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, uint message, IntPtr w, IntPtr l);
    public static bool Answer(int answer) {
        IntPtr h=GetActiveWindow(); uint pid; GetWindowThreadProcessId(h,out pid);
        var title=new StringBuilder(256); GetWindowText(h,title,256);
        if(pid!=(uint)Process.GetCurrentProcess().Id || title.ToString()!="外部模组修改警告") return false;
        SendMessage(h,0x111,new IntPtr(answer),IntPtr.Zero); return true;
    }
}
'@
foreach($entry in @(@('USER_DATA_DIRECTORY',$OutputDirectory),@('CONFIG',(Join-Path $OutputDirectory 'config.json')),@('DIC_EXPORT_DATAS',(Join-Path $OutputDirectory 'exports')),@('DEBUG_TEST',(Join-Path $OutputDirectory 'debug.txt')))){Set-Library 'DS.PROGRAM_PATHS' $entry[0] $entry[1]}
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'config.json'),(@{LORFolderPath='G:\SteamLibrary\steamapps\common\Library Of Ruina';isFirstLaunch=$false;localizeOption='cn';isDirectBaseModeExport=$false}|ConvertTo-Json))
$application=[Activator]::CreateInstance($app.GetType('LORModingBase.App'));$application.InitializeComponent()
[Windows.Application].GetField('_startupUri',$instance).SetValue($application,$null)
$application.ShutdownMode=[Windows.ShutdownMode]::OnExplicitShutdown
$main=[Activator]::CreateInstance($app.GetType('LORModingBase.MainWindow'));$application.MainWindow=$main
$main.ShowInTaskbar=$false;$main.WindowStartupLocation='Manual';$main.Left=-10000;$main.Top=-10000;$main.Show()
$window=$null
try {
    $fixture=Join-Path $OutputDirectory ('fixture-'+[Guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory((Join-Path $fixture 'Data'))|Out-Null
    $path=Join-Path $fixture 'Data\foreign.xml'
    [IO.File]::WriteAllText($path,'<DiceCardXmlRoot><Card ID="101"><Name>外部书页 External card</Name><Script>unknown</Script><CustomField>keep</CustomField></Card></DiceCardXmlRoot>')
    $before=(Get-FileHash -LiteralPath $path).Hash
    Set-Library 'DM.Config' 'CurrentWorkingDirectory' $fixture
    $main.ReloadCurrentWorkingSpaceAfterOptionChanged()
    Check ($main.FindName('GrdExternalMod').Visibility-eq'Visible') 'External workspaces show the compatibility landing page'
    Check ($main.FindName('TbxTextEditor').IsReadOnly -and !$main.FindName('BtnReverseLoad').IsEnabled) 'The legacy text pane cannot write external data'
    $main.UpdateDebugInfo()
    Check ((Get-FileHash -LiteralPath $path).Hash-eq$before -and @(Get-ChildItem $fixture -Recurse -File).Count-eq1) 'Opening and automatic validation do not create files'
    Capture $main 'main-external'
    $window=$app.GetType('LORModingBase.SubWindows.ExternalModWindow').GetConstructor($instance,$null,[Type[]]@([string]),$null).Invoke([object[]]@('战斗书页'))
    $window.ShowInTaskbar=$false;$window.WindowStartupLocation='Manual';$window.Left=-10000;$window.Top=-10000;$window.Show()
    $grid=Field $window 'entries';$source=Field $window 'source';$save=Field $window 'save';$edit=Field $window 'edit';$details=Field $window 'details';$search=Field $window 'search'
    Check ($grid.Items.Count-eq1) 'The requested external category is selected'
    $grid.SelectedIndex=0
    Check ($source.IsReadOnly -and !$save.IsEnabled -and $source.Text.Contains('CustomField')) 'Raw source can be inspected but cannot be edited initially'
    Check ($details.Text.Contains('DiceCardSelfAbility_unknown') -and $details.Text.Contains('动态注册')) 'Unresolved script IDs retain a visible explanation'
    $search.Text='does-not-exist';Check ($grid.Items.Count-eq0) 'ID and name search filters external data'
    $search.Text='101';Check ($grid.Items.Count-eq1) 'Searching an ID restores its entry'
    $grid.SelectedIndex=0
    Capture $window 'external-readonly'
    $timer=[Windows.Threading.DispatcherTimer]::new();$timer.Interval=[TimeSpan]::FromMilliseconds(100)
    $script:response=7;$script:answered=$false
    $timer.Add_Tick({if([ExternalModDialogProbe]::Answer($script:response)){$script:answered=$true;$timer.Stop()}})
    $timer.Start()
    $accepted=Invoke-Library 'DM.WorkspaceAccess' 'RequestExternalEditing' @($window)
    Check ($script:answered-and!$accepted-and(Get-Library 'DM.WorkspaceAccess' 'IsReadOnly')) 'Rejecting the real modification warning preserves read-only access'
    $script:response=6;$script:answered=$false;$timer.Start()
    $edit.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Check ($script:answered-and!$source.IsReadOnly-and$save.IsEnabled) 'Accepting the real warning enables only raw XML editing'
    $source.Text=$source.Text.Replace('External card','Edited card')
    $save.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Check ([IO.File]::ReadAllText($path).Contains('Edited card') -and [IO.File]::ReadAllText($path).Contains('<CustomField>keep</CustomField>')) 'The UI save preserves author-specific fields'
    Capture $window 'external-edited'
    $window.Close();$window=$null
    Check (!(Get-Library 'DM.WorkspaceAccess' 'IsReadOnly')) 'Confirmed editing permission remains scoped to the current workspace session'
    $owned=Join-Path $OutputDirectory 'owned'
    Invoke-Library 'DM.Config' 'CreateModFolderStructure' @([string]$owned)|Out-Null
    [IO.File]::Delete((Join-Path $owned '.lormodingbase-workspace'))
    [IO.Directory]::CreateDirectory((Join-Path $owned 'SourceFiles'))|Out-Null
    [IO.File]::WriteAllText((Join-Path $owned 'SourceFiles\legacy.json'),'[{"type":"BASE","codes":"public class Legacy {}","subCodeBlocks":[]}]')
    Set-Library 'DM.Config' 'CurrentWorkingDirectory' $owned
    Invoke-Library 'DM.Config' 'LoadExistingModFilesIntoEditData'|Out-Null
    Check (Invoke-Library 'DM.WorkspaceAccess' 'HasLegacyEditorSource') 'Legacy recovery requires actual code-block source data'
    Check (Get-Library 'DM.WorkspaceAccess' 'IsReadOnly') 'Finding legacy sources does not silently unlock an external workspace'
    $window=$app.GetType('LORModingBase.SubWindows.ExternalModWindow').GetConstructor($instance,$null,[Type[]]@([string]),$null).Invoke([object[]]@('全部'))
    $window.ShowInTaskbar=$false;$window.WindowStartupLocation='Manual';$window.Left=-10000;$window.Top=-10000;$window.Show()
    Check ((Field $window 'restoreEditor').Visibility-eq'Visible') 'The recovery action is visible for a genuine legacy source layout'
    $script:response=7;$script:answered=$false;$timer.Start()
    $accepted=Invoke-Library 'DM.WorkspaceAccess' 'RequestLegacyEditorEditing' @($window)
    Check ($script:answered-and!$accepted-and(Get-Library 'DM.WorkspaceAccess' 'IsReadOnly')) 'Rejecting recovery keeps the old project read-only'
    $script:response=6;$script:answered=$false;$timer.Start()
    (Field $window 'restoreEditor').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $window=$null
    Check ($script:answered-and!(Get-Library 'DM.WorkspaceAccess' 'IsExternal')) 'Explicit legacy confirmation restores ownership without decompiling a DLL'
    $main.ReloadCurrentWorkingSpaceAfterOptionChanged()
    Check ($main.FindName('GrdExternalMod').Visibility-eq'Collapsed' -and $main.FindName('GrdCriticalPage').Visibility-eq'Visible' -and !$main.FindName('TbxTextEditor').IsReadOnly) 'Switching back restores the normal editor'
    Write-Output ('PASS COUNT: '+$passed)
} finally {if($window){$window.Close()};$main.Close();$application.Shutdown()}
