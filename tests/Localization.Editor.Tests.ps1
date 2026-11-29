param(
    [string]$ApplicationPath=(Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'),
    [string]$OutputDirectory=(Join-Path $PSScriptRoot '..\outputs\regression\localization-20261129\editor-ui')
)
$ErrorActionPreference='Stop'
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$assembly=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($ApplicationPath))
[Windows.Application]::ResourceAssembly=$assembly
$static=[Reflection.BindingFlags]'Public,NonPublic,Static'
$instance=[Reflection.BindingFlags]'Public,NonPublic,Instance'
function Invoke-Editor([string]$Type,[string]$Method,[object[]]$Arguments=@()) {return ,$assembly.GetType('LORModingBase.'+$Type).GetMethod($Method,$static).Invoke($null,$Arguments)}
function Get-Editor([string]$Type,[string]$Field) {return ,$assembly.GetType('LORModingBase.'+$Type).GetField($Field,$static).GetValue($null)}
function Set-Editor([string]$Type,[string]$Field,$Value) {$assembly.GetType('LORModingBase.'+$Type).GetField($Field,$static).SetValue($null,$Value)}
$passed=0
function Check([bool]$Condition,[string]$Description) {if(!$Condition){throw ('FAIL: '+$Description)};$script:passed++;Write-Output ('PASS: '+$Description)}
function Capture([string]$Name) {
    $main.UpdateLayout();$main.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::Render)
    $image=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$main.ActualWidth,[int]$main.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $image.Render($main);$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
    $stream=[IO.File]::Create([IO.Path]::Combine($OutputDirectory,$Name+'.png'));try{$encoder.Save($stream)}finally{$stream.Dispose()}
}
foreach($entry in @(@('USER_DATA_DIRECTORY',$OutputDirectory),@('CONFIG',[IO.Path]::Combine($OutputDirectory,'config.json')),
    @('DIC_EXPORT_DATAS',[IO.Path]::Combine($OutputDirectory,'exports')),@('DEBUG_TEST',[IO.Path]::Combine($OutputDirectory,'debug.txt')))) {Set-Editor 'DS.PROGRAM_PATHS' $entry[0] ([string]$entry[1])}
$configuration=@{LORFolderPath='G:\SteamLibrary\steamapps\common\Library Of Ruina';DLLCompilerPath=[IO.Path]::Combine([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($ApplicationPath)),'compiler','csc.exe');isFirstLaunch=$false;localizeOption='cn';passiveTextMode='cn'}
[IO.File]::WriteAllText([IO.Path]::Combine($OutputDirectory,'config.json'),($configuration|ConvertTo-Json))
$application=[Activator]::CreateInstance($assembly.GetType('LORModingBase.App'));$application.InitializeComponent()
# The test constructs its own main window; prevent WPF startup from constructing a second one.
[Windows.Application].GetField('_startupUri',$instance).SetValue($application,$null)
$application.ShutdownMode=[Windows.ShutdownMode]::OnExplicitShutdown
$main=[Activator]::CreateInstance($assembly.GetType('LORModingBase.MainWindow'));$application.MainWindow=$main
$main.ShowInTaskbar=$false;$main.WindowStartupLocation=[Windows.WindowStartupLocation]::Manual;$main.Left=-10000;$main.Top=-10000;$main.Show()
try {
    $workspace=[IO.Path]::Combine($OutputDirectory,'mod')
    Invoke-Editor 'DM.Config' 'CreateModFolderStructure' @($workspace)|Out-Null
    Set-Editor 'DM.Config' 'CurrentWorkingDirectory' $workspace
    Invoke-Editor 'DM.Config' 'LoadExistingModFilesIntoEditData'|Out-Null
    Set-Editor 'DM.Config' 'IsLoadingWorkspace' $true
    $passive=Invoke-Editor 'DM.EditGameData_PassiveInfo' 'MakeNewPassiveListBase';$passive.attribute['ID']='930601'
    $staticPassives=Get-Editor 'DM.EditGameData_PassiveInfo' 'StaticPassiveList'
    $staticPassives.rootDataNode.subNodes.Clear();$staticPassives.rootDataNode.subNodes.Add($passive)
    $staticPassives.SaveNodeData([string](Invoke-Editor 'DM.Config' 'GetStaticPathToSave' @($staticPassives,$workspace,$false)))
    $texts=Get-Editor 'DM.EditGameData_PassiveInfo' 'LocalizedPassiveDesc'
    $texts.rootDataNode.subNodes.Clear()
    $texts.rootDataNode.subNodes.Add((Invoke-Editor 'DM.EditGameData_PassiveInfo' 'MakeNewPassiveDescBase' @('930601','中文被动','中文描述')))
    $cn=[string](Invoke-Editor 'DM.Config' 'GetPassiveDescTextPathToSave' @($workspace,$false));$texts.SaveNodeData($cn)
    Set-Editor 'DM.Config' 'IsLoadingWorkspace' $false
    $main.ReloadCurrentWorkingSpaceAfterOptionChanged()
    $main.FindName('BtnPassive').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Check ($cn -eq [IO.Path]::Combine($workspace,'Localize','cn','PassiveDesc','PassiveDesc.txt')) 'Passive export uses the root Localize directory'
    Capture 'passive-cn'
    $main.FindName('BtnPassiveModeEn').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $control=$main.FindName('SqlPassives').Children[0]
    Check ($control.FindName('TbxPassiveName').Text -eq '') 'A new English locale does not copy the Chinese name'
    $control.FindName('TbxPassiveName').Text='English Passive';$control.FindName('TbxPassiveDes').Text='English description'
    $main.UpdateDebugInfo()
    $en=[string](Invoke-Editor 'DM.Config' 'GetPassiveDescTextPathToSave' @($workspace,$false))
    Check ([IO.File]::ReadAllText($cn).Contains('中文被动') -and [IO.File]::ReadAllText($cn).Contains('中文描述')) 'Editing English preserves the Chinese file'
    Check ([IO.File]::ReadAllText($en).Contains('English Passive') -and ![IO.File]::ReadAllText($en).Contains('中文')) 'English file contains only its own translated text'
    $main.FindName('BtnPassiveModeCn').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Check ($main.FindName('SqlPassives').Children[0].FindName('TbxPassiveName').Text -eq '中文被动') 'Switching back restores the Chinese control text'
    $main.FindName('BtnPassiveModeEn').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Check ($main.FindName('SqlPassives').Children[0].FindName('TbxPassiveDes').Text -eq 'English description') 'Switching again restores the English control text'
    Capture 'passive-en'
    $config=Get-Editor 'DM.Config' 'config';$config.criticalPageTextMode='cn'
    $book=Invoke-Editor 'DM.EditGameData_BookInfos' 'MakeNewStaticEquipPageBase';$book.attribute['ID']='930202'
    (Get-Editor 'DM.EditGameData_BookInfos' 'StaticEquipPage').rootDataNode.subNodes.Add($book)
    $main.GetType().GetMethod('SaveCriticalPageData',$instance).Invoke($main,@())|Out-Null
    Check ($book.GetInnerTextByPath('TextId') -eq '930202') 'Localized core-page saving links its default TextId to its own ID'
    $book.SetXmlInfoByPath('TextId','123456')|Out-Null
    $main.GetType().GetMethod('SaveCriticalPageData',$instance).Invoke($main,@())|Out-Null
    Check ($book.GetInnerTextByPath('TextId') -eq '123456') 'An explicit custom core-page TextId is preserved'
    Check ([IO.File]::ReadAllText([IO.Path]::Combine($workspace,'BasemodConfig.xml')).Contains('<IgnoreLocalize>false</IgnoreLocalize>')) 'New workspaces explicitly enable BaseMod localization'
    Write-Output ('PASS COUNT: '+$script:passed)
} finally {$main.Close();$application.Shutdown()}
