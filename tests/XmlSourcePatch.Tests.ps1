param(
    [string]$ApplicationPath=(Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'),
    [string]$OutputDirectory=(Join-Path $PSScriptRoot '..\outputs\regression\xml-source-patch-20261130')
)
$ErrorActionPreference='Stop';[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$ApplicationPath=[IO.Path]::GetFullPath($ApplicationPath);$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
$app=[Reflection.Assembly]::LoadFrom($ApplicationPath);$flags=[Reflection.BindingFlags]'Public,NonPublic,Static';$passed=0
function Check([bool]$Ok,[string]$Message){if(!$Ok){throw ('FAIL: '+$Message)};$script:passed++;Write-Output ('PASS: '+$Message)}
function Get-Library([string]$Type,[string]$Name){$t=$app.GetType('LORModingBase.'+$Type);$f=$t.GetField($Name,$flags);if($f){return ,$f.GetValue($null)};return ,$t.GetProperty($Name,$flags).GetValue($null,$null)}
function Set-Library([string]$Type,[string]$Name,$Value){$app.GetType('LORModingBase.'+$Type).GetField($Name,$flags).SetValue($null,$Value)}
function Invoke-Library([string]$Type,[string]$Name,[object[]]$Arguments=@()){return ,$app.GetType('LORModingBase.'+$Type).GetMethod($Name,$flags).Invoke($null,$Arguments)}
function Read-Document([string]$Path){$doc=[Xml.XmlDocument]::new();$doc.PreserveWhitespace=$true;$doc.Load($Path);return ,$doc}
foreach($entry in @(@('USER_DATA_DIRECTORY',$OutputDirectory),@('CONFIG',(Join-Path $OutputDirectory 'config.json')),@('DIC_EXPORT_DATAS',(Join-Path $OutputDirectory 'exports')))){Set-Library 'DS.PROGRAM_PATHS' $entry[0] $entry[1]}
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'config.json'),(@{LORFolderPath='G:\SteamLibrary\steamapps\common\Library Of Ruina';isFirstLaunch=$false;localizeOption='cn'}|ConvertTo-Json))
Invoke-Library 'DM.Config' 'LoadData'|Out-Null;Invoke-Library 'DM.GameInfos' 'LoadAllDatas'|Out-Null
$root=Join-Path $OutputDirectory ('steamapps\workshop\content\1256670\'+[Guid]::NewGuid().ToString('N'));[IO.Directory]::CreateDirectory((Join-Path $root 'Data'))|Out-Null
$first=Join-Path $root 'Data\a.xml';$second=Join-Path $root 'Data\b.xml'
[IO.File]::WriteAllText($first,'<?xml version="1.0" encoding="utf-8"?><g:DiceCardXmlRoot xmlns:g="urn:game" xmlns:x="urn:extension" rootKeep="yes"><!--keep comment--><g:Card ID="1" x:keep="attribute"><x:Name>extension name</x:Name><g:Name><![CDATA[Original]]></g:Name><x:Extra flag="keep"><x:Child>opaque</x:Child></x:Extra><Unknown xmlns="urn:other">different default namespace</Unknown></g:Card></g:DiceCardXmlRoot>',[Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText($second,'<DiceCardXmlRoot xmlns="urn:game"><Card ID="2"><Name>Second</Name><Spec Cost="1" keep="yes"/><!--second comment--></Card></DiceCardXmlRoot>',[Text.UTF8Encoding]::new($false))
Set-Library 'DM.Config' 'CurrentWorkingDirectory' $root;Invoke-Library 'DM.Config' 'LoadExistingModFilesIntoEditData'|Out-Null
$data=Get-Library 'DM.EditGameData_CardInfos' 'StaticCard';$cards=$data.rootDataNode.GetXmlDataNodesByPath('Card')
Check ($cards.Count-eq2) 'Equivalent namespaced roots from multiple files share the visual model'
Check ($cards[0].GetInnerTextByPath('Name')-eq'Original') 'Extension elements with the same local name cannot shadow a game field'
$originalFirst=[IO.File]::ReadAllText($first);$originalSecond=[IO.File]::ReadAllText($second)
$app.GetType('LORModingBase.DM.WorkspaceAccess').GetField('writableExternalRoot',$flags).SetValue($null,$root)
$data.SaveNodeData($first)
Check ([IO.File]::ReadAllText($first)-eq$originalFirst -and [IO.File]::ReadAllText($second)-eq$originalSecond) 'Saving an unchanged visual model does not normalize either source'
Check (![IO.File]::Exists((Join-Path $root 'Source\EditorBackups\Data\a.xml.bak'))) 'Unchanged views create no backup files'
$cards[0].SetXmlInfoByPath('Name','Edited first')|Out-Null;$cards[1].SetXmlInfoByPath('Name','Edited second')|Out-Null
$lock=[IO.File]::Open($second,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
$blocked=$false;try{$data.SaveNodeData($first)}catch{$blocked=$true}finally{$lock.Dispose()}
Check ($blocked-and[IO.File]::ReadAllText($first)-eq$originalFirst-and[IO.File]::ReadAllText($second)-eq$originalSecond) 'A locked split file rolls back earlier writes without partial changes'
$data.SaveNodeData($first)
$doc=Read-Document $first;$ns=[Xml.XmlNamespaceManager]::new($doc.NameTable);$ns.AddNamespace('g','urn:game');$ns.AddNamespace('x','urn:extension');$ns.AddNamespace('o','urn:other')
Check ($doc.SelectSingleNode('/g:DiceCardXmlRoot/g:Card/g:Name',$ns).InnerText-eq'Edited first') 'The pending first-file edit survives rollback and retry'
Check ($doc.SelectSingleNode('/g:DiceCardXmlRoot/g:Card/x:Name',$ns).InnerText-eq'extension name') 'Unknown namespaced siblings remain untouched'
Check ($doc.SelectSingleNode('/g:DiceCardXmlRoot/g:Card/x:Extra/x:Child',$ns).InnerText-eq'opaque') 'Nested extension subtrees survive field-level editing'
Check ($doc.SelectSingleNode('/g:DiceCardXmlRoot/g:Card/o:Unknown',$ns).InnerText-eq'different default namespace') 'An unknown default namespace is preserved'
Check ($doc.SelectSingleNode('/g:DiceCardXmlRoot/comment()',$ns).Value-eq'keep comment' -and $doc.DocumentElement.GetAttribute('rootKeep')-eq'yes') 'Root metadata and comments remain in their original document'
$beforeHash=(Get-FileHash -LiteralPath $first).Hash
$cards[0].SetXmlInfoByPath('Name','Must not publish')|Out-Null;$cards[1].SetXmlInfoByPath('Name','Must not publish second')|Out-Null
[IO.File]::AppendAllText($second,'<!--external change-->')
$blocked=$false;try{$data.SaveNodeData($first)}catch{$blocked=$true}
Check ($blocked-and(Get-FileHash -LiteralPath $first).Hash-eq$beforeHash) 'Concurrent source changes reject the entire save before any file is published'
# 重新读取后验证复制条目保留未知命名空间，之后删除只影响选中的条目。
Invoke-Library 'DM.Config' 'LoadExistingModFilesIntoEditData'|Out-Null
$data=Get-Library 'DM.EditGameData_CardInfos' 'StaticCard';$cards=$data.rootDataNode.GetXmlDataNodesByPath('Card');$copy=$cards[0].Copy();$copy.attribute['ID']='3';$data.rootDataNode.subNodes.Add($copy);$data.SaveNodeData($first)
$doc=Read-Document $first;$ns=[Xml.XmlNamespaceManager]::new($doc.NameTable);$ns.AddNamespace('g','urn:game');$ns.AddNamespace('x','urn:extension');$ns.AddNamespace('o','urn:other')
Check ($doc.SelectSingleNode('/g:DiceCardXmlRoot/g:Card[@ID="3"]/@x:keep',$ns).Value-eq'attribute') 'Copied records preserve namespace-qualified unknown attributes'
Check ($doc.SelectSingleNode('/g:DiceCardXmlRoot/g:Card[@ID="3"]/x:Extra/x:Child',$ns).InnerText-eq'opaque') 'Copied records retain unknown extension children'
Check ($doc.SelectSingleNode('/g:DiceCardXmlRoot/g:Card[@ID="3"]/o:Unknown',$ns).InnerText-eq'different default namespace') 'Copied records retain locally declared default namespaces'
$data.rootDataNode.subNodes.Remove($copy)|Out-Null;$secondBefore=(Get-FileHash -LiteralPath $second).Hash;$data.SaveNodeData($first)
$doc=Read-Document $first
Check ($doc.SelectNodes('//*[local-name()="Card"]').Count-eq1-and(Get-FileHash -LiteralPath $second).Hash-eq$secondBefore) 'Deleting a newly copied record leaves other records and files unchanged'
Write-Output ('PASS COUNT: '+$passed)
