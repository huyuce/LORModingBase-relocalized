param(
    [Parameter(Mandatory=$true)][string]$ModRoot,
    [string]$ApplicationPath='',
    [string]$OutputDirectory=''
)
$ErrorActionPreference='Stop'
if(!$ApplicationPath){$ApplicationPath=Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'}
if(!$OutputDirectory){$OutputDirectory=Join-Path $PSScriptRoot '..\outputs\regression\localization-20261129'}
$ModRoot=[IO.Path]::GetFullPath($ModRoot)
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
$editor=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($ApplicationPath))
$flags=[Reflection.BindingFlags]'Public,NonPublic,Static'
$configType=$editor.GetType('LORModingBase.DM.Config')
$config=$configType.GetField('config',$flags).GetValue($null)
$previousWorkspace=$configType.GetField('CurrentWorkingDirectory',$flags).GetValue($null)
$previousLoading=$configType.GetField('IsLoadingWorkspace',$flags).GetValue($null)
$textModes=@('criticalPageTextMode','cardTextMode','stageTextMode','enemyTextMode','dropBookTextMode','passiveTextMode')
$previousModes=@{}
foreach($mode in $textModes){$previousModes[$mode]=$config.$mode}
$configType.GetField('CurrentWorkingDirectory',$flags).SetValue($null,$ModRoot)
$configType.GetField('IsLoadingWorkspace',$flags).SetValue($null,$true)
$localeData=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\tests\fixtures\CodexReception\Localization.json'))|ConvertFrom-Json
function Escape-Text([string]$Value){return [Security.SecurityElement]::Escape($Value)}
function Save-Locale([string]$Type,[string]$Field,[string]$SaveMethod,[string]$Xml) {
    $inputPath=[IO.Path]::Combine($OutputDirectory,[Guid]::NewGuid().ToString('N')+'.xml')
    [IO.File]::WriteAllText($inputPath,$Xml,(New-Object Text.UTF8Encoding($false)))
    $data=[LORModingBase.DM.XmlData]::new([string]$inputPath)
    $editor.GetType('LORModingBase.DM.'+$Type).GetField($Field,$flags).SetValue($null,$data)
    $path=[string]$configType.GetMethod($SaveMethod,$flags).Invoke($null,[object[]]@($ModRoot,$false))
    $data.SaveNodeData($path)
    Write-Output ('EDITOR LOCALIZATION EXPORT: '+$path)
}
function Save-Data([string]$Relative,[scriptblock]$Edit) {
    $path=[IO.Path]::Combine($ModRoot,$Relative)
    $data=[LORModingBase.DM.XmlData]::new([string]$path)
    & $Edit $data.rootDataNode
    $data.SaveNodeData($path)
}
try {
    $baseModPath=[IO.Path]::Combine($ModRoot,'BasemodConfig.xml')
    [xml]$baseModConfig=if([IO.File]::Exists($baseModPath)){[IO.File]::ReadAllText($baseModPath)}else{'<BasemodConfig />'}
    foreach($entry in @(@('DefaultLocale','en'),@('IgnoreLocalize','false'))) {
        $node=$baseModConfig.DocumentElement.SelectSingleNode($entry[0])
        if(!$node){$node=$baseModConfig.CreateElement($entry[0]);$baseModConfig.DocumentElement.AppendChild($node)|Out-Null}
        $node.InnerText=$entry[1]
    }
    $baseModConfig.Save($baseModPath)
    foreach($language in @('cn','en','default')) {
        foreach($mode in $textModes){$config.$mode=$language}
        $text=if($language -eq 'default'){$localeData.en}else{$localeData.$language}
        $cards='';$passives=''
        for($i=0;$i -lt 3;$i++) {
            $cards+='<BattleCardDesc ID="'+(930101+$i)+'"><LocalizedName>'+(Escape-Text $text.cards[$i])+'</LocalizedName><Ability>'+(Escape-Text $text.cardDescription)+'</Ability></BattleCardDesc>'
            $passives+='<PassiveDesc ID="'+(930601+$i)+'"><Name>'+(Escape-Text $text.passives[$i].name)+'</Name><Desc>'+(Escape-Text $text.passives[$i].description)+'</Desc></PassiveDesc>'
        }
        Save-Locale 'EditGameData_CardInfos' 'LocalizedBattleCards' 'GetCardBattleCardsTextPathToSave' ('<BattleCardDescRoot><cardDescList>'+$cards+'</cardDescList></BattleCardDescRoot>')
        Save-Locale 'EditGameData_PassiveInfo' 'LocalizedPassiveDesc' 'GetPassiveDescTextPathToSave' ('<PassiveDescRoot>'+$passives+'</PassiveDescRoot>')
        Save-Locale 'EditGameData_StageInfo' 'LocalizedStageName' 'GetStageNameTextPathToSave' ('<CharactersNameRoot><Name ID="930401">'+(Escape-Text $text.stage)+'</Name></CharactersNameRoot>')
        Save-Locale 'EditGameData_EnemyInfo' 'LocalizedCharactersName' 'GetEnemyCharactersNameTextPathToSave' ('<CharactersNameRoot><Name ID="930301">'+(Escape-Text $text.guest)+'</Name></CharactersNameRoot>')
        Save-Locale 'EditGameData_BookInfos' 'LocalizedBooks' 'GetCriticalPageBooksTextPathToSave' ('<BookDescRoot><bookDescList><BookDesc BookID="930201"><BookName>'+(Escape-Text $text.guestCore)+'</BookName><TextList><Desc>'+(Escape-Text $text.guestStory)+'</Desc></TextList><PassiveList /></BookDesc><BookDesc BookID="930202"><BookName>'+(Escape-Text $text.core)+'</BookName><TextList><Desc>'+(Escape-Text $text.coreStory)+'</Desc></TextList><PassiveList /></BookDesc></bookDescList></BookDescRoot>')
        Save-Locale 'EditGameData_DropBookInfo' 'LocalizedDropBookName' 'GetDropBookNameTextPathToSave' ('<localize><text id="codex.reception.book.930501">'+(Escape-Text $text.dropBook)+'</text></localize>')
    }
    # Data holds a single English fallback. Runtime locale selection is owned by BaseMod.
    Save-Data 'Data\StageInfo.xml' {param($root) $root.GetXmlDataNodesByPath('Stage')[0].SetXmlInfoByPath('Name',$localeData.en.stage)|Out-Null}
    Save-Data 'Data\EnemyUnitInfo.xml' {param($root) $root.GetXmlDataNodesByPath('Enemy')[0].SetXmlInfoByPath('Name',$localeData.en.guest)|Out-Null}
    Save-Data 'Data\Dropbook.xml' {param($root) $book=$root.GetXmlDataNodesByPath('BookUse')[0];$book.SetXmlInfoByPath('Name',$localeData.en.dropBook)|Out-Null;$book.SetXmlInfoByPath('TextId','codex.reception.book.930501')|Out-Null}
    Save-Data 'Data\CardInfo.xml' {param($root) foreach($card in $root.GetXmlDataNodesByPath('Card')){$card.SetXmlInfoByPath('Name',$localeData.en.cards[[int]$card.attribute['ID']-930101])|Out-Null}}
    Save-Data 'Data\PassiveList.xml' {param($root) foreach($passive in $root.GetXmlDataNodesByPath('Passive')){$index=[int]$passive.attribute['ID']-930601;$passive.SetXmlInfoByPath('Name',$localeData.en.passives[$index].name)|Out-Null;$passive.SetXmlInfoByPath('Desc',$localeData.en.passives[$index].description)|Out-Null}}
    foreach($entry in @(@('EquipPage_Enemy.xml',$localeData.en.guestCore),@('EquipPage_Librarian.xml',$localeData.en.core))) {
        $name=[string]$entry[1]
        Save-Data ('Data\'+$entry[0]) {param($root)
            $book=$root.GetXmlDataNodesByPath('Book')[0]
            $book.SetXmlInfoByPath('Name',$name)|Out-Null
            $book.SetXmlInfoByPath('TextId',$book.attribute['ID'])|Out-Null
        }
    }
    Save-Data 'Data\BookStory.xml' {param($root)
        foreach($book in $root.GetXmlDataNodesByPath('bookDescList/BookDesc')) {
            $isGuest=$book.attribute['BookID'] -eq '930201'
            $name=if($isGuest){$localeData.en.guestCore}else{$localeData.en.core}
            $story=if($isGuest){$localeData.en.guestStory}else{$localeData.en.coreStory}
            $book.SetXmlInfoByPath('BookName',$name)|Out-Null
            $book.SetXmlInfoByPath('TextList/Desc',$story)|Out-Null
        }
    }
} finally {
    foreach($mode in $textModes){$config.$mode=$previousModes[$mode]}
    $configType.GetField('CurrentWorkingDirectory',$flags).SetValue($null,$previousWorkspace)
    $configType.GetField('IsLoadingWorkspace',$flags).SetValue($null,$previousLoading)
}
