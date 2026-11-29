param(
    [string]$ApplicationPath=(Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'),
    [string]$OutputDirectory=(Join-Path $PSScriptRoot '..\outputs\regression\external-mods-20261130'),
    [string]$GameRoot='G:\SteamLibrary\steamapps\common\Library Of Ruina'
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$repo=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$ApplicationPath=[IO.Path]::GetFullPath($ApplicationPath)
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$app=[Reflection.Assembly]::LoadFrom($ApplicationPath)
[Windows.Application]::ResourceAssembly=$app
$static=[Reflection.BindingFlags]'Public,NonPublic,Static'
$instance=[Reflection.BindingFlags]'Public,NonPublic,Instance'
$passed=0
function Check([bool]$Condition,[string]$Message){if(!$Condition){throw ('FAIL: '+$Message)};$script:passed++;Write-Output ('PASS: '+$Message)}
function Get-Library([string]$Type,[string]$Name){$typeInfo=$app.GetType('LORModingBase.'+$Type,$true);$field=$typeInfo.GetField($Name,$static);if($field){return ,$field.GetValue($null)};return ,$typeInfo.GetProperty($Name,$static).GetValue($null,$null)}
function Set-Library([string]$Type,[string]$Name,$Value){$app.GetType('LORModingBase.'+$Type,$true).GetField($Name,$static).SetValue($null,$Value)}
function Invoke-Library([string]$Type,[string]$Name,[object[]]$Arguments=@()){return ,$app.GetType('LORModingBase.'+$Type,$true).GetMethod($Name,$static).Invoke($null,$Arguments)}
function Load-Mod([string]$Path){Set-Library 'DM.Config' 'CurrentWorkingDirectory' $Path;Invoke-Library 'DM.WorkspaceAccess' 'Reset'|Out-Null;Invoke-Library 'DM.Config' 'LoadExistingModFilesIntoEditData'|Out-Null;return ,(Get-Library 'DM.ExternalModWorkspace' 'Current')}
function Write-Xml([string]$Relative,[string]$Text){$path=Join-Path $fixture $Relative;[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))|Out-Null;[IO.File]::WriteAllText($path,$Text,[Text.UTF8Encoding]::new($false));return $path}
function Hash-Tree([string]$Root){$result=@{};Get-ChildItem -LiteralPath $Root -Recurse -File|ForEach-Object{$result[$_.FullName.Substring($Root.Length)]=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash};return $result}
function Same-Tree($Before,$After){if($Before.Count-ne$After.Count){return $false};foreach($key in $Before.Keys){if($Before[$key]-ne$After[$key]){return $false}};return $true}
foreach($entry in @(@('USER_DATA_DIRECTORY',$OutputDirectory),@('CONFIG',(Join-Path $OutputDirectory 'config.json')),@('DIC_EXPORT_DATAS',(Join-Path $OutputDirectory 'exports')),@('DEBUG_TEST',(Join-Path $OutputDirectory 'debug.txt')))){Set-Library 'DS.PROGRAM_PATHS' $entry[0] $entry[1]}
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'config.json'),(@{LORFolderPath=$GameRoot;isFirstLaunch=$false;localizeOption='cn';isDirectBaseModeExport=$false}|ConvertTo-Json))
Invoke-Library 'DM.Config' 'LoadData'|Out-Null
Invoke-Library 'DM.LocalizeCore' 'LoadAllDatas'|Out-Null
Invoke-Library 'DM.GameInfos' 'LoadAllDatas'|Out-Null
$fixture=Join-Path $OutputDirectory ('fixture-'+[Guid]::NewGuid().ToString('N'))
Write-Xml 'StageModInfo.xml' '<NormalInvitation xmlns="urn:fixture"><Workshop><ID>external.fixture</ID><Title>外部测试 External fixture</Title></Workshop><InvitationFile><CardInfo><Path>\奇怪目录\cards.txt</Path></CardInfo></InvitationFile></NormalInvitation>'|Out-Null
$cardPath=Write-Xml '奇怪目录\cards.txt' '<DiceCardXmlRoot xmlns="urn:fixture"><Card ID="101"><Name>Data name</Name><Script>probe</Script><BehaviourList><Behaviour Script="probe"/></BehaviourList><Extension keep="yes">保留</Extension></Card></DiceCardXmlRoot>'
Write-Xml 'Data\other-cards.xml' '<DiceCardXmlRoot><Card ID="102"><Name>Second file</Name></Card></DiceCardXmlRoot>'|Out-Null
Write-Xml 'StaticInfo\Book\custom.txt' '<BookXmlRoot><Book ID="201"><Name>Core</Name><TextId>202</TextId></Book></BookXmlRoot>'|Out-Null
Write-Xml 'Data\custom-stage.xml' '<StageXmlRoot><Stage id="301"><Name>Reception</Name><TextId>1</TextId><Invitation Combine="BookRecipe"><Book>31</Book></Invitation><WaveList><Wave><Unit>401</Unit></Wave></WaveList></Stage></StageXmlRoot>'|Out-Null
Write-Xml 'Data\custom-enemy.xml' '<EnemyUnitClassRoot><Enemy ID="401"><Name>Enemy</Name><NameID>1</NameID><BookId>201</BookId><Deck>501</Deck></Enemy></EnemyUnitClassRoot>'|Out-Null
Write-Xml 'Data\custom-deck.xml' '<DeckXmlRoot><Deck ID="501"><Card>101</Card></Deck></DeckXmlRoot>'|Out-Null
Write-Xml 'Data\custom-passive.xml' '<PassiveXmlRoot><Passive ID="601"><Script>probe</Script><Name>Passive</Name></Passive></PassiveXmlRoot>'|Out-Null
Write-Xml 'Data\custom-drop.xml' '<BookUseXmlRoot><BookUse ID="701"><Name>Rewards</Name><TextId>1</TextId><DropItem Type="Equip">201</DropItem></BookUse><BookUse ID="702"><TextId>原始奖励名称</TextId></BookUse></BookUseXmlRoot>'|Out-Null
Write-Xml 'Data\custom-table.xml' '<CardDropTableXmlRoot><DropTable ID="701"><Card>101</Card></DropTable></CardDropTableXmlRoot>'|Out-Null
Write-Xml 'Assemblies\Localize\cn\NonStandard\cards.xml' '<BattleCardDescRoot><cardDescList><BattleCardDesc ID="101"><LocalizedName>中文书页</LocalizedName></BattleCardDesc></cardDescList></BattleCardDescRoot>'|Out-Null
Write-Xml 'LocalizeBase\en\CustomNames\cards.txt' '<BattleCardDescRoot><cardDescList><BattleCardDesc ID="101"><LocalizedName>English card</LocalizedName></BattleCardDesc></cardDescList></BattleCardDescRoot>'|Out-Null
Write-Xml 'Localize\cn\Books\text.xml' '<BookDescRoot><bookDescList><BookDesc BookID="202"><BookName>TextId name</BookName></BookDesc></bookDescList></BookDescRoot>'|Out-Null
Write-Xml 'Localize\cn\EffectTexts\buff.txt' '<BattleEffectTextRootExtra><effectTextList><BattleEffectText ID="fixture_buff"><Name>测试层数</Name><Desc>自定义描述</Desc></BattleEffectText></effectTextList></BattleEffectTextRootExtra>'|Out-Null
Write-Xml 'Localize\cn\PassiveDesc\text.xml' '<PassiveDescRoot><PassiveDesc ID="601"><Name>中文被动</Name><Desc>测试效果</Desc></PassiveDesc></PassiveDescRoot>'|Out-Null
Write-Xml 'Localize\cn\StageName\text.xml' '<CharactersNameRoot><Name ID="1">接待名称</Name></CharactersNameRoot>'|Out-Null
Write-Xml 'Localize\cn\DropBooks\text.xml' '<CharactersNameRoot><Name ID="1">烧书名称</Name><Name ID="702">自身ID奖励名称</Name></CharactersNameRoot>'|Out-Null
Write-Xml 'Localize\cn\CharactersName\text.xml' '<CharactersNameRoot><Name ID="1">敌人名称</Name></CharactersNameRoot>'|Out-Null
Write-Xml 'Data\broken.xml' '<DiceCardXmlRoot><Card'|Out-Null
Write-Xml 'Data\unknown.xml' '<CustomRoot><Mystery ID="999">opaque</Mystery></CustomRoot>'|Out-Null
Write-Xml 'Data\external-entity.xml' '<!DOCTYPE x [<!ENTITY x SYSTEM "file:///C:/Windows/win.ini">]><CustomRoot>&x;</CustomRoot>'|Out-Null
Write-Xml 'Source\EditorBackups\do-not-import.xml' '<DiceCardXmlRoot><Card ID="99999"/></DiceCardXmlRoot>'|Out-Null
Write-Xml 'Nested\StageModInfo.xml' '<NormalInvitation/>'|Out-Null
Write-Xml 'Nested\Data\cards.xml' '<DiceCardXmlRoot><Card ID="88888"/></DiceCardXmlRoot>'|Out-Null
Write-Xml 'readme.txt' '普通说明文档，不是 XML。'|Out-Null
$sentinel=Join-Path $OutputDirectory 'dll-executed.txt'
$code=@'
using System;
public class PassiveAbility_probe : PassiveAbilityBase {
    static PassiveAbility_probe() { System.IO.File.WriteAllText(@"SENTINEL", "executed"); }
    public override void OnRoundStart() { throw new Exception("must not execute"); }
}
public class BattleUnitBuf_probe : BattleUnitBuf {
    protected override string keywordId { get { return "fixture_buff"; } }
}
public class NestedBuff : BattleUnitBuf_probe { }
public class DiceCardSelfAbility_probe : DiceCardSelfAbilityBase { }
public class DiceCardAbility_probe : DiceCardAbilityBase { }
'@
$sourcePath=Join-Path $OutputDirectory 'fixture.cs'
[IO.File]::WriteAllText($sourcePath,$code.Replace('SENTINEL',$sentinel))
$dllPath=Join-Path $fixture 'Assemblies\external.dll'
$compiler=Invoke-Library 'DM.Dependencies' 'FindCompiler' @('')
& $compiler /nologo /target:library ('/out:'+$dllPath) ('/reference:'+(Join-Path $GameRoot 'LibraryOfRuina_Data\Managed\Assembly-CSharp.dll')) $sourcePath
if($LASTEXITCODE-ne0){throw 'Fixture compilation failed'}
[IO.File]::WriteAllText((Join-Path $fixture 'Assemblies\native.dll'),'not a managed DLL')
$before=Hash-Tree $fixture
$mod=Load-Mod $fixture
$all=@($mod.Entries)
Check (Get-Library 'DM.WorkspaceAccess' 'IsExternal') 'Unmarked copied mods are external regardless of their folder'
Check (Get-Library 'DM.WorkspaceAccess' 'IsReadOnly') 'External workspaces start read-only'
Check ($mod.PackageId-eq'external.fixture' -and $mod.Title.Contains('外部测试')) 'Namespaced metadata is read by local element names'
Check ((Invoke-Library 'DM.Config' 'GetCurrentModPackageId')-eq'external.fixture') 'Shared package-ID lookup uses parsed external metadata'
Check (!(Invoke-Library 'DM.WorkspaceAccess' 'HasLegacyEditorSource')) 'An opaque external DLL is not mistaken for a code-block project'
Check (@($all|Where-Object Category -eq '战斗书页').Count-eq2) 'Custom paths, TXT XML and multiple files all contribute combat pages'
Check (@($all|Where-Object Id -in '99999','88888').Count-eq0) 'Backups and nested mods do not contaminate the workspace'
foreach($category in @('核心书页','接待','敌方单位','卡组','被动','烧书奖励','战斗书页掉落','Buff 文本')){Check (@($all|Where-Object Category -eq $category).Count-ge1) ('Recognizes '+$category)}
Check (($all|Where-Object { $_.Category-eq'战斗书页' -and $_.Id-eq'101' }).Name-eq'中文书页') 'Preferred localization overrides the Data display name'
Check (($all|Where-Object { $_.Category-eq'战斗书页' -and $_.Id-eq'101' }).Details.Contains('English card')) 'All available translations remain visible'
Check (($all|Where-Object Category -eq '被动').Name-eq'中文被动') 'Passive localization is matched to static IDs'
Check (($all|Where-Object Category -eq '核心书页').Name-eq'TextId name') 'Core-page BookID localization follows an explicit TextId'
Check (($all|Where-Object Category -eq '接待').Name-eq'接待名称') 'Stage names with a reused CharactersNameRoot follow the stage TextId'
Check (($all|Where-Object Category -eq '敌方单位').Name-eq'敌人名称') 'Enemy NameID does not pick up a stage or drop-book name with the same ID'
Check (($all|Where-Object { $_.Category-eq'烧书奖励' -and $_.Id-eq'701' }).Name-eq'烧书名称') 'Drop-book localization is separated from other CharactersNameRoot files'
Check (($all|Where-Object { $_.Category-eq'烧书奖励' -and $_.Id-eq'702' }).Name-eq'自身ID奖励名称') 'A literal legacy drop TextId can fall back to localization by its own ID'
Check ((Get-Library 'DM.EditGameData_EnemyInfo' 'LocalizedCharactersName').currentXmlFilePaths.Count-eq1) 'Shared XML models do not mix unrelated localization categories'
Check (@($mod.Warnings|Where-Object {$_-match'broken.xml'}).Count-eq1) 'Malformed XML is isolated and reported'
Check (@($mod.Warnings|Where-Object {$_-match'external-entity.xml'}).Count-eq1) 'External XML entities are prohibited'
Check (@($mod.Warnings|Where-Object {$_-match'native.dll'}).Count-eq1) 'Unmanaged or damaged DLLs produce a warning'
Check (@($all|Where-Object Category -eq '其他 XML').Count-ge2) 'Unknown XML remains available as raw data'
foreach($category in @('DLL 被动','DLL Buff','DLL 书页效果','DLL 骰子效果')){Check (@($all|Where-Object Category -eq $category).Count-ge1) ('Metadata finds '+$category)}
Check (@($all|Where-Object { $_.Category-eq'DLL Buff' -and $_.Name-eq'NestedBuff' }).Count-eq1) 'Inheritance within an external DLL is followed without resolving dependencies'
Check (($all|Where-Object { $_.Category-eq'DLL Buff' -and $_.Name-eq'BattleUnitBuf_probe' }).Details.Contains('fixture_buff')) 'Buff text-key constants are extracted from IL'
Check (($all|Where-Object Category -eq '被动').Details.Contains('PassiveAbility_probe [在模组 DLL 中找到]')) 'XML script IDs are matched to external DLL types'
Check (![IO.File]::Exists($sentinel)) 'Reading DLL metadata never runs type initializers'
Check (Same-Tree $before (Hash-Tree $fixture)) 'Opening a mixed external mod changes no files'
$blocked=$false;try{$mod.SaveXml('奇怪目录\cards.txt',[IO.File]::ReadAllBytes($cardPath),[IO.File]::ReadAllText($cardPath))}catch{$blocked=$true}
Check $blocked 'Raw XML saves are blocked while read-only'
$blocked=$false;try{Invoke-Library 'Tools.AtomicFile' 'WriteAllBytes' @($cardPath,[Text.Encoding]::UTF8.GetBytes('invalid'))|Out-Null}catch{$blocked=$true}
Check $blocked 'The shared atomic writer rejects writes into a read-only workspace'
$blocked=$false;try{(Get-Library 'DM.EditGameData_CardInfos' 'StaticCard').SaveNodeData($cardPath)}catch{$blocked=$true}
Check $blocked 'Legacy XML serialization cannot normalize external mod files'
[object[]]$compileArgs=@('public class Unexpected {}','external',$null)
$compiled=$app.GetType('LORModingBase.DLLEditor.CompileDLL').GetMethod('TryCompile',$static).Invoke($null,$compileArgs)
Check (!$compiled -and $compileArgs[2].Contains('不能从元数据还原')) 'DLL generation cannot overwrite an opaque external assembly'

# 以下只给测试副本授权；实际用户必须先确认窗口中的修改警告。
$app.GetType('LORModingBase.DM.WorkspaceAccess').GetField('writableExternalRoot',$static).SetValue($null,$fixture)
$bytes=[IO.File]::ReadAllBytes($cardPath)
$newXml=[IO.File]::ReadAllText($cardPath).Replace('Data name','Edited name')
$mod.SaveXml('奇怪目录\cards.txt',$bytes,$newXml)
Check ([IO.File]::ReadAllText($cardPath).Contains('Edited name') -and [IO.File]::ReadAllText($cardPath).Contains('<Extension keep="yes">保留</Extension>')) 'Authorized XML changes preserve unknown elements and namespaces'
$backup=Invoke-Library 'Tools.AtomicFile' 'GetBackupPath' @([string]$cardPath)
Check ([IO.File]::Exists($backup) -and [IO.File]::ReadAllText($backup).Contains('Data name')) 'External XML backups stay outside game scanning directories'
$blocked=$false;try{$mod.SaveXml('奇怪目录\cards.txt',$bytes,$newXml)}catch{$blocked=$true}
Check $blocked 'Saving against a stale file snapshot is rejected'
$unchanged=[IO.File]::ReadAllText($cardPath);$bytes=[IO.File]::ReadAllBytes($cardPath)
$blocked=$false;try{$mod.SaveXml('奇怪目录\cards.txt',$bytes,'<broken>')}catch{$blocked=$true}
Check ($blocked-and[IO.File]::ReadAllText($cardPath)-eq$unchanged) 'Invalid edited XML cannot damage the original'
$utf16=Write-Xml 'Data\encoded.xml' '<CustomRoot/>'
[IO.File]::WriteAllText($utf16,'<?xml version="1.0" encoding="utf-16"?><CustomRoot>中文</CustomRoot>',[Text.Encoding]::Unicode)
$gb=Write-Xml 'Data\gb.xml' '<CustomRoot/>'
[IO.File]::WriteAllText($gb,'<?xml version="1.0" encoding="gb2312"?><CustomRoot>中文</CustomRoot>',[Text.Encoding]::GetEncoding('gb2312'))
foreach($path in @($utf16,$gb)){Check ((Invoke-Library 'DM.ExternalModWorkspace' 'ReadSource' @(,[IO.File]::ReadAllBytes($path))).Contains('中文')) ('XML declared encoding is honored: '+[IO.Path]::GetFileName($path))}
$mod=Load-Mod $fixture
Check (Get-Library 'DM.WorkspaceAccess' 'IsReadOnly') 'Reopening a workspace resets temporary write authorization'
$app.GetType('LORModingBase.DM.WorkspaceAccess').GetField('writableExternalRoot',$static).SetValue($null,$fixture)
foreach($path in @($utf16,$gb)){
    $text=Invoke-Library 'DM.ExternalModWorkspace' 'ReadSource' @(,[IO.File]::ReadAllBytes($path))
    $mod.SaveXml(('Data\'+[IO.Path]::GetFileName($path)),[IO.File]::ReadAllBytes($path),$text.Replace('中文','中文已修改'))
    $document=Invoke-Library 'DM.ExternalModWorkspace' 'ReadXml' @([string]$path)
    Check ($document.Root.Value-eq'中文已修改' -and $document.Declaration.Encoding-eq'utf-8') ('Edited legacy encodings are saved with a matching UTF-8 declaration: '+[IO.Path]::GetFileName($path))
}
Invoke-Library 'DM.WorkspaceAccess' 'Reset'|Out-Null
$wrapper=Join-Path $OutputDirectory ('wrapper-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory((Join-Path $wrapper 'one\Data'))|Out-Null
Check ((Invoke-Library 'DM.ExternalModWorkspace' 'ResolveRoot' @([string]$wrapper))-eq(Join-Path $wrapper 'one')) 'A Workshop wrapper with one mod resolves to its actual root'
[IO.Directory]::CreateDirectory((Join-Path $wrapper 'two\Data'))|Out-Null
$blocked=$false;try{Invoke-Library 'DM.ExternalModWorkspace' 'ResolveRoot' @([string]$wrapper)|Out-Null}catch{$blocked=$true}
Check $blocked 'A directory containing multiple mods requires an explicit child selection'
Set-Library 'DM.Config' 'CurrentWorkingDirectory' $wrapper
$blocked=$false;try{$mod.SaveXml('奇怪目录\cards.txt',[IO.File]::ReadAllBytes($cardPath),[IO.File]::ReadAllText($cardPath))}catch{$blocked=$true}
Check $blocked 'A stale browser cannot write after switching the current workspace'

$report=@()
foreach($path in @((Join-Path $repo 'workshop\马蒂亚斯'),(Join-Path $repo 'workshop\bookhunter'),(Join-Path $repo 'workshop\Leonard'),(Join-Path $repo 'workshop\ModSample'),(Join-Path $repo 'workshop\xin'),'G:\SteamLibrary\steamapps\workshop\content\1256670\2781298706')){
    $before=Hash-Tree $path;$watch=[Diagnostics.Stopwatch]::StartNew();$mod=Load-Mod $path;$watch.Stop()
    Check ($mod.Entries.Count-gt0) ('Real mod data loaded: '+[IO.Path]::GetFileName($path))
    Check (Same-Tree $before (Hash-Tree $path)) ('Real mod remains byte-for-byte unchanged: '+[IO.Path]::GetFileName($path))
    Check (Get-Library 'DM.WorkspaceAccess' 'IsReadOnly') ('Real mod defaults to read-only: '+[IO.Path]::GetFileName($path))
    $report+=@{Path=$path;Seconds=$watch.Elapsed.TotalSeconds;Counts=@($mod.Entries|Group-Object Category|Select-Object Name,Count);Warnings=@($mod.Warnings)}
}
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'real-mod-report.json'),($report|ConvertTo-Json -Depth 8))
$owned=Join-Path $OutputDirectory ('owned-'+[Guid]::NewGuid().ToString('N'))
Invoke-Library 'DM.Config' 'CreateModFolderStructure' @([string]$owned)|Out-Null
Set-Library 'DM.Config' 'CurrentWorkingDirectory' $owned
Check (!(Get-Library 'DM.WorkspaceAccess' 'IsExternal')) 'New editor workspaces retain normal editing behavior'
$copy=Join-Path $OutputDirectory ('copied-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($copy)|Out-Null
[IO.File]::Copy((Join-Path $owned '.lormodingbase-workspace'),(Join-Path $copy '.lormodingbase-workspace'))
Check (Invoke-Library 'DM.WorkspaceAccess' 'IsExternalFolder' @([string]$copy)) 'Copying an editor marker with a published mod cannot silently grant write access'
$ownedXml=Join-Path $owned 'Data\test.xml'
Invoke-Library 'Tools.AtomicFile' 'WriteAllBytes' @([string]$ownedXml,[Text.Encoding]::UTF8.GetBytes('<Root/>'))|Out-Null
Check ([IO.File]::Exists($ownedXml)) 'Normal editor workspaces remain writable'
Write-Output ('PASS COUNT: '+$passed)
