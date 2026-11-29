param(
    [string]$ApplicationPath=(Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'),
    [string]$OutputDirectory=(Join-Path $PSScriptRoot '..\outputs\regression\visual-import-20261130')
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$repo=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$ApplicationPath=[IO.Path]::GetFullPath($ApplicationPath);$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
Add-Type @'
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
public static class VisualImportDialogProbe {
    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int count);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
    public static bool Answer(int response) {
        IntPtr h=GetActiveWindow();uint pid;GetWindowThreadProcessId(h,out pid);
        var title=new StringBuilder(256);GetWindowText(h,title,256);
        if(pid!=(uint)Process.GetCurrentProcess().Id || title.ToString()!="外部模组修改警告")return false;
        SendMessage(h,0x111,new IntPtr(response),IntPtr.Zero);return true;
    }
}
'@
$app=[Reflection.Assembly]::LoadFrom($ApplicationPath);[Windows.Application]::ResourceAssembly=$app
$static=[Reflection.BindingFlags]'Public,NonPublic,Static';$instance=[Reflection.BindingFlags]'Public,NonPublic,Instance'
$passed=0
function Check([bool]$Ok,[string]$Message){if(!$Ok){throw ('FAIL: '+$Message)};$script:passed++;Write-Output ('PASS: '+$Message)}
function Get-Library([string]$Type,[string]$Name){$t=$app.GetType('LORModingBase.'+$Type,$true);$f=$t.GetField($Name,$static);if($f){return ,$f.GetValue($null)};return ,$t.GetProperty($Name,$static).GetValue($null,$null)}
function Set-Library([string]$Type,[string]$Name,$Value){$app.GetType('LORModingBase.'+$Type,$true).GetField($Name,$static).SetValue($null,$Value)}
function Invoke-Library([string]$Type,[string]$Name,[object[]]$Arguments=@()){return ,$app.GetType('LORModingBase.'+$Type,$true).GetMethod($Name,$static).Invoke($null,$Arguments)}
function Click([string]$Name){$main.FindName($Name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
function Capture([string]$Name){
    $main.UpdateLayout();$main.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::Render)
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$main.ActualWidth,[int]$main.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($main)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream=[IO.File]::Create((Join-Path $OutputDirectory ($Name+'.png')));try{$encoder.Save($stream)}finally{$stream.Dispose()}
}
function Hash-Tree([string]$Root){$result=@{};Get-ChildItem -LiteralPath $Root -Recurse -File|ForEach-Object {$result[$_.FullName.Substring($Root.Length)]=(Get-FileHash -LiteralPath $_.FullName).Hash};return $result}
function Same-Tree($Before,$After){if($Before.Count-ne$After.Count){return $false};foreach($key in $Before.Keys){if($Before[$key]-ne$After[$key]){return $false}};return $true}
function Load-Workspace([string]$Path){Invoke-Library 'DM.WorkspaceAccess' 'Reset'|Out-Null;Set-Library 'DM.Config' 'CurrentWorkingDirectory' $Path;$main.ReloadCurrentWorkingSpaceAfterOptionChanged()}
foreach($entry in @(@('USER_DATA_DIRECTORY',$OutputDirectory),@('CONFIG',(Join-Path $OutputDirectory 'config.json')),@('DIC_EXPORT_DATAS',(Join-Path $OutputDirectory 'exports')),@('DEBUG_TEST',(Join-Path $OutputDirectory 'debug.txt')))){Set-Library 'DS.PROGRAM_PATHS' $entry[0] $entry[1]}
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'config.json'),(@{LORFolderPath='G:\SteamLibrary\steamapps\common\Library Of Ruina';isFirstLaunch=$false;localizeOption='cn';isDirectBaseModeExport=$false}|ConvertTo-Json))
$application=[Activator]::CreateInstance($app.GetType('LORModingBase.App'));$application.InitializeComponent()
[Windows.Application].GetField('_startupUri',$instance).SetValue($application,$null);$application.ShutdownMode='OnExplicitShutdown'
$main=[Activator]::CreateInstance($app.GetType('LORModingBase.MainWindow'));$application.MainWindow=$main
$main.ShowInTaskbar=$false;$main.WindowStartupLocation='Manual';$main.Left=-10000;$main.Top=-10000;$main.Width=1500;$main.Height=800;$main.Show()
try {
    $configuration=Get-Library 'DM.Config' 'config';$actualGame=$configuration.LORFolderPath
    $library=Join-Path $OutputDirectory ('library-'+[Guid]::NewGuid().ToString('N'))
    $fakeGame=Join-Path $library 'steamapps\common\Library Of Ruina'
    $workshop=Join-Path $library 'steamapps\workshop\content\1256670'
    [IO.Directory]::CreateDirectory($fakeGame)|Out-Null;[IO.Directory]::CreateDirectory($workshop)|Out-Null
    Check ((Invoke-Library 'DM.Config' 'DetectWorkshopModDirectory' @([string]$fakeGame))-eq$workshop) 'Workshop discovery follows the actual Steam library, including custom library folder names'
    Check ((Get-Library 'DM.Config' 'WorkshopModDirectory')-eq'G:\SteamLibrary\steamapps\workshop\content\1256670') 'The confirmed real game directory resolves its installed Workshop root'
    $configuration.LORFolderPath=$fakeGame
    $native=Join-Path $fakeGame 'LibraryOfRuina_Data\Mods\copied'
    $external=Join-Path $workshop '123456'
    Check (!(Invoke-Library 'DM.WorkspaceAccess' 'IsExternalFolder' @([string]$native))) 'A mod below the configured game Mods directory uses normal editing without a marker'
    Check (Invoke-Library 'DM.WorkspaceAccess' 'IsExternalFolder' @([string]($native.Replace('\Mods\','\ModsBackup\')))) 'ModsBackup is not mistaken for the game Mods directory'
    [IO.Directory]::CreateDirectory($external)|Out-Null
    [IO.File]::WriteAllText((Join-Path $external '.lormodingbase-workspace'),$external)
    Check (Invoke-Library 'DM.WorkspaceAccess' 'IsExternalFolder' @([string]$external)) 'Workshop location always takes precedence over an editor marker'
    foreach($file in Get-ChildItem (Join-Path $repo 'workshop\ModSample') -Recurse -File|Where-Object {$_.Extension-in'.xml','.txt','.dll'}){
        $relative=$file.FullName.Substring((Join-Path $repo 'workshop\ModSample').Length+1);$target=Join-Path $external $relative
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null;[IO.File]::Copy($file.FullName,$target)
    }
    $cardPath=Join-Path $external 'Data\CardInfo.xml'
    [xml]$cardDoc=[IO.File]::ReadAllText($cardPath)
    $cardDoc.DocumentElement.PrependChild($cardDoc.CreateComment('保留根注释'))|Out-Null
    $firstCard=$cardDoc.DocumentElement.SelectSingleNode('Card');$firstCard.SetAttribute('ForeignAttribute','keep')
    $extra=$cardDoc.CreateElement('ForeignExtension');$extra.SetAttribute('key','value');$extra.InnerText='保留自定义内容';$firstCard.AppendChild($extra)|Out-Null
    $firstCard.SelectSingleNode('Spec').SetAttribute('ForeignSpec','keep')
    $firstCard.SelectSingleNode('BehaviourList/Behaviour').SetAttribute('ForeignDice','keep')
    $cardDoc.Save($cardPath)
    $deckPath=Join-Path $external 'Data\Deck_Enemy.xml';[xml]$deckDoc=[IO.File]::ReadAllText($deckPath)
    $deckCards=$deckDoc.SelectNodes('/DeckXmlRoot/Deck/Card');$deckCards[0].SetAttribute('Pid','@origin');$deckCards[0].SetAttribute('keepSlot','origin')
    $deckCards[1].SetAttribute('Pid','projmoon.sample');$deckCards[1].SetAttribute('keepSlot','local');$deckDoc.Save($deckPath)
    $secondary=Join-Path $external 'Data\renamed-combat-pages.txt'
    [IO.File]::WriteAllText($secondary,'<DiceCardXmlRoot><Card ID="999"><Name>Untouched split file</Name><Spec Range="Near" Cost="1"/><Rarity>Common</Rarity><CustomNode keep="yes"/></Card></DiceCardXmlRoot>')
    $passivePath=Join-Path $external 'Data\PassiveList.xml'
    [IO.File]::WriteAllText($passivePath,'<PassiveXmlRoot><!--keep passive--><Passive ID="901"><Name>Passive data</Name><Rarity>Rare</Rarity><Cost>2</Cost><Script>external_probe</Script><UnknownPassive flag="keep"/></Passive></PassiveXmlRoot>')
    foreach($pair in @(@('cn','中文被动','中文效果'),@('en','English passive','English effect'))){
        $path=Join-Path $external ('Assemblies\Localize\'+$pair[0]+'\CustomFolder\passive.xml');[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))|Out-Null
        [IO.File]::WriteAllText($path,('<PassiveDescRoot><PassiveDesc ID="901"><Name>'+$pair[1]+'</Name><Desc>'+$pair[2]+'</Desc><UnknownText>keep</UnknownText></PassiveDesc></PassiveDescRoot>'))
    }
    $before=Hash-Tree $external
    Load-Workspace $external
    foreach($pair in @(@('SplCriticalPage','EditCriticalPage'),@('SplCards','EditCard'),@('SplStages','EditStage'),@('SplDecks','EditDeck'),@('SqlPassives','EditPassive'))){
        $panel=$main.FindName($pair[0]);Check ($panel.Children.Count-gt0-and@($panel.Children|Where-Object {$_.GetType().Name-eq$pair[1]}).Count-eq$panel.Children.Count) ('Original visual controls render '+$pair[1])
    }
    Check (Same-Tree $before (Hash-Tree $external)) 'Rendering original visual forms does not change any mod files'
    Click 'BtnCards';$card=$main.FindName('SplCards').Children[0]
    Check ($card.FindName('TbxCost').IsReadOnly -and !$card.FindName('BtnRarity_Rare').IsEnabled) 'Workshop fields and mutation buttons start read-only'
    Check ([Windows.Controls.ToolTipService]::GetShowOnDisabled($card.FindName('BtnCardEffect'))) 'Read-only effect tooltips remain available'
    $readOnlyDice=$card.FindName('SqlDices').Children[0]
    foreach($handler in @('TbxMotion_PreviewMouseLeftButtonDown','TbxEffectRes_PreviewMouseLeftButtonDown','TbxActionScript_PreviewMouseLeftButtonDown','HandlyInputToTextBox')){
        $mouse=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
        $mouse.RoutedEvent=[Windows.Input.Mouse]::PreviewMouseDownEvent
        $readOnlyDice.GetType().GetMethod($handler,$instance).Invoke($readOnlyDice,@($readOnlyDice.FindName('TbxMotion'),$mouse))|Out-Null
        Check $mouse.Handled ('Read-only picker cannot open a mutation dialog: '+$handler)
    }
    Check ($main.FindName('GrdCards').Visibility-eq'Visible') 'The combat-page menu opens the original panel directly'
    Check ($main.FindName('SplDecks').Children[0].FindName('LbxCards').Items[1].Contains('CombatPage_1')) 'Deck entries resolve local mod cards even when IDs overlap the base game'
    Capture 'workshop-combat-readonly'
    # 只回答本测试进程自己的确认窗口，验证主界面的真实授权入口。
    $timer=[Windows.Threading.DispatcherTimer]::new();$timer.Interval=[TimeSpan]::FromMilliseconds(100);$script:response=7
    $timer.Add_Tick({if([VisualImportDialogProbe]::Answer($script:response)){$timer.Stop()}});$timer.Start();Click 'BtnEnableWorkspaceEditing'
    Check ((Get-Library 'DM.WorkspaceAccess' 'IsReadOnly')-and$card.FindName('TbxCost').IsReadOnly) 'Rejecting the main-window warning keeps the original visual form locked'
    $script:response=6;$timer.Start();Click 'BtnEnableWorkspaceEditing'
    Check (!$card.FindName('TbxCost').IsReadOnly -and $card.FindName('TbxCardUniqueID').IsReadOnly) 'Confirmed access unlocks supported fields while protecting cross-reference IDs'
    Check (!$main.FindName('BtnAddCard').IsEnabled -and !$main.FindName('SqlPassives').Children[0].FindName('BtnMakeDLL').IsEnabled) 'Workshop editing keeps record creation and opaque DLL generation protected'
    $secondaryHash=(Get-FileHash -LiteralPath $secondary).Hash
    $card.FindName('TbxCost').Text='7';$main.UpdateDebugInfo()
    [xml]$saved=[IO.File]::ReadAllText($cardPath)
    Check ($saved.SelectSingleNode('/DiceCardXmlRoot/Card[1]/Spec').GetAttribute('Cost')-eq'7') 'Visual cost edits reach the original custom source file'
    Check ($saved.SelectSingleNode('/DiceCardXmlRoot/Card[1]').GetAttribute('ForeignAttribute')-eq'keep' -and $saved.SelectSingleNode('/DiceCardXmlRoot/Card[1]/Spec').GetAttribute('ForeignSpec')-eq'keep') 'Unknown root-entry and spec attributes survive visual editing'
    Check ($saved.SelectSingleNode('/DiceCardXmlRoot/Card[1]/ForeignExtension').InnerText-eq'保留自定义内容' -and $saved.SelectSingleNode('/DiceCardXmlRoot/comment()').Value-eq'保留根注释') 'Unknown child nodes and original comments survive'
    Check ((Get-FileHash -LiteralPath $secondary).Hash-eq$secondaryHash) 'An unedited split source stays byte-for-byte unchanged'
    $dice=$card.FindName('SqlDices').Children[0];$dice.FindName('TbxMinDice_Min').Text='8';$main.UpdateDebugInfo()
    [xml]$saved=[IO.File]::ReadAllText($cardPath)
    Check ($saved.SelectSingleNode('/DiceCardXmlRoot/Card[1]/BehaviourList/Behaviour').GetAttribute('Min')-eq'8' -and $saved.SelectSingleNode('/DiceCardXmlRoot/Card[1]/BehaviourList/Behaviour').GetAttribute('ForeignDice')-eq'keep') 'Nested dice edits preserve unrecognized dice attributes'
    Click 'BtnDecks';$deck=$main.FindName('SplDecks').Children[0];$deck.FindName('LbxCards').SelectedIndex=1
    $deck.FindName('BtnDeleteDeck').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));$main.UpdateDebugInfo()
    [xml]$deckSaved=[IO.File]::ReadAllText($deckPath)
    Check ($deckSaved.SelectSingleNode('/DeckXmlRoot/Deck/Card[@keepSlot="origin"]').GetAttribute('Pid')-eq'@origin'-and$null-eq$deckSaved.SelectSingleNode('/DeckXmlRoot/Deck/Card[@keepSlot="local"]')) 'Deleting a selected deck slot distinguishes equal IDs from different packages and preserves the other slot'
    Click 'BtnStages';$stage=$main.FindName('SplStages').Children[0];$stage.FindName('TbxStageName').Text='改名的接待';$main.UpdateDebugInfo()
    [xml]$savedStage=[IO.File]::ReadAllText((Join-Path $external 'Data\StageInfo.xml'))
    Check ($savedStage.StageXmlRoot.Stage.Name-eq'改名的接待' -and $savedStage.StageXmlRoot.Stage.Wave.Count-ne0) 'The reception form edits names while retaining waves and invitation data'
    Capture 'workshop-reception-edited'
    Click 'BtnPassive';$passive=$main.FindName('SqlPassives').Children[0]
    Check ($passive.FindName('TbxPassiveName').Text-eq'中文被动') 'Nonstandard localization filenames display in the original passive form'
    $passive.FindName('TbxPassiveDes').Text='修改中文效果';$main.UpdateDebugInfo()
    $cn=Join-Path $external 'Assemblies\Localize\cn\CustomFolder\passive.xml';$en=Join-Path $external 'Assemblies\Localize\en\CustomFolder\passive.xml'
    Check ([IO.File]::ReadAllText($cn).Contains('修改中文效果') -and [IO.File]::ReadAllText($cn).Contains('<UnknownText>keep</UnknownText>')) 'Visual localization edits preserve unknown localized fields'
    Click 'BtnPassiveModeEn';$passive=$main.FindName('SqlPassives').Children[0]
    Check ($passive.FindName('TbxPassiveName').Text-eq'English passive') 'Language switching finds external localization by content instead of a fixed filename'
    $passive.FindName('TbxPassiveDes').Text='Edited English effect';$main.UpdateDebugInfo()
    Check ([IO.File]::ReadAllText($cn).Contains('修改中文效果')-and[IO.File]::ReadAllText($en).Contains('Edited English effect')) 'Editing English preserves the separate Chinese localization'
    Check ($main.FindName('LbxTextEditor').SelectedItem-eq'Assemblies\Localize\en\CustomFolder\passive.xml' -and $main.FindName('TbxTextEditor').Text.Contains('Edited English effect')) 'The source preview follows the actual custom localization file after language switching'
    Capture 'workshop-passive-en'
    $dllsBefore=@{};Get-ChildItem $external -Filter '*.dll' -Recurse|ForEach-Object {$dllsBefore[$_.FullName]=$before[$_.FullName.Substring($external.Length)]}
    foreach($path in $dllsBefore.Keys){Check ((Get-FileHash -LiteralPath $path).Hash-eq$dllsBefore[$path]) ('Visual saves retain opaque DLL '+[IO.Path]::GetFileName($path))}
    Check ([IO.File]::Exists((Join-Path $external 'Source\EditorBackups\Data\CardInfo.xml.bak'))) 'Visual edits keep recoverable backups outside game data directories'
    # 同一份非标准工程复制到 Mods，普通编辑权限不依赖任何编辑器标记。
    [IO.Directory]::CreateDirectory($native)|Out-Null
    foreach($file in Get-ChildItem $external -Recurse -File|Where-Object {$_.FullName-notmatch'EditorBackups' -and $_.Name-ne'.lormodingbase-workspace'}){
        $target=Join-Path $native $file.FullName.Substring($external.Length+1);[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null;[IO.File]::Copy($file.FullName,$target)
    }
    $beforeNative=Hash-Tree $native;Load-Workspace $native
    Check (!(Get-Library 'DM.WorkspaceAccess' 'IsReadOnly') -and !(Get-Library 'DM.WorkspaceAccess' 'IsExternal')) 'Copied game Mods workspaces enter normal editing automatically'
    Check (Same-Tree $beforeNative (Hash-Tree $native)) 'Opening a normal Mods workspace also avoids implicit normalization writes'
    $opaque=Get-ChildItem $native -Recurse -File -Filter '*.dll'|Where-Object {$_.Directory.Name-eq'Assemblies'}|Select-Object -First 1
    if($opaque){
        [object[]]$compileArgs=@('public class Replacement {}',[string]$opaque.BaseName,$null)
        $compiled=$app.GetType('LORModingBase.DLLEditor.CompileDLL').GetMethod('TryCompile',$static).Invoke($null,$compileArgs)
        Check (!$compiled-and$compileArgs[2].Contains('没有对应的代码块工程')) 'Normal Mods mode cannot overwrite an imported opaque DLL without its original project'
    }
    Click 'BtnCards';$card=$main.FindName('SplCards').Children[0];$card.FindName('TbxCost').Text='9';$main.UpdateDebugInfo()
    [xml]$normalSaved=[IO.File]::ReadAllText((Join-Path $native 'Data\CardInfo.xml'))
    Check ($normalSaved.SelectSingleNode('/DiceCardXmlRoot/Card[1]/Spec').GetAttribute('Cost')-eq'9' -and $normalSaved.SelectSingleNode('/DiceCardXmlRoot/Card[1]/ForeignExtension').InnerText-eq'保留自定义内容') 'Normal mode retains compatibility mapping and unknown fields'
    Load-Workspace $external
    Check (Get-Library 'DM.WorkspaceAccess' 'IsReadOnly') 'Returning to Workshop restores read-only access'
    Check ($main.FindName('SplCards').Children[0].FindName('TbxCost').IsReadOnly) 'Returning Workshop visual controls are locked again'
    $configuration.LORFolderPath=$actualGame
    $coverage=@()
    foreach($modPath in @((Join-Path $repo 'workshop\马蒂亚斯'),(Join-Path $repo 'workshop\bookhunter'),(Join-Path $repo 'workshop\Leonard'),'G:\SteamLibrary\steamapps\workshop\content\1256670\2781298706')){
        $before=Hash-Tree $modPath;$watch=[Diagnostics.Stopwatch]::StartNew();Load-Workspace $modPath;$watch.Stop()
        $panels=@('SplCriticalPage','SplCards','SplStages','SplDecks','SqlPassives');$counts=@()
        foreach($panelName in $panels){$panel=$main.FindName($panelName);$good=@($panel.Children|Where-Object {$_-is[Windows.Controls.UserControl]}).Count;$counts+=@{Panel=$panelName;Visual=$good;Total=$panel.Children.Count};Check ($good-eq$panel.Children.Count) ('Real mod original controls render '+[IO.Path]::GetFileName($modPath)+'/'+$panelName)}
        Check (Same-Tree $before (Hash-Tree $modPath)) ('Real visual browsing changes no files: '+[IO.Path]::GetFileName($modPath))
        $coverage+=@{Mod=$modPath;Seconds=$watch.Elapsed.TotalSeconds;Panels=$counts;Warnings=@((Get-Library 'DM.ExternalModWorkspace' 'Current').Warnings)}
    }
    [IO.File]::WriteAllText((Join-Path $OutputDirectory 'visual-coverage.json'),($coverage|ConvertTo-Json -Depth 8))
    Capture 'real-mod-visual'
    Write-Output ('PASS COUNT: '+$passed)
} finally {$main.Close();$application.Shutdown()}
