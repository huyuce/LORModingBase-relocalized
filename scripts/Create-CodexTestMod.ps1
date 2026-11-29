param(
    [string]$ApplicationPath = (Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'),
    [string]$GameRoot = 'G:\SteamLibrary\steamapps\common\Library Of Ruina',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot ('..\outputs\regression\codex-reception-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))),
    [switch]$OpenEditor
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding($false)
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$ApplicationPath = [IO.Path]::GetFullPath($ApplicationPath)
$packageId = 'codex.lormodingbase.reception.20261128'
$modName = 'codex测试模组'
$workspace = [IO.Path]::Combine($OutputDirectory, $modName)
$destination = [IO.Path]::Combine($GameRoot, 'LibraryOfRuina_Data', 'Mods', $modName)
if (Test-Path -LiteralPath $destination) { throw ('Target already exists; preserve it before generating another copy: ' + $destination) }
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$app = [Reflection.Assembly]::LoadFrom($ApplicationPath)
[Windows.Application]::ResourceAssembly = $app
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static'
$instance = [Reflection.BindingFlags]'Public,NonPublic,Instance'

function Invoke-Editor([string]$Type,[string]$Method,[object[]]$Arguments=@()) {
    return ,$app.GetType('LORModingBase.'+$Type,$true).GetMethod($Method,$flags).Invoke($null,$Arguments)
}
function Set-Editor([string]$Type,[string]$Name,$Value) {
    $app.GetType('LORModingBase.'+$Type,$true).GetField($Name,$flags).SetValue($null,$Value)
}
function Get-Editor([string]$Type,[string]$Name) {
    return ,$app.GetType('LORModingBase.'+$Type,$true).GetField($Name,$flags).GetValue($null)
}
function Save-EditorXml([string]$Relative,[string]$Xml) {
    $inputPath = [IO.Path]::Combine($OutputDirectory,'xml-input',[IO.Path]::GetFileName($Relative)+'.'+[Guid]::NewGuid().ToString('N')+'.xml')
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($inputPath)) | Out-Null
    [IO.File]::WriteAllText($inputPath,$Xml,(New-Object Text.UTF8Encoding($false)))
    $data = [LORModingBase.DM.XmlData]::new([string]$inputPath)
    $data.SaveNodeData([IO.Path]::Combine($workspace,$Relative))
    Write-Output ('EDITOR XML SAVE: '+$Relative)
}
function New-Block([string]$Path,[string[]]$Parameters=@()) {
    $block = (Invoke-Editor 'DLLEditor.CodeBlockDataManagement' 'GetBaseBlockFromTargetPathOrTitle' @($Path)).Copy()
    for ($i=0;$i -lt $Parameters.Count;$i++) {$block.inputtedParameterList[$i]=$Parameters[$i]}
    return ,$block
}
function New-ProbeBlock([string]$Event,[string]$Detail='') {
    $block = [LORModingBase.DLLEditor.CodeBlock]::new()
    $block.type='ACTION'; $block.title='日志探针 / Debug probe: '+$Event
    $block.description='记录触发时的生命、光芒、手牌和附加上下文 / Record lifecycle state.'
    $block.codes='Probe.UnitEvent("'+$Event+'", this.owner, "'+$Detail+'");'
    return ,$block
}
function Add-Hook($Root,[string]$Path,[object[]]$Children) {
    $hook=New-Block $Path
    foreach($child in $Children) {$hook.subCodeBlocks.Add($child)}
    $Root.subCodeBlocks.Add($hook)
}
function Save-Module([string]$Name,$Blocks) {
    $projectPath=[IO.Path]::Combine($workspace,'SourceFiles',$Name+'.json')
    $saveMethod=$app.GetType('LORModingBase.Tools.JsonFile').GetMethod('SaveJsonFile',$flags).MakeGenericMethod($Blocks.GetType())
    $saveMethod.Invoke($null,[object[]]@($projectPath,$Blocks)) | Out-Null
    $editor = [Activator]::CreateInstance($app.GetType('LORModingBase.DLLEditor.DLLEditorMainWindow'),[object[]]@($Name,$null,$Blocks))
    $source=[string]$editor.FindName('TbxTextEditor').Text
    [IO.File]::WriteAllText([IO.Path]::Combine($workspace,'Source',$Name+'.cs'),$source,(New-Object Text.UTF8Encoding($false)))
    $editor.Close()
    return $source
}

# Use an isolated editor profile; the user's existing settings are preserved.
$profile=[IO.Path]::Combine($OutputDirectory,'editor-profile')
[IO.Directory]::CreateDirectory($profile) | Out-Null
foreach($item in @(@('USER_DATA_DIRECTORY',$profile),@('CONFIG',[IO.Path]::Combine($profile,'config.json')),
    @('DIC_EXPORT_DATAS',[IO.Path]::Combine($profile,'exportedModes')),@('DEBUG_TEST',[IO.Path]::Combine($profile,'debug.txt')))) {
    Set-Editor 'DS.PROGRAM_PATHS' $item[0] ([string]$item[1])
}
$configuration=@{LORFolderPath=$GameRoot;DLLCompilerPath=[IO.Path]::Combine([IO.Path]::GetDirectoryName($ApplicationPath),'compiler','csc.exe');isFirstLaunch=$false;isDirectBaseModeExport=$true;localizeOption='cn';nameSpaceToUse='CodexReceptionProbe';criticalPageTextMode='cn';cardTextMode='cn';stageTextMode='cn';enemyTextMode='cn';dropBookTextMode='cn'}
[IO.File]::WriteAllText([IO.Path]::Combine($profile,'config.json'),($configuration|ConvertTo-Json))
$application=[Activator]::CreateInstance($app.GetType('LORModingBase.App'))
$application.InitializeComponent();$application.ShutdownMode=[Windows.ShutdownMode]::OnExplicitShutdown
$main=[Activator]::CreateInstance($app.GetType('LORModingBase.MainWindow'))
$application.MainWindow=$main
$main.WindowStartupLocation=[Windows.WindowStartupLocation]::Manual
$main.Left=-10000;$main.Top=-10000;$main.ShowInTaskbar=$false
$main.Show();$main.Hide()
Set-Editor 'DM.Config' 'IsLoadingWorkspace' $true
Invoke-Editor 'DM.Config' 'CreateModFolderStructure' @($workspace) | Out-Null
Set-Editor 'DM.Config' 'CurrentWorkingDirectory' $workspace

Save-EditorXml 'Data\StageInfo.xml' @'
<StageXmlRoot><Version>1.1</Version><Stage id="930401">
<Name>Codex 接待测试 / Codex Reception Test</Name>
<Wave><Unit>930301</Unit><Formation>1</Formation><FormationType>Default</FormationType><AvailableUnit>3</AvailableUnit></Wave>
<StageType>Invitation</StageType><FloorNum>1</FloorNum><Chapter>1</Chapter>
<Invitation Combine="BookRecipe"><Book Pid="@origin">31</Book></Invitation>
<Condition><Level>0</Level></Condition><IsChapterLast>false</IsChapterLast><StoryType>Chapter1</StoryType><invitationtype>false</invitationtype>
</Stage></StageXmlRoot>
'@
$passiveNames=@('供能探针 / Battery Probe','训练探针 / Training Probe','修复探针 / Repair Probe')
$passiveDescriptions=@('每幕开始时恢复1点光芒并抽取1张书页。 / At scene start, recover 1 Light and draw 1 page.','所有骰子威力+1。 / All dice gain +1 Power.','攻击命中时恢复1点体力。 / On a successful hit, recover 1 HP.')
$scripts=@('CodexProbe_Battery','CodexProbe_Training','CodexProbe_Repair')
$passiveBody=''
for($i=0;$i -lt 3;$i++) {$passiveBody+='<Passive ID="'+(930601+$i)+'"><Name>'+$passiveNames[$i]+'</Name><Desc>'+$passiveDescriptions[$i]+'</Desc><Rarity>Rare</Rarity><Cost>1</Cost><Script>'+$scripts[$i]+'</Script><CanGivePassive>true</CanGivePassive><CanReceivePassive>true</CanReceivePassive></Passive>'}
Save-EditorXml 'Data\PassiveList.xml' ('<PassiveXmlRoot>'+ $passiveBody+'</PassiveXmlRoot>')
foreach($book in @(@(930201,45,24,3,'测试来宾之页 / Probe Guest Page'),@(930202,55,30,4,'探针记录员之页 / Probe Recorder Page'))) {
    $body='<Book ID="'+$book[0]+'"><Name>'+$book[4]+'</Name><TextId>-1</TextId><BookIcon>Chapter1</BookIcon><EquipEffect><HP>'+$book[1]+'</HP><Break>'+$book[2]+'</Break><SpeedMin>1</SpeedMin><Speed>'+$book[3]+'</Speed><MaxPlayPoint>3</MaxPlayPoint><StartPlayPoint>3</StartPlayPoint>'
    foreach($resist in @('SResist','PResist','HResist','SBResist','PBResist','HBResist')) {$body+='<'+$resist+'>Normal</'+$resist+'>'}
    foreach($id in 930601..930603) {$body+='<Passive Pid="'+$packageId+'">'+$id+'</Passive>'}
    $body+='</EquipEffect><Rarity>Unique</Rarity><CharacterSkin>Lenny</CharacterSkin><CharacterSkinType>Lor</CharacterSkinType><SkinGender>N</SkinGender><Chapter>1</Chapter><Episode>-1</Episode><RangeType>Hybrid</RangeType><NotEquip>false</NotEquip><RandomFace>false</RandomFace><SpeedDiceNum>1</SpeedDiceNum><SuccessionPossibleNumber>9</SuccessionPossibleNumber></Book>'
    $filename=if($book[0] -eq 930201){'EquipPage_Enemy.xml'}else{'EquipPage_Librarian.xml'}
    Save-EditorXml ('Data\'+$filename) ('<BookXmlRoot><Version>1.1</Version>'+$body+'</BookXmlRoot>')
}
$drops=''
foreach($level in 0..5) {$drops+='<DropTable Level="'+$level+'"><DropItem Prob="3">930501</DropItem></DropTable>'}
Save-EditorXml 'Data\EnemyUnitInfo.xml' ('<EnemyUnitClassRoot><Version>1.1</Version><Enemy ID="930301"><Name>测试来宾 / Probe Guest</Name><NameID>930301</NameID><FaceType>Skin</FaceType><MinHeight>170</MinHeight><MaxHeight>170</MaxHeight><Unknown>false</Unknown><Gender>M</Gender><Retreat>false</Retreat><BookId>930201</BookId><DeckId>930201</DeckId><BodyId>0</BodyId><Exp>1</Exp><DropBonus>0</DropBonus>'+$drops+'<AiScript /></Enemy></EnemyUnitClassRoot>')
$deck='<DeckXmlRoot><Version>1.1</Version><Deck ID="930201">'
foreach($id in @(930101,930102,930103,930101,930102,930103,930101,930102,930103)) {$deck+='<Card Pid="'+$packageId+'">'+$id+'</Card>'}
Save-EditorXml 'Data\Deck_Enemy.xml' ($deck+'</Deck></DeckXmlRoot>')
$cardNames=@('探针轻击 / Probe Tap','探针刺击 / Probe Pierce','探针防御 / Probe Guard')
$cardData=''
for($i=0;$i -lt 3;$i++) {
    $cost=if($i -eq 0){0}else{1}
    $dice=switch($i){0 {'<Behaviour Min="1" Dice="3" Type="Atk" Detail="Slash" Motion="J" MotionDefault="N" EffectRes="" Script="" ActionScript="" Desc="" />'} 1 {'<Behaviour Min="3" Dice="5" Type="Atk" Detail="Penetrate" Motion="Z" MotionDefault="N" EffectRes="" Script="" ActionScript="" Desc="" />'} 2 {'<Behaviour Min="2" Dice="4" Type="Def" Detail="Guard" Motion="G" MotionDefault="N" EffectRes="" Script="" ActionScript="" Desc="" /><Behaviour Min="1" Dice="2" Type="Atk" Detail="Hit" Motion="H" MotionDefault="N" EffectRes="" Script="" ActionScript="" Desc="" />'}}
    $cardData+='<Card ID="'+(930101+$i)+'"><Name>'+$cardNames[$i]+'</Name><TextId>-1</TextId><Artwork>Zwei'+(2+$i)+'.png</Artwork><Rarity>Common</Rarity><Spec Range="Near" Cost="'+$cost+'" Affection="One" EmotionLimit="0" /><Script /><ScriptDesc /><BehaviourList>'+$dice+'</BehaviourList><Chapter>1</Chapter><Priority>0</Priority><Category>None</Category><MaxNum>150</MaxNum></Card>'
}
Save-EditorXml 'Data\CardInfo.xml' ('<DiceCardXmlRoot><Version>1.1</Version>'+$cardData+'</DiceCardXmlRoot>')
Save-EditorXml 'Data\Dropbook.xml' '<BookUseXmlRoot><Version>1.1</Version><BookUse ID="930501"><Name>测试来宾之书 / Book of the Probe Guest</Name><BookIcon>Chapter1</BookIcon><Chapter>1</Chapter><BookValue>1</BookValue><EquipProb>0.5</EquipProb><DropNum>8</DropNum><DropItem Type="Equip">930202</DropItem></BookUse></BookUseXmlRoot>'
Save-EditorXml 'Data\CardDropTable.xml' '<CardDropTableXmlRoot><Version>1.1</Version><DropTable ID="930501"><Card>930101</Card><Card>930102</Card><Card>930103</Card></DropTable></CardDropTableXmlRoot>'
Save-EditorXml 'Data\BookStory.xml' '<BookDescRoot><bookDescList><BookDesc BookID="930202"><BookName>探针记录员之页 / Probe Recorder Page</BookName><TextList><Desc>用于检查接待、掉落、书页与中英文文本。 / A test page for reception, rewards and bilingual text.</Desc></TextList><PassiveList /></BookDesc></bookDescList></BookDescRoot>'

& (Join-Path $PSScriptRoot 'Export-CodexLocalization.ps1') -ModRoot $workspace -ApplicationPath $ApplicationPath -OutputDirectory ([IO.Path]::Combine($OutputDirectory,'locale-export'))

$manifestPath=[IO.Path]::Combine($workspace,'StageModInfo.xml')
[xml]$manifest=[IO.File]::ReadAllText($manifestPath)
$manifest.NormalInvitation.Workshop.ID=$packageId
$manifest.NormalInvitation.Workshop.Title=$modName
$manifest.NormalInvitation.Workshop.Description='单波次、单敌人，中英文本、三被动、舞台/BGM和烧书流程探针。 / One wave, one guest, three modular passives and diagnostic logs.'
foreach($entry in $manifest.NormalInvitation.InvitationFile.ChildNodes) {$entry.SetAttribute('Exist',([IO.File]::Exists([IO.Path]::Combine($workspace,$entry.Path.TrimStart('\','/')))).ToString().ToLowerInvariant())}
$manifest.Save($manifestPath)
Invoke-Editor 'DM.Config' 'LoadExistingModFilesIntoEditData' | Out-Null
Invoke-Editor 'DLLEditor.CodeBlockDataManagement' 'LoadData' | Out-Null

$blocks=[Collections.Generic.List[LORModingBase.DLLEditor.CodeBlock]]::new()
$battery=New-Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE' @('CodexProbe_Battery')
Add-Hook $battery 'BASE_PASSIVE_CODES/BASE_ON_WAVE_START' @((New-ProbeBlock 'PASSIVE_WAVE' 'Battery 930601'))
$before=New-ProbeBlock 'BATTERY_BEFORE' 'recover Light 1; draw page 1'
$draw=[LORModingBase.DLLEditor.CodeBlock]::new();$draw.type='ACTION';$draw.title='抽取书页 / Draw page';$draw.codes='this.owner.allyCardDetail.DrawCards({{0}});';$draw.parameterList.Add('数量 / Amount');$draw.inputtedParameterList.Add('1')
Add-Hook $battery 'BASE_PASSIVE_CODES/BASE_ON_ROUND_START' @($before,(New-Block 'ACTION_PASSIVE_CODES/ACTION_PLAY_POINT' @('RecoverPlayPoint','1')),$draw,(New-ProbeBlock 'BATTERY_AFTER'))
Add-Hook $battery 'BASE_PASSIVE_CODES/BASE_ON_USE_CARD' @((New-ProbeBlock 'PAGE_USED' 'Battery sees a combat page'),(New-ProbeBlock 'PAGE_ID'))
$battery.subCodeBlocks[$battery.subCodeBlocks.Count-1].subCodeBlocks[1].codes='Probe.UnitEvent("PAGE_ID", this.owner, "id=" + curCard.card.GetID() + " target=" + Probe.Unit(curCard.target));'
Add-Hook $battery 'BASE_PASSIVE_CODES/BASE_ON_DIE' @((New-ProbeBlock 'GUEST_DIED' 'Battery death callback'))
$blocks.Add($battery)
$power=New-Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE' @('CodexProbe_Training')
Add-Hook $power 'BASE_PASSIVE_CODES/BASE_ON_BEFORE_ROLL_DICE' @((New-ProbeBlock 'POWER_BEFORE' '+1 all dice'),(New-Block 'ACTION_PASSIVE_CODES/ACTION_ADD_BONUS_TO_DICE' @('power','1')),(New-ProbeBlock 'POWER_APPLIED'))
$blocks.Add($power)
$repair=New-Block 'BASE_PASSIVE_CODES/BASE_KEY_CARD_PASSIVE' @('CodexProbe_Repair')
Add-Hook $repair 'BASE_PASSIVE_CODES/BASE_ON_SUCCEEDED_ATTACK' @((New-ProbeBlock 'REPAIR_BEFORE' '+1 HP on hit'),(New-Block 'ACTION_PASSIVE_CODES/ACTION_RECOVER' @('RecoverHP','1')),(New-ProbeBlock 'REPAIR_AFTER'))
Add-Hook $repair 'BASE_PASSIVE_CODES/BASE_ON_ROUND_END' @((New-ProbeBlock 'SCENE_END'))
$blocks.Add($repair)
Save-Module 'CodexModularPassives' $blocks | Out-Null

$sourcePath=[IO.Path]::Combine($PSScriptRoot,'..','tests','fixtures','CodexReception','ProbeSupport.cs')
$support=[IO.File]::ReadAllText($sourcePath)
$supportBlock=[LORModingBase.DLLEditor.CodeBlock]::new();$supportBlock.type='BASE';$supportBlock.title='完整接待流程探针 / Reception diagnostics'
$supportBlock.codes=[regex]::Match($support,'(?s)namespace CodexReceptionProbe\s*\{(.*)\}\s*$').Groups[1].Value
foreach($match in [regex]::Matches($support,'(?m)^using ([\w.]+);')) {$supportBlock.usings.Add($match.Groups[1].Value)}
$blocks.Add($supportBlock)

# Read the real one-click template, substitute its parameters, and preserve it in the node project.
$templatePath=[IO.Path]::Combine([IO.Path]::GetDirectoryName($ApplicationPath),'autoGenerateCodeBlock','CustomStageWithWave.txt')
$mapCode=[IO.File]::ReadAllText($templatePath).Replace("`r`n","`n")
$parameters=@('CodexReceptionProbe',($packageId+'.map'),'CodexProbeMap','930401','Resource/InvitationMap/CodexProbeMap/Background.png','Resource/InvitationMap/CodexProbeMap/Floor.png','Resource/InvitationMap/CodexProbeMap/CodexTestBgm.wav','1')
for($i=0;$i -lt $parameters.Count;$i++) {$mapCode=$mapCode.Replace('{{'+$i+'}}',$parameters[$i])}
$mapCode=$mapCode.Replace('base.OnInitializeMod();','base.OnInitializeMod(); Probe.Initialize();')
$mapCode=$mapCode.Replace('_initialized = true;','_initialized = true; Probe.Event("MAP_PATCH_READY", "package=" + _packageId + " map=" + MapName + " wave=" + TargetWave);')
$mapCode=$mapCode.Replace('MapManager mapManager = _mapInfo.CreateMapManager();','Probe.Event("MAP_CREATE", MapName); MapManager mapManager = _mapInfo.CreateMapManager();')
$mapCode=$mapCode.Replace('sceneRoot.InitInvitationMap(mapManager);','sceneRoot.InitInvitationMap(mapManager); Probe.Event("MAP_REGISTERED", mapManager.name);')
$mapCode=$mapCode.Replace('sceneRoot.ChangeToSpecialMap(MapName, playEffect, true);','sceneRoot.ChangeToSpecialMap(MapName, playEffect, true); Probe.MapState("MAP_SWITCH");')
$mapCode=$mapCode.Replace('_pendingBgmPaths = new List<string>(bgmPaths);','_pendingBgmPaths = new List<string>(bgmPaths); Probe.Event("AUDIO_QUEUED", "active=" + base.isActiveAndEnabled + " files=" + string.Join(",", bgmPaths.ToArray()));')
$mapCode=$mapCode.Replace('base.StartCoroutine(LoadAudioFilesRoutine(paths));','Probe.Event("AUDIO_LOAD_START", "active=" + base.isActiveAndEnabled); base.StartCoroutine(LoadAudioFilesRoutine(paths));')
$mapCode=$mapCode.Replace('yield return www.SendWebRequest();','yield return www.SendWebRequest(); Probe.Event("AUDIO_REQUEST_DONE", "path=" + path + " networkError=" + www.isNetworkError + " httpError=" + www.isHttpError + " error=" + www.error);')
$mapCode=$mapCode.Replace('audioClip.name = Path.GetFileName(path);','audioClip.name = Path.GetFileName(path); Probe.Event("AUDIO_DECODED", "clip=" + audioClip.name + " seconds=" + audioClip.length + " samples=" + audioClip.samples);')
$mapCode=$mapCode.Replace('_lastTheme = _currentTheme;','_lastTheme = _currentTheme; Probe.Event("BGM_ASSIGNED", audioClip.name);')
$mapCode=$mapCode.Replace('spriteRenderer.sprite = Sprite.Create(texture, rect, pivot, pixelsPerUnit, 0U, SpriteMeshType.FullRect);','spriteRenderer.sprite = Sprite.Create(texture, rect, pivot, pixelsPerUnit, 0U, SpriteMeshType.FullRect); Probe.Event("IMAGE_APPLIED", "file=" + path + " size=" + texture.width + "x" + texture.height);')
$mapCode=$mapCode.Replace("private static void LogError(Exception ex)`n        {","private static void LogError(Exception ex)`n        {`n            Probe.Event(""MAP_ERROR"", ex.ToString());")
$mapBlock=[LORModingBase.DLLEditor.CodeBlock]::new();$mapBlock.type='BASE';$mapBlock.title='一键舞台/BGM模板 + 日志 / Map template with probes'
$mapBlock.codes=[regex]::Match($mapCode,'(?s)namespace CodexReceptionProbe\s*\{(.*)\}\s*$').Groups[1].Value
foreach($match in [regex]::Matches($mapCode,'(?m)^using ([\w.]+);')) {$mapBlock.usings.Add($match.Groups[1].Value)}
$blocks.Add($mapBlock)
$localeTemplatePath=[IO.Path]::Combine([IO.Path]::GetDirectoryName($ApplicationPath),'autoGenerateCodeBlock','LocalizationSupport.txt')
$localeSource=[IO.File]::ReadAllText($localeTemplatePath).Replace('{{0}}','CodexReceptionProbe').Replace('{{1}}',$packageId)
$localeBlock=[LORModingBase.DLLEditor.CodeBlock]::new();$localeBlock.type='BASE';$localeBlock.title='游戏语言切换支持'
$localeBlock.codes=[regex]::Match($localeSource,'(?s)namespace CodexReceptionProbe\s*\{(.*)\}\s*$').Groups[1].Value
foreach($match in [regex]::Matches($localeSource,'(?m)^using ([\w.]+);')){$localeBlock.usings.Add($match.Groups[1].Value)}
$blocks.Add($localeBlock)
$generatedSource=Save-Module 'CodexReceptionProbe' $blocks
$compileArguments=[object[]]@($generatedSource,'CodexReceptionProbe',$null)
$compiled=$app.GetType('LORModingBase.DLLEditor.CompileDLL').GetMethod('TryCompile',$flags).Invoke($null,$compileArguments)
[IO.File]::WriteAllText([IO.Path]::Combine($OutputDirectory,'compile.log'),[string]$compileArguments[2])
if(!$compiled) {throw [string]$compileArguments[2]}
Write-Output $compileArguments[2]

$assets=[IO.Path]::Combine($GameRoot,'LibraryOfRuina_Data','Mods','测试工程','Resource','InvitationMap','测试工程')
$mapFolder=[IO.Path]::Combine($workspace,'Resource','InvitationMap','CodexProbeMap')
[IO.Directory]::CreateDirectory($mapFolder) | Out-Null
Copy-Item -LiteralPath ([IO.Path]::Combine($assets,'Background.png')) -Destination $mapFolder
Copy-Item -LiteralPath ([IO.Path]::Combine($assets,'Floor.png')) -Destination $mapFolder
Copy-Item -LiteralPath ([IO.Path]::Combine($assets,'BGM1.wav')) -Destination ([IO.Path]::Combine($mapFolder,'CodexTestBgm.wav'))
foreach($art in @('Zwei2.png','Zwei3.png','Zwei4.png')) {
    Copy-Item -LiteralPath ([IO.Path]::Combine($PSScriptRoot,'..','workshop','ModSample','Resource','CombatPageArtwork',$art)) -Destination ([IO.Path]::Combine($workspace,'Resource','CombatPageArtwork',$art))
}
$stageData=Get-Editor 'DM.EditGameData_StageInfo' 'StaticStageInfo'
$stageNode=$stageData.rootDataNode.GetXmlDataNodesByPath('Stage')[0]
$stageNode.SetXmlInfoByPath('MapInfo','CodexProbeMap') | Out-Null
$stageData.SaveNodeData([IO.Path]::Combine($workspace,'Data','StageInfo.xml'))
[IO.File]::WriteAllText([IO.Path]::Combine($workspace,'Source','TemplateParameters.json'),($parameters|ConvertTo-Json),(New-Object Text.UTF8Encoding($false)))
Copy-Item -LiteralPath $sourcePath -Destination ([IO.Path]::Combine($workspace,'Source','ProbeSupport.cs'))
Copy-Item -LiteralPath ([IO.Path]::Combine($PSScriptRoot,'..','tests','fixtures','CodexReception','README.txt')) -Destination ([IO.Path]::Combine($workspace,'测试说明.txt'))

# Reopen through the actual editor import path before deployment.
Set-Editor 'DM.Config' 'IsLoadingWorkspace' $false
$main.ReloadCurrentWorkingSpaceAfterOptionChanged()
foreach($pair in @(@('DM.EditGameData_StageInfo','StaticStageInfo','Stage',1),@('DM.EditGameData_EnemyInfo','StaticEnemyUnitInfo','Enemy',1),@('DM.EditGameData_CardInfos','StaticCard','Card',3))) {
    $data=Get-Editor $pair[0] $pair[1]
    if($data.rootDataNode.GetXmlDataNodesByPath($pair[2]).Count -ne $pair[3]) {throw ('Editor roundtrip count failed: '+$pair[2])}
}
Copy-Item -LiteralPath $workspace -Destination $destination -Recurse
Set-Editor 'DM.Config' 'CurrentWorkingDirectory' $destination
$main.ReloadCurrentWorkingSpaceAfterOptionChanged()
[IO.File]::WriteAllText([IO.Path]::Combine($OutputDirectory,'deployment.txt'),$destination)
Write-Output ('DEPLOYED: '+$destination)
if($OpenEditor) {
    $main.Title='LOR Moding Base — codex测试模组（验收工程）'
    $main.Left=100;$main.Top=70;$main.ShowInTaskbar=$true
    $application.ShutdownMode=[Windows.ShutdownMode]::OnMainWindowClose
    $main.Show()
    $application.Run() | Out-Null
} else {$main.Close();$application.Shutdown()}
