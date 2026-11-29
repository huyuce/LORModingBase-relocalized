param(
    [string]$ApplicationPath = (Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\bin\Release\LORModingBase.exe'),
    [string]$GameRoot = 'G:\SteamLibrary\steamapps\common\Library Of Ruina',
    [string]$OutputDirectory = (Join-Path $env:TEMP ('LORModingBase-Regression-' + [Guid]::NewGuid().ToString('N'))),
    [switch]$SkipHookCompilation,
    [switch]$OnlyHookCompilation
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding($false)
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$ApplicationPath = [IO.Path]::GetFullPath($ApplicationPath)
$app = [Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($ApplicationPath))
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static'
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$script:passed = 0

function Assert-True([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw ('FAIL: ' + $Message) }
    $script:passed++
    Write-Output ('PASS: ' + $Message)
}
function Get-Static([string]$Type, [string]$Name) {
    $target = $app.GetType($Type, $true)
    $field = $target.GetField($Name, $flags)
    if ($field) { return ,$field.GetValue($null) }
    return ,$target.GetProperty($Name, $flags).GetValue($null, $null)
}
function Set-Static([string]$Type, [string]$Name, $Value) {
    $target = $app.GetType($Type, $true)
    $field = $target.GetField($Name, $flags)
    if ($field) { $field.SetValue($null, $Value) }
    else { $target.GetProperty($Name, $flags).SetValue($null, $Value, $null) }
}
function Invoke-Static([string]$Type, [string]$Name, [object[]]$Arguments = @()) {
    return ,$app.GetType($Type, $true).GetMethod($Name, $flags).Invoke($null, $Arguments)
}
function Write-Fixture([string]$Name, [string]$Xml) {
    $path = [IO.Path]::Combine($OutputDirectory, $Name)
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
    [IO.File]::WriteAllText($path, $Xml, (New-Object Text.UTF8Encoding($false)))
    return $path
}
function Test-Compile([string]$Code, [string]$Name) {
    [object[]]$arguments = @($Code, $Name, $null)
    $success = $app.GetType('LORModingBase.DLLEditor.CompileDLL').GetMethod('TryCompile', $flags).Invoke($null, $arguments)
    $script:compileLog = [string]$arguments[2]
    [IO.File]::WriteAllText((Join-Path $OutputDirectory ($Name + '.log')), $script:compileLog)
    return [bool]$success
}
function Get-XmlSignature([Xml.XmlElement]$Element) {
    $copy = $Element.CloneNode($true)
    function Normalize-XmlNode([Xml.XmlElement]$Node) {
        foreach ($child in @($Node.ChildNodes)) {
            if ($child.NodeType -eq [Xml.XmlNodeType]::CDATA) {
                $Node.ReplaceChild($Node.OwnerDocument.CreateTextNode($child.Value), $child) | Out-Null
            } elseif ($child.NodeType -eq [Xml.XmlNodeType]::Element) {
                Normalize-XmlNode $child
            }
        }
        $Node.Normalize()
        $Node.IsEmpty = $false
    }
    Normalize-XmlNode $copy
    return $copy.OuterXml
}

if (!$OnlyHookCompilation) {
$fixture = Write-Fixture 'xml\input.xml' '<Root xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" custom="keep"><Name><![CDATA[<color=red>name</color>]]></Name><Mixed>before<Part v="1">middle</Part>after</Mixed></Root>'
$data = [LORModingBase.DM.XmlData]::new([string]$fixture)
$roundtrip = [IO.Path]::Combine($OutputDirectory, 'xml', 'output.xml')
$data.SaveNodeData($roundtrip)
[xml]$saved = [IO.File]::ReadAllText($roundtrip)
Assert-True ($saved.Root.GetAttribute('custom') -eq 'keep') 'Root metadata survives XML roundtrip'
Assert-True ($saved.Root.Name -eq '<color=red>name</color>') 'CDATA text survives XML roundtrip'
Assert-True ($saved.Root.Mixed.InnerText -eq 'beforemiddleafter' -and $saved.Root.Mixed.Part.v -eq '1') 'Mixed XML content keeps order and child attributes'
$childAttributes = [Collections.Generic.Dictionary[string,string]]::new()
$childAttributes.Add('Pid', '@origin')
$data.rootDataNode.SetXmlInfoByPath('Name', 'new', $childAttributes) | Out-Null
Assert-True ($data.rootDataNode.subNodes[0].attribute['Pid'] -eq '@origin' -and !$data.rootDataNode.attribute.ContainsKey('Pid')) 'Reference attributes update the child node'

$first = Write-Fixture 'split\librarian.xml' '<BookXmlRoot><Version>1.1</Version><Book ID="1"><Name>Librarian</Name></Book></BookXmlRoot>'
$second = Write-Fixture 'split\enemy.xml' '<BookXmlRoot><Version>1.1</Version><Book ID="2"><Name>Enemy</Name></Book></BookXmlRoot>'
$paths = [Collections.Generic.List[string]]::new()
$paths.Add($first); $paths.Add($second)
$split = [LORModingBase.DM.XmlData]::new($paths)
$enemyCopy = $split.rootDataNode.GetXmlDataNodesByPath('Book')[1].Copy()
$enemyCopy.attribute['ID'] = '3'
$split.rootDataNode.subNodes.Add($enemyCopy)
$newBook = [LORModingBase.DM.XmlDataNode]::new('Book', 'ID', '4')
$split.rootDataNode.subNodes.Add($newBook)
$split.SaveNodeData($first)
[xml]$firstXml = [IO.File]::ReadAllText($first)
[xml]$secondXml = [IO.File]::ReadAllText($second)
Assert-True (($firstXml.BookXmlRoot.Book.ID -join ',') -eq '1,4') 'New entries save to the primary source only'
Assert-True (($secondXml.BookXmlRoot.Book.ID -join ',') -eq '2,3') 'Copied enemy entries retain source ownership'
Assert-True ([IO.File]::Exists($first + '.bak') -and [IO.File]::Exists($second + '.bak')) 'Save keeps previous files as backups'
$firstBefore = [IO.File]::ReadAllText($first)
$secondBefore = [IO.File]::ReadAllText($second)
$enemyCopy.name = 'invalid element name'
$rejected = $false
try { $split.SaveNodeData($first) } catch { $rejected = $true }
Assert-True ($rejected -and [IO.File]::ReadAllText($first) -eq $firstBefore -and [IO.File]::ReadAllText($second) -eq $secondBefore) 'Serialization errors leave all source files unchanged'
$enemyCopy.name = 'Book'
$split.rootDataNode.GetXmlDataNodesByPath('Book')[0].SetXmlInfoByPath('Name', 'Changed first') | Out-Null
$split.rootDataNode.GetXmlDataNodesByPath('Book')[1].SetXmlInfoByPath('Name', 'Changed second') | Out-Null
$locked = [IO.File]::Open($second, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
$rejected = $false
try { $split.SaveNodeData($first) } catch { $rejected = $true } finally { $locked.Dispose() }
Assert-True ($rejected -and [IO.File]::ReadAllText($first) -eq $firstBefore -and [IO.File]::ReadAllText($second) -eq $secondBefore) 'A locked source rolls back files already published in the group'
$bad = Write-Fixture 'split\broken.xml' 'not XML'
$badPaths = [Collections.Generic.List[string]]::new()
$badPaths.Add($bad); $badPaths.Add($first)
$rejected = $false
try { [LORModingBase.DM.XmlData]::new($badPaths) | Out-Null } catch { $rejected = $_.Exception.ToString().Contains('broken.xml') }
Assert-True $rejected 'Malformed imports report the file instead of silently duplicating entries'

$config = Get-Static 'LORModingBase.DM.Config' 'config'
$config.LORFolderPath = $GameRoot
$config.DLLCompilerPath = Invoke-Static 'LORModingBase.DM.Dependencies' 'FindCompiler' @('')
Assert-True ($config.DLLCompilerPath -eq [IO.Path]::Combine([IO.Path]::GetDirectoryName($ApplicationPath), 'compiler', 'csc.exe')) 'Bundled Roslyn is selected without Visual Studio'
Invoke-Static 'LORModingBase.DM.Config' 'InitGameResourcePaths' | Out-Null
Invoke-Static 'LORModingBase.DM.GameInfos' 'LoadAllDatas' | Out-Null
Invoke-Static 'LORModingBase.DM.Config' 'ResetEditDataToGameBase' | Out-Null
Assert-True ([Object]::ReferenceEquals((Get-Static 'LORModingBase.DM.EditGameData_BookInfos' 'StaticDropBook'), (Get-Static 'LORModingBase.DM.EditGameData_DropBookInfo' 'StaticDropBookInfo'))) 'Core-page and drop editors share drop data'
Assert-True ([Object]::ReferenceEquals((Get-Static 'LORModingBase.DM.EditGameData_CardInfos' 'StaticCardDropTable'), (Get-Static 'LORModingBase.DM.EditGameData_DropBookInfo' 'StaticCardDropTableInfo'))) 'Card and drop editors share card-drop data'
$createdBook = Invoke-Static 'LORModingBase.DM.EditGameData_BookInfos' 'MakeNewStaticEquipPageBase'
Assert-True ($createdBook -ne $null -and @($createdBook.GetXmlDataNodesByPath('EquipEffect/Passive') | Where-Object {$_.GetAttributesSafe('Pid') -ne '@origin'}).Count -eq 0) 'New core pages keep inherited vanilla passives in the original package'
$newWorkspace = [IO.Path]::Combine($OutputDirectory, 'workspace & escaped')
Invoke-Static 'LORModingBase.DM.Config' 'CreateModFolderStructure' @($newWorkspace) | Out-Null
[xml]$createdManifest = [IO.File]::ReadAllText([IO.Path]::Combine($newWorkspace, 'StageModInfo.xml'))
Assert-True ($createdManifest.NormalInvitation.Workshop.ID -eq 'workspace & escaped' -and [IO.Directory]::Exists([IO.Path]::Combine($newWorkspace,'Assemblies'))) 'New workspace has standard folders and an escaped valid manifest'

foreach ($mod in Get-ChildItem -LiteralPath (Join-Path $repo 'workshop') -Directory) {
    $copy = [IO.Path]::Combine($OutputDirectory, 'imports', $mod.Name)
    foreach ($file in Get-ChildItem -LiteralPath $mod.FullName -Recurse -File | Where-Object {$_.Extension -in '.xml','.txt'}) {
        $target = [IO.Path]::Combine($copy, $file.FullName.Substring($mod.FullName.Length + 1))
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
        [IO.File]::Copy($file.FullName, $target, $true)
    }
    # 此处验证编辑器工程的往返保存；外部只读读取由 ExternalMods.Tests.ps1 单独覆盖。
    Invoke-Static 'LORModingBase.DM.Config' 'CreateModFolderStructure' @($copy) | Out-Null
    Set-Static 'LORModingBase.DM.Config' 'CurrentWorkingDirectory' $copy
    Invoke-Static 'LORModingBase.DM.Config' 'LoadExistingModFilesIntoEditData' | Out-Null
    $books = Get-Static 'LORModingBase.DM.EditGameData_BookInfos' 'StaticEquipPage'
    $beforeBooks = @{}
    foreach ($source in $books.currentXmlFilePaths) {
        if (!$source.StartsWith($copy, [StringComparison]::OrdinalIgnoreCase)) { continue }
        [xml]$doc = [IO.File]::ReadAllText($source)
        $beforeBooks[$source] = ($doc.SelectNodes('/BookXmlRoot/Book') | ForEach-Object {Get-XmlSignature $_}) -join '|'
    }
    $destination = Invoke-Static 'LORModingBase.DM.Config' 'GetStaticPathToSave' @($books, $copy, $false)
    $books.SaveNodeData($destination)
    foreach ($source in $beforeBooks.Keys) {
        [xml]$doc = [IO.File]::ReadAllText($source)
        $afterBooks = ($doc.SelectNodes('/BookXmlRoot/Book') | ForEach-Object {Get-XmlSignature $_}) -join '|'
        Assert-True ($afterBooks -eq $beforeBooks[$source]) ('Sample core-page roundtrip: ' + $mod.Name + '/' + [IO.Path]::GetFileName($source))
    }
}

$manifest = Write-Fixture 'custom\StageModInfo.xml' '<NormalInvitation><Workshop><ID>actual.package</ID></Workshop><InvitationFile><CardInfo Exist="true"><Path>\Data\MyCards.xml</Path></CardInfo></InvitationFile></NormalInvitation>'
Write-Fixture 'custom\Data\MyCards.xml' '<DiceCardXmlRoot><Card ID="900001"><Name>Imported</Name></Card></DiceCardXmlRoot>' | Out-Null
$custom = [IO.Path]::GetDirectoryName($manifest)
Set-Static 'LORModingBase.DM.Config' 'CurrentWorkingDirectory' $custom
Invoke-Static 'LORModingBase.DM.Config' 'LoadExistingModFilesIntoEditData' | Out-Null
Assert-True ((Invoke-Static 'LORModingBase.DM.Config' 'GetCurrentModPackageId') -eq 'actual.package') 'Package ID comes from Workshop/ID'
$cards = Get-Static 'LORModingBase.DM.EditGameData_CardInfos' 'StaticCard'
Assert-True ($cards.rootDataNode.GetXmlDataNodesByPath('Card').Count -eq 1) 'Import honors custom manifest paths'
$legacyCard = Write-Fixture 'legacy\StaticInfo\Card\custom-name.txt' '<DiceCardXmlRoot><Card ID="900002"><Name>Legacy card</Name></Card></DiceCardXmlRoot>'
$legacyText = Write-Fixture 'legacy\LocalizeBase\en\BattlesCards\custom-text.txt' '<BattleCardDescRoot><cardDescList><BattleCardDesc ID="900002"><Name>Legacy name</Name></BattleCardDesc></cardDescList></BattleCardDescRoot>'
$legacyRoot = [IO.Path]::Combine($OutputDirectory,'legacy')
Invoke-Static 'LORModingBase.DM.Config' 'CreateModFolderStructure' @($legacyRoot) | Out-Null
Set-Static 'LORModingBase.DM.Config' 'CurrentWorkingDirectory' $legacyRoot
$config.cardTextMode = 'en'
Invoke-Static 'LORModingBase.DM.Config' 'LoadExistingModFilesIntoEditData' | Out-Null
$legacyCards = Get-Static 'LORModingBase.DM.EditGameData_CardInfos' 'StaticCard'
Assert-True ($legacyCards.rootDataNode.GetXmlDataNodesByPath('Card').Count -eq 1) 'Legacy StaticInfo accepts XML data in arbitrarily named TXT files'
$legacyNames = Get-Static 'LORModingBase.DM.EditGameData_CardInfos' 'LocalizedBattleCards'
Assert-True ($legacyNames.rootDataNode.GetInnerTextByPath('cardDescList/BattleCardDesc/Name') -eq 'Legacy name') 'Legacy LocalizeBase texts are imported'
Assert-True ((Invoke-Static 'LORModingBase.DM.Config' 'GetCardBattleCardsTextPathToSave' @($legacyRoot,$false)) -eq $legacyText) 'Localization saves preserve the imported source path'
$legacyNames.rootDataNode.GetXmlDataNodesByPath('cardDescList/BattleCardDesc/Name')[0].innerText = 'Updated legacy name'
$legacyNames.SaveNodeData($legacyText)
Assert-True (![IO.File]::Exists($legacyText + '.bak')) 'Localization backups stay outside BaseMod text scanning directories'
$legacyBackup = [IO.Path]::Combine($legacyRoot,'Source','EditorBackups','LocalizeBase','en','BattlesCards','custom-text.txt.bak')
Assert-True ([IO.File]::Exists($legacyBackup) -and [IO.File]::ReadAllText($legacyBackup).Contains('Legacy name')) 'Relocated localization backup preserves the previous text'
[IO.File]::WriteAllText($legacyText, 'broken XML')
$rejected = $false
try { Invoke-Static 'LORModingBase.DM.Config' 'LoadCardBattleCardsTextForMode' | Out-Null } catch {$rejected = $true}
Assert-True ($rejected -and !(Get-Static 'LORModingBase.DM.Config' 'WorkspaceLoaded')) 'A corrupt localization pauses automatic saving until the workspace is reloaded'
$config.cardTextMode = 'Data'
foreach ($language in @('en','jp')) {
    $config.localizeOption = $language
    Invoke-Static 'LORModingBase.DM.Config' 'InitGameResourcePaths' | Out-Null
    Invoke-Static 'LORModingBase.DM.GameInfos' 'LoadAllDatas' | Out-Null
    Assert-True ((Get-Static 'LORModingBase.DM.GameInfos' 'localizeInfos').Count -ge 8) ('Missing game language falls back: ' + $language)
}
$config.localizeOption = 'cn'
Invoke-Static 'LORModingBase.DM.Config' 'InitGameResourcePaths' | Out-Null
Invoke-Static 'LORModingBase.DM.LocalizeCore' 'LoadAllDatas' | Out-Null
Invoke-Static 'LORModingBase.DLLEditor.CodeBlockDataManagement' 'LoadData' | Out-Null
$group = [Collections.Generic.List[string]]::new()
$group.Add('ACTION_PASSIVE_CODES')
$filtered = Invoke-Static 'LORModingBase.DLLEditor.CodeBlockDataManagement' 'GetMultipleBaseBlockFromTargetPathListOrTitle' @($group, $false)
$dictionary = Get-Static 'LORModingBase.DLLEditor.CodeBlockDataManagement' 'loadedCodeBlocks'
Assert-True ($filtered.Count -eq $dictionary['ACTION_PASSIVE_CODES'].Count -and $filtered.Count -gt 0) 'Directory whitelist expands into its actual code blocks'

$compileRoot = [IO.Path]::Combine($OutputDirectory, 'compile with spaces')
$legacySourcePath = [IO.Path]::Combine([IO.Path]::GetDirectoryName($ApplicationPath), 'output.cs')
$legacySourceHash = if ([IO.File]::Exists($legacySourcePath)) { (Get-FileHash -LiteralPath $legacySourcePath).Hash } else { $null }
[IO.Directory]::CreateDirectory($compileRoot) | Out-Null
Invoke-Static 'LORModingBase.DM.Config' 'CreateModFolderStructure' @($compileRoot) | Out-Null
Set-Static 'LORModingBase.DM.Config' 'CurrentWorkingDirectory' $compileRoot
Assert-True (Test-Compile 'public class TestCompilation {}' 'transaction') ('Valid source compiles: ' + $script:compileLog)
$dll = [IO.Path]::Combine($compileRoot, 'Assemblies', 'transaction.dll')
$dllHash = (Get-FileHash -LiteralPath $dll).Hash
Assert-True (!(Test-Compile 'not valid C#' 'transaction')) 'Invalid source fails compilation'
Assert-True ((Get-FileHash -LiteralPath $dll).Hash -eq $dllHash) 'Failed compilation preserves the last usable DLL'
Assert-True (!(Get-Static 'LORModingBase.DLLEditor.CompileDLL' 'LastCompilationSucceeded')) 'Failure status is explicit'
Assert-True (Test-Compile 'public class error_is_part_of_this_name {}' 'error-name') 'Success does not depend on searching compiler output for error text'
Assert-True (!(Test-Compile 'public class Test {}' '..\escape')) 'Invalid DLL filenames are rejected'
Assert-True (![IO.File]::Exists([IO.Path]::Combine([IO.Path]::GetDirectoryName($ApplicationPath),'resources','UnityEngine.dll'))) 'Release excludes the obsolete game-engine replacement binary'
$logFixture = Write-Fixture 'logs\Player.log' "information`nerror: sample`n"
$sharedLog = [IO.File]::Open($logFixture,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::ReadWrite)
try {
    Assert-True ((Invoke-Static 'LORModingBase.Tools.GameLog' 'ReadTail' @($logFixture)).Contains('error: sample')) 'The native log can be read while the game holds it open'
} finally { $sharedLog.Dispose() }
Assert-True ([string]::IsNullOrEmpty((Invoke-Static 'LORModingBase.DM.Dependencies' 'ResolveGameReference' @('missing.dll')))) 'Missing references are reported without copying unrelated files'
$currentLegacySourceHash = if ([IO.File]::Exists($legacySourcePath)) { (Get-FileHash -LiteralPath $legacySourcePath).Hash } else { $null }
Assert-True ($currentLegacySourceHash -eq $legacySourceHash) 'Compilation does not create or overwrite installation-directory source'

Invoke-Static 'LORModingBase.DLLEditor.CodeBlockPresetDataManagerment' 'LoadData' | Out-Null
$presets = Get-Static 'LORModingBase.DLLEditor.CodeBlockPresetDataManagerment' 'loadedCodeBlockPresets'
Assert-True ($presets.Count -eq 19) 'All 19 presets are included in the release'
$index = 0
foreach ($preset in $presets) {
    $index++
    $source = Invoke-Static 'LORModingBase.DLLEditor.CodeBlockGenerator' 'GenerateSource' @($preset.rootCodeBlocks, 'RegressionMod')
    [IO.File]::WriteAllText((Join-Path $OutputDirectory ('preset-' + $index + '.cs')), $source)
    Assert-True (Test-Compile $source ('preset-' + $index)) ('Preset compiles: ' + $preset.title + '; ' + $script:compileLog)
}

$templateParameters = @{
    LocalizationSupport = @('RegressionMod','regression.package')
    ApplyBuffIconImage = @('RegressionMod','regression.harmony','RegressionMod','AuditBuff','AuditIcon','Positive')
    CustomStageWithWave = @('RegressionMod','regression.harmony','AuditMap','900001','Resource/InvitationMap/bg.png','Resource/InvitationMap/floor.png','Resource/InvitationMap/bgm.wav','1')
    CustomStoryLine = @('RegressionMod','regression.harmony','RegressionMod','AuditStory','Resource/StoryIcons/icon.png','0,0')
    ExternalResourceRegistry = @('RegressionMod','regression.harmony','RegressionMod')
}
$soundBlock = Invoke-Static 'LORModingBase.DLLEditor.CodeBlockDataManagement' 'GetBaseBlockFromTargetPathOrTitle' @('GLOBAL_ACTIONS/ACTION_PLAY_EFFECT_SOUND')
$soundBlock = $soundBlock.Copy()
$soundBlock.inputtedParameterList[0] = 'Sounds/test with spaces.wav'
$soundBlock.inputtedParameterList[1] = '1f'
$soundSource = Invoke-Static 'LORModingBase.DLLEditor.CodeBlockGenerator' 'GenerateSource' @([LORModingBase.DLLEditor.CodeBlock[]]@($soundBlock), 'AudioRegression')
$soundBody = $soundSource.Substring($soundSource.IndexOf('{') + 1)
$soundSource = $soundSource.Substring(0,$soundSource.IndexOf('{')+1) + ' public class PassiveAbility_audio : PassiveAbilityBase { public override void OnRoundStart() {' + $soundBody.Substring(0,$soundBody.LastIndexOf('}')) + '} } }'
Assert-True (Test-Compile $soundSource 'async-sound') ('Asynchronous sound block compiles: ' + $script:compileLog)
Assert-True ($soundSource -notmatch 'while\s*\(true\)' -and $soundSource.Contains('.completed +=')) 'Sound loading does not busy-wait on the Unity main thread'
$imageBlock = (Invoke-Static 'LORModingBase.DLLEditor.CodeBlockDataManagement' 'GetBaseBlockFromTargetPathOrTitle' @('BASE_DICE_ATTACK_EFFECT/BASE_DICE_ATTACK_EFFECT_FROM_IMAGE')).Copy()
$imageBlock.inputtedParameterList[0] = 'regression'
$imageBlock.inputtedParameterList[1] = 'ArtWork/dice.png'
$imageSource = Invoke-Static 'LORModingBase.DLLEditor.CodeBlockGenerator' 'GenerateSource' @([LORModingBase.DLLEditor.CodeBlock[]]@($imageBlock), 'ImageRegression')
Assert-True (Test-Compile $imageSource 'dice-image') ('Portable dice image effect compiles: ' + $script:compileLog)
$appDirectory = [IO.Path]::GetDirectoryName($ApplicationPath)
foreach ($template in Get-ChildItem -LiteralPath (Join-Path $appDirectory 'autoGenerateCodeBlock') -Filter '*.txt') {
    $source = [IO.File]::ReadAllText($template.FullName)
    $values = $templateParameters[$template.BaseName]
    for ($i = 0; $i -lt $values.Count; $i++) { $source = $source.Replace('{{' + $i + '}}', $values[$i]) }
    Assert-True (Test-Compile $source $template.BaseName) ('One-click template compiles: ' + $template.BaseName + '; ' + $script:compileLog)
}

}
if ($OnlyHookCompilation) {
    $config = Get-Static 'LORModingBase.DM.Config' 'config'
    $config.LORFolderPath = $GameRoot
    $config.DLLCompilerPath = Invoke-Static 'LORModingBase.DM.Dependencies' 'FindCompiler' @('')
    Invoke-Static 'LORModingBase.DM.LocalizeCore' 'LoadAllDatas' | Out-Null
    Invoke-Static 'LORModingBase.DLLEditor.CodeBlockDataManagement' 'LoadData' | Out-Null
    $dictionary = Get-Static 'LORModingBase.DLLEditor.CodeBlockDataManagement' 'loadedCodeBlocks'
    $compileRoot = [IO.Path]::Combine($OutputDirectory, 'hook-compilation')
    [IO.Directory]::CreateDirectory($compileRoot) | Out-Null
    Invoke-Static 'LORModingBase.DM.Config' 'CreateModFolderStructure' @($compileRoot) | Out-Null
    Set-Static 'LORModingBase.DM.Config' 'CurrentWorkingDirectory' $compileRoot
}
if (!$SkipHookCompilation) {
    $parents = @{BASE_PASSIVE_CODES='PassiveAbilityBase';BASE_UNIT_BUFF_CODES='BattleUnitBuf';BASE_CARD_ABILITY_CODES='DiceCardAbilityBase';BASE_CARD_ABILITY_SELF_CODES='DiceCardSelfAbilityBase'}
    $checked = 0
    foreach ($directory in $parents.Keys) {
        foreach ($block in $dictionary[$directory].Values) {
            if ($block.codes -notmatch '\boverride\b') { continue }
            $code = $block.codes.Replace('{{children}}', '')
            for ($i = 0; $i -lt $block.inputtedParameterList.Count; $i++) { $code = $code.Replace('{{' + $i + '}}', $block.inputtedParameterList[$i]) }
            $source = 'using System; using System.Collections.Generic; using LOR_DiceSystem; using UnityEngine; public class Hook : ' + $parents[$directory] + ' {' + $code + '}'
            Test-Compile $source ('hook-' + $checked) | Out-Null
            $unexpected = @([regex]::Matches($script:compileLog, 'error (CS\d+)') | Where-Object {$_.Groups[1].Value -ne 'CS0161'})
            Assert-True ($unexpected.Count -eq 0) ('Current API signature: ' + $block.title + '; ' + $script:compileLog)
            $checked++
        }
    }
    Write-Output ('Checked override fragments: ' + $checked)
}
Write-Output ('PASS COUNT: ' + $script:passed)
Write-Output ('Artifacts: ' + $OutputDirectory)
