param(
    [string]$GameRoot='G:\SteamLibrary\steamapps\common\Library Of Ruina',
    [string]$OutputDirectory=(Join-Path $PSScriptRoot '..\outputs\game-api')
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=New-Object Text.UTF8Encoding($false)
$assembly=Join-Path $GameRoot 'LibraryOfRuina_Data\Managed\Assembly-CSharp.dll'
Add-Type -Path (Join-Path $PSScriptRoot 'GameApiInspector.cs') -ReferencedAssemblies 'System.Core.dll'
$catalog=[GameApiInspector]::Read($assembly)
$texts=@{}
$textRoot=Join-Path $GameRoot 'LibraryOfRuina_Data\Managed\BaseMod\Localize\cn\EffectTexts'
if(Test-Path -LiteralPath $textRoot){
    foreach($file in Get-ChildItem -LiteralPath $textRoot -Recurse -File){
        if($file.Extension -notin '.xml','.txt'){continue}
        [xml]$document=[IO.File]::ReadAllText($file.FullName)
        foreach($node in $document.SelectNodes('//BattleEffectText')){$texts[$node.GetAttribute('ID')]=@([string]$node.Name,[string]$node.Desc)}
    }
}
foreach($buff in $catalog.Buffs){
    $id=if($texts.ContainsKey($buff.TextId)){$buff.TextId}elseif($texts.ContainsKey($buff.Keyword)){$buff.Keyword}else{''}
    if($id){$buff.ChineseName=[regex]::Replace($texts[$id][0],'<[^>]+>','');$buff.Description=$texts[$id][1]}
    else{$buff.ChineseName='原版特殊状态（'+$buff.Name+'）';$buff.Description='未能从静态关键词读取中文文本，可能由原版脚本动态提供。'}
}
[IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($OutputDirectory))|Out-Null
$path=Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) 'GameApi.json'
[IO.File]::WriteAllText($path,($catalog|ConvertTo-Json -Depth 12),(New-Object Text.UTF8Encoding($false)))
$catalog.Bases|ForEach-Object{Write-Output ($_.Name+': '+$_.Members.Count+' virtual members')}
Write-Output ('KeywordBuf: '+$catalog.Keywords.Count+'; original buff classes: '+$catalog.Buffs.Count)
Write-Output ('Catalog: '+$path)
