param(
    [string]$GameRoot='G:\SteamLibrary\steamapps\common\Library Of Ruina',
    [string]$ModRoot='G:\SteamLibrary\steamapps\common\Library Of Ruina\LibraryOfRuina_Data\Mods\codex测试模组',
    [string]$OutputDirectory=(Join-Path $PSScriptRoot '..\outputs\regression\localization-20261129')
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=New-Object Text.UTF8Encoding($false)
$managed=Join-Path $GameRoot 'LibraryOfRuina_Data\Managed'
$fixtureDirectory=[IO.Path]::Combine([IO.Path]::GetFullPath($OutputDirectory),'publicized-reference')
[IO.Directory]::CreateDirectory($fixtureDirectory)|Out-Null
# BaseMod accesses private game fields under Unity/Mono. Match that access in this
# isolated CLR test by publicizing a copy; the installed game DLL is never written.
Add-Type -Path (Join-Path $PSScriptRoot '..\LORModingBase\packages\Fody.6.9.3\tasks\net472\Mono.Cecil.dll')
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new();$resolver.AddSearchDirectory($managed)
$readerParameters=[Mono.Cecil.ReaderParameters]::new();$readerParameters.AssemblyResolver=$resolver
$module=[Mono.Cecil.ModuleDefinition]::ReadModule((Join-Path $managed 'Assembly-CSharp.dll'),$readerParameters)
function Enable-TestAccess($types) {
    foreach($type in $types) {
        if($type.FullName -in @('BattleCardDescXmlList','PassiveDescXmlList','CharactersNameXmlList','StageNameXmlList',
            'BookDescXmlList','BookXmlList','TextDataModel','Mod.ModContent','Mod.ModContentManager')) {
            foreach($field in $type.Fields){$field.IsPublic=$true}
        }
        Enable-TestAccess $type.NestedTypes
    }
}
Enable-TestAccess $module.Types
$reference=[IO.Path]::Combine($fixtureDirectory,'Assembly-CSharp.dll')
$module.Write($reference);$module.Dispose()
$game=[Reflection.Assembly]::LoadFrom($reference)
$unity=Join-Path $managed 'UnityEngine.CoreModule.dll'
[Reflection.Assembly]::LoadFrom($unity)|Out-Null
$baseMod=Join-Path (Split-Path (Split-Path (Split-Path $GameRoot))) 'steamapps\workshop\content\1256670\2603522001\Assemblies\BaseMod.dll'
Add-Type -ReferencedAssemblies $game.Location,$unity,([Xml.Serialization.XmlSerializer].Assembly.Location) -Path (Join-Path $PSScriptRoot 'fixtures\CodexReception\LocalizationLoaderHarness.cs')
$expected=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'fixtures\CodexReception\Localization.json'))|ConvertFrom-Json
[LocalizationLoaderHarness]::Initialize($ModRoot,$baseMod)
$passed=0;$observations=@()
foreach($language in @('cn','en','cn','jp')) {
    try {$actual=[LocalizationLoaderHarness]::Load($language)} catch {Write-Output $_.Exception.ToString();throw}
    $text=if($language -eq 'jp'){$expected.en}else{$expected.$language}
    $fields=@{core=$text.core;guestCore=$text.guestCore;stage=$text.stage;guest=$text.guest;dropBook=$text.dropBook;language=$language;'other.mod'='Other mod unchanged'}
    for($i=0;$i -lt 3;$i++){$fields['card.'+(930101+$i)]=$text.cards[$i];$fields['passive.'+(930601+$i)]=$text.passives[$i].name;$fields['description.'+(930601+$i)]=$text.passives[$i].description}
    foreach($name in $fields.Keys) {
        if($actual[$name] -cne $fields[$name]){throw ('FAIL: '+$language+' '+$name+' expected='+$fields[$name]+' actual='+$actual[$name])}
        $passed++;Write-Output ('PASS: Real BaseMod loader '+$language+' '+$name+' = '+$actual[$name])
    }
    $observations+=@{requestedLanguage=$language;rendered=$actual}
}
[IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($OutputDirectory))|Out-Null
[IO.File]::WriteAllText([IO.Path]::Combine([IO.Path]::GetFullPath($OutputDirectory),'locale-load-results.json'),($observations|ConvertTo-Json -Depth 6),(New-Object Text.UTF8Encoding($false)))
Write-Output ('PASS COUNT: '+$passed)
