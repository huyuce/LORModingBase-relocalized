param(
    [string]$GameRoot='G:\SteamLibrary\steamapps\common\Library Of Ruina',
    [string]$ModRoot='G:\SteamLibrary\steamapps\common\Library Of Ruina\LibraryOfRuina_Data\Mods\codex测试模组',
    [string]$ApplicationPath=(Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe')
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=New-Object Text.UTF8Encoding($false)
$script:passed=0
function Assert-True([bool]$Condition,[string]$Message) {
    if(!$Condition) {throw ('FAIL: '+$Message)}
    $script:passed++;Write-Output ('PASS: '+$Message)
}
$managed=Join-Path $GameRoot 'LibraryOfRuina_Data\Managed'
$game=[Reflection.Assembly]::LoadFrom((Join-Path $managed 'Assembly-CSharp.dll'))
$baseModPath=Join-Path (Split-Path (Split-Path (Split-Path $GameRoot))) 'steamapps\workshop\content\1256670\2603522001\Assemblies\BaseMod.dll'
$baseMod=[Reflection.Assembly]::LoadFrom($baseModPath)
$editor=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($ApplicationPath))
$static=[Reflection.BindingFlags]'Public,NonPublic,Static'
# The game has BookIcon/bookIcon properties, which Windows PowerShell's case-insensitive
# object adapter cannot distinguish. Use a small typed bridge for that native model.
Add-Type -ReferencedAssemblies $game.Location,(Join-Path $managed 'UnityEngine.CoreModule.dll') -TypeDefinition @'
using System.Collections.Generic;
public class NativeDropView {public int Id; public int Draws; public List<BookDropItemInfo> Rewards;}
public static class NativeReceptionBridge {
 public static DropBookXmlInfo BasicBook(int id,int chapter) {return new DropBookXmlInfo {_id=id,chapter=chapter};}
 public static void InitializeDrop(BookUseXmlRoot root,string packageId) {
  root.bookXmlList[0].workshopID=packageId;root.bookXmlList[0].InitializeDropItemList(packageId);
 }
 public static NativeDropView View(BookUseXmlRoot root) {
  var book=root.bookXmlList[0];return new NativeDropView {Id=book._id,Draws=book.DropNum,Rewards=book.DropItemList};
 }
}
'@
function Read-GameXml([string]$Path,[string]$TypeName) {
    $type=$game.GetType($TypeName,$true)
    $serializer=[Xml.Serialization.XmlSerializer]::new($type)
    $reader=[IO.StreamReader]::new($Path)
    try {return ,$serializer.Deserialize($reader)} finally {$reader.Dispose()}
}
function Get-Singleton([string]$TypeName) {
    $singleton=$game.GetType('Singleton`1').MakeGenericType($game.GetType($TypeName,$true))
    return ,$singleton.GetProperty('Instance',$static).GetValue($null,$null)
}
function Invoke-Editor([string]$Type,[string]$Name,[object[]]$Arguments=@()) {
    return ,$editor.GetType('LORModingBase.'+$Type,$true).GetMethod($Name,$static).Invoke($null,$Arguments)
}

[xml]$manifest=[IO.File]::ReadAllText((Join-Path $ModRoot 'StageModInfo.xml'))
$packageId=[string]$manifest.NormalInvitation.Workshop.ID
Assert-True ($packageId -eq 'codex.lormodingbase.reception.20261128') 'Manifest uses the intended package ID'
foreach($file in $manifest.NormalInvitation.InvitationFile.ChildNodes) {
    if($file.Exist -eq 'true') {Assert-True ([IO.File]::Exists((Join-Path $ModRoot $file.Path.TrimStart('\','/')))) ('Manifest file exists: '+$file.LocalName)}
}
$stageRoot=Read-GameXml (Join-Path $ModRoot 'Data\StageInfo.xml') 'StageXmlRoot'
$stage=$stageRoot.list[0];$stage.workshopID=$packageId;$stage.InitializeIds($packageId)
Assert-True ($stageRoot.list.Count -eq 1 -and $stage._id -eq 930401 -and $stage.waveList.Count -eq 1) 'Exactly one reception with one wave'
Assert-True ($stage.waveList[0].enemyUnitIdList.Count -eq 1 -and $stage.waveList[0].enemyUnitIdList[0].id -eq 930301 -and $stage.waveList[0].enemyUnitIdList[0].packageId -eq $packageId) 'Wave references exactly one custom guest'
Assert-True ($stage.waveList[0].availableNumber -eq 3 -and $stage.floorNum -eq 1) 'Reception allows three librarians and one floor'
Assert-True ($stage.invitationInfo.combine.ToString() -eq 'BookRecipe' -and $stage.invitationInfo.needsBooks.Count -eq 1 -and $stage.invitationInfo.needsBooks[0].id -eq 31 -and $stage.invitationInfo.needsBooks[0].IsBasic()) 'Invitation requires exactly one original Book 31'
$stageIndex=Get-Singleton 'StageClassInfoList'
$emptyStages=[Collections.Generic.List[StageClassInfo]]::new()
$stageIndex.Init($emptyStages)
$stageIndex.AddStageByMod($packageId,$stageRoot.list)
$books=[Collections.Generic.List[DropBookXmlInfo]]::new()
$book31=[NativeReceptionBridge]::BasicBook(31,1);$books.Add($book31)
Assert-True ($stageIndex.GetWorkshopDataFromBooks($books).Count -eq 1) 'Native invitation matching finds the reception with one Book 31'
$books.Add($book31)
Assert-True ($stageIndex.GetWorkshopDataFromBooks($books).Count -eq 0) 'Two Book 31 copies do not match the recipe'
$books.Clear();$books.Add([NativeReceptionBridge]::BasicBook(200001,1))
Assert-True ($stageIndex.GetWorkshopDataFromBooks($books).Count -eq 0) 'Another book of the same chapter does not match the recipe'

$enemyRoot=Read-GameXml (Join-Path $ModRoot 'Data\EnemyUnitInfo.xml') 'EnemyUnitClassRoot'
$enemy=$enemyRoot.list[0]
$enemyCore=(Read-GameXml (Join-Path $ModRoot 'Data\EquipPage_Enemy.xml') 'BookXmlRoot').bookXmlList[0]
$rewardCore=(Read-GameXml (Join-Path $ModRoot 'Data\EquipPage_Librarian.xml') 'BookXmlRoot').bookXmlList[0]
$enemyCore.workshopID=$packageId;$rewardCore.workshopID=$packageId
$deck=(Read-GameXml (Join-Path $ModRoot 'Data\Deck_Enemy.xml') 'DeckXmlRoot').deckXmlList[0]
$cards=(Read-GameXml (Join-Path $ModRoot 'Data\CardInfo.xml') 'LOR_DiceSystem.DiceCardXmlRoot').cardXmlList
$passives=(Read-GameXml (Join-Path $ModRoot 'Data\PassiveList.xml') 'PassiveXmlRoot').list
Assert-True ($enemyRoot.list.Count -eq 1 -and $enemy._id -eq 930301 -and $enemy.bookId.Count -eq 1 -and $enemy.bookId[0] -eq $enemyCore._id) 'Guest resolves its own core page'
Assert-True ($enemyCore.EquipEffect.Hp -eq 45 -and $enemyCore.EquipEffect.Break -eq 24 -and $enemyCore.speedDiceNumber -eq 1) 'Guest has weak test stats and one speed die'
Assert-True ($enemyCore.DeckId.id -eq $deck._id -and $enemyCore.DeckId.packageId -eq $packageId) 'Native core-page DeckId resolves the enemy deck'
Assert-True ($deck._cardIdList.Count -eq 9 -and $cards.Count -eq 3) 'Deck contains nine pages across three distinct page definitions'
foreach($card in $cards) {
    $copies=@($deck._cardIdList | Where-Object {$_.xmlId -eq $card._id -and $_.pid -eq $packageId}).Count
    Assert-True ($copies -eq 3) ('Each combat page has three copies: '+$card._id)
    Assert-True ([IO.File]::Exists((Join-Path $ModRoot ('Resource\CombatPageArtwork\'+$card.Artwork)))) ('Combat artwork exists: '+$card._id)
}
Assert-True ($passives.Count -eq 3 -and @($passives | Select-Object -ExpandProperty _id -Unique).Count -eq 3) 'Three distinct custom passives are defined'
$runtime=[Reflection.Assembly]::LoadFrom((Join-Path $ModRoot 'Assemblies\CodexReceptionProbe.dll'))
$storySupport=$runtime.GetType('CodexReceptionProbe.CustomStoryLineSupport',$false)
if($storySupport) {
    $storyStages=$storySupport.GetMethod('GetStages',$static).Invoke($null,@())
    Assert-True ($storyStages.Count -eq 1 -and $storyStages[0].id.id -eq 930401 -and $storyStages[0].id.packageId -eq $packageId) 'Deployed storyline resolves its reception through the actual native Workshop dictionary'
    $otherStage=[StageClassInfo]::new();$otherStage._id=930401;$otherStage.workshopID='other.story.mod';$otherStage._storyType=$stage.storyType;$otherStage.InitializeIds('other.story.mod')
    $otherList=[Collections.Generic.List[StageClassInfo]]::new();$otherList.Add($otherStage);$stageIndex.AddStageByMod('other.story.mod',$otherList)
    $storyStages=$storySupport.GetMethod('GetStages',$static).Invoke($null,@())
    Assert-True ($storyStages.Count -eq 1 -and $storyStages[0].id.packageId -eq $packageId) 'Another package using the same story type is not imported into the deployed storyline'
}
foreach($passive in $passives) {
    $type=$runtime.GetType('CodexReceptionProbe.PassiveAbility_'+$passive.script,$true)
    Assert-True ($game.GetType('PassiveAbilityBase').IsAssignableFrom($type)) ('Passive script is compiled: '+$passive.script)
    foreach($core in @($enemyCore,$rewardCore)) {
        Assert-True (@($core.EquipEffect._PassiveList | Where-Object {$_.xmlId -eq $passive._id -and $_.pid -eq $packageId}).Count -eq 1) ('Core '+$core._id+' references passive '+$passive._id)
    }
}

$dropRoot=Read-GameXml (Join-Path $ModRoot 'Data\Dropbook.xml') 'BookUseXmlRoot'
[NativeReceptionBridge]::InitializeDrop($dropRoot,$packageId)
$cardDropRoot=Read-GameXml (Join-Path $ModRoot 'Data\CardDropTable.xml') 'CardDropTableXmlRoot'
$cardDrop=$cardDropRoot.dropTableXmlList[0];$cardDrop.workshopId=$packageId
foreach($xmlId in $cardDrop._cardIdList) {$cardDrop.cardIdList.Add([LorId]::MakeLorId($xmlId,$packageId))}
$dropIndex=Get-Singleton 'CardDropTableXmlList'
$dropIndex.Init([Collections.Generic.List[CardDropTableXmlInfo]]::new())
$dropIndex.AddCardDropTableByMod($packageId,$cardDropRoot.dropTableXmlList)
(Get-Singleton 'DropBookXmlList').SetDropTableByMod($dropRoot.bookXmlList)
$drop=[NativeReceptionBridge]::View($dropRoot)
Assert-True ($enemy.dropTableList.Count -eq 6 -and @($enemy.dropTableList | Where-Object {$_.dropItemList.Count -ne 1 -or $_.dropItemList[0].bookId -ne $drop.Id -or $_.dropItemList[0].prob -ne 3}).Count -eq 0) 'Guest book drop is configured at every emotion level with weight 3'
Assert-True ($drop.Id -eq 930501 -and $drop.Draws -eq 8) 'Correct guest book uses eight native burn draws'
Assert-True ($drop.Rewards.Count -eq 4) 'Native drop-table merge produces exactly four reward types'
Assert-True (@($drop.Rewards | Where-Object {$_.itemType.ToString() -eq 'Equip' -and $_.id.id -eq $rewardCore._id -and $_.id.packageId -eq $packageId}).Count -eq 1) 'Burn reward references the obtainable custom core page'
foreach($card in $cards) {Assert-True (@($drop.Rewards | Where-Object {$_.itemType.ToString() -eq 'Card' -and $_.id.id -eq $card._id -and $_.id.packageId -eq $packageId}).Count -eq 1) ('Burn reward includes custom combat page '+$card._id)}

$localeText=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'fixtures\CodexReception\Localization.json'))|ConvertFrom-Json
foreach($lang in @('cn','en')) {
    $expected=$localeText.$lang
    $base=Join-Path $ModRoot ('Localize\'+$lang)
    $texts=(Read-GameXml (Join-Path $base 'BattlesCards\BattlesCards.txt') 'LOR_XML.BattleCardDescRoot').cardDescList
    $passiveTexts=(Read-GameXml (Join-Path $base 'PassiveDesc\PassiveDesc.txt') 'LOR_XML.PassiveDescRoot').descList
    $coreTexts=(Read-GameXml (Join-Path $base 'Books\Books.txt') 'LOR_XML.BookDescRoot').bookDescList
    $stageTexts=(Read-GameXml (Join-Path $base 'StageName\StageName.txt') 'LOR_XML.CharactersNameRoot').nameList
    $guestTexts=(Read-GameXml (Join-Path $base 'CharactersName\CharactersName.txt') 'LOR_XML.CharactersNameRoot').nameList
    Assert-True ($texts.Count -eq 3 -and $passiveTexts.Count -eq 3 -and $coreTexts.Count -eq 2 -and $stageTexts.Count -eq 1 -and $guestTexts.Count -eq 1) ($lang+': all localized entry counts are correct')
    foreach($card in $cards) {Assert-True (@($texts|Where-Object {$_.cardID -eq $card._id -and $_.cardName -ceq $expected.cards[$card._id-930101]}).Count -eq 1) ($lang+': independently translated card '+$card._id)}
    foreach($passive in $passives) {Assert-True (@($passiveTexts|Where-Object {$_._id -eq $passive._id -and $_.name -ceq $expected.passives[$passive._id-930601].name -and $_.desc -ceq $expected.passives[$passive._id-930601].description}).Count -eq 1) ($lang+': independently translated passive '+$passive._id)}
    Assert-True (@($coreTexts|Where-Object {$_.bookID -eq 930202}).Count -eq 1 -and @($coreTexts|Where-Object {$_.bookID -eq 930201}).Count -eq 1 -and $stageTexts[0].ID -eq 930401 -and $guestTexts[0].ID -eq 930301) ($lang+': both cores, reception and guest text IDs resolve')
    if($lang -eq 'cn') {$chineseName=$texts[0].cardName} else {Assert-True ($texts[0].cardName -ne $chineseName) 'CN and EN use distinct language-specific names'}
    foreach($entry in @(@('BattlesCards\BattlesCards.txt','BattleCardDescRoot_V2','cardDescList',3),
        @('PassiveDesc\PassiveDesc.txt','PassiveDescRoot_V2','descList',3),
        @('Books\Books.txt','BookDescRoot_V2','bookDescList',2),
        @('StageName\StageName.txt','CharactersNameRoot_V2','nameList',1),
        @('CharactersName\CharactersName.txt','CharactersNameRoot_V2','nameList',1))) {
        $rootType=$baseMod.GetType('GTMDProjectMoon.'+$entry[1],$true)
        $serializerProperty=$rootType.GetProperty('Serializer',$static)
        $serializer=if($serializerProperty){$serializerProperty.GetValue($null,$null)}else{[Xml.Serialization.XmlSerializer]::new($rootType)}
        $reader=[IO.StreamReader]::new((Join-Path $base $entry[0]))
        try {$localized=$serializer.Deserialize($reader)} finally {$reader.Dispose()}
        Assert-True ($localized.($entry[2]).Count -eq $entry[3]) ($lang+': installed BaseMod schema accepts '+$entry[0])
    }
}

Assert-True (@(Get-ChildItem -LiteralPath (Join-Path $ModRoot 'Localize') -Recurse -File | Where-Object {$_.Extension -notin '.xml','.txt'}).Count -eq 0) 'Runtime localization directories contain only intended XML/text files'

$editorConfig=$editor.GetType('LORModingBase.DM.Config').GetField('config',$static).GetValue($null)
$editorConfig.LORFolderPath=$GameRoot
Invoke-Editor 'DM.Config' 'InitGameResourcePaths' | Out-Null
Invoke-Editor 'DM.LocalizeCore' 'LoadAllDatas' | Out-Null
Invoke-Editor 'DM.GameInfos' 'LoadAllDatas' | Out-Null
$editor.GetType('LORModingBase.DM.Config').GetField('CurrentWorkingDirectory',$static).SetValue($null,$ModRoot)
Invoke-Editor 'DM.Config' 'LoadExistingModFilesIntoEditData' | Out-Null
$warnings=[string](Invoke-Editor 'DM.CheckDatas' 'CheckAllDatas')
Assert-True ([string]::IsNullOrWhiteSpace($warnings)) ('Editor validates the entire generated workspace: '+$warnings)
$coreData=[LORModingBase.DM.XmlData]::new([string](Join-Path $ModRoot 'Data\EquipPage_Librarian.xml'))
$coreData.rootDataNode.GetXmlDataNodesByPath('Book')[0].SetXmlInfoByPath('Episode','2147483648') | Out-Null
$checks=[Collections.Generic.List[string]]::new();$checks.Add('Book/Episode#BI')
$editor.GetType('LORModingBase.DM.CheckDatas').GetField('LOG_DATA',$static).SetValue($null,'')
Invoke-Editor 'DM.CheckDatas' 'CheckDatasBySyntaxCheckStrings' @('Book','Book$ID',$coreData.rootDataNode,$checks,$true) | Out-Null
$errorText=$editor.GetType('LORModingBase.DM.CheckDatas').GetField('LOG_DATA',$static).GetValue($null)
Assert-True ($errorText.Contains('0x03')) 'Integer overflow is rejected while the valid Episode=-1 passed workspace validation'
Write-Output ('PASS COUNT: '+$script:passed)
