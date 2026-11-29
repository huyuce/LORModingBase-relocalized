param([string]$TemplatePath=(Join-Path $PSScriptRoot '..\LORModingBase\LORModingBase\ResourceWorkShop\autoGenerateCodeBlock\CustomStageWithWave.txt'))
$ErrorActionPreference='Stop'
$template=[IO.File]::ReadAllText([IO.Path]::GetFullPath($TemplatePath))
$start=$template.IndexOf('    public class GeneratedMapBgmPlayer')
$end=$template.IndexOf('    public class GeneratedStageMapInfo',$start)
if($start -lt 0 -or $end -lt 0) {throw 'Map audio class was not found in the actual template.'}
$audioClass=$template.Substring($start,$end-$start)
$stubs=@'
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
namespace UnityEngine {
 public class MonoBehaviour {
  public bool isActiveAndEnabled;
  public int starts;
  public IEnumerator routine;
  public object StartCoroutine(IEnumerator value) {
   if(!isActiveAndEnabled) throw new InvalidOperationException("Cannot start coroutine on inactive object");
   starts++; routine=value; return null;
  }
 }
 public class AudioClip {public string name;}
 public enum AudioType {UNKNOWN,WAV,OGGVORBIS,MPEG}
}
namespace UnityEngine.Networking {
 public class DownloadHandler {public bool isDone=true;}
 public class UnityWebRequest:IDisposable {
  public bool isNetworkError,isHttpError;
  public DownloadHandler downloadHandler=new DownloadHandler();
  public object SendWebRequest(){return null;}
  public void Dispose(){}
 }
 public static class UnityWebRequestMultimedia {
  public static string LastUri;
  public static UnityWebRequest GetAudioClip(string uri,AudioType type){LastUri=uri;return new UnityWebRequest();}
 }
 public static class DownloadHandlerAudioClip {public static AudioClip GetContent(UnityWebRequest r){return new AudioClip();}}
}
public class MapManager { public AudioClip[] mapBgm; public bool isActiveAndEnabled; }
public static class CustomInvitationMapPreset {public static void ApplyEnemyTheme(MapManager map){}}
'@
Add-Type -TypeDefinition ($stubs+$audioClass) -Language CSharp
$path=Join-Path ([IO.Path]::GetTempPath()) ('map bgm '+[Guid]::NewGuid().ToString('N')+'.wav')
[IO.File]::WriteAllBytes($path,[byte[]]@(1))
try {
    $player=New-Object GeneratedMapBgmPlayer
    $paths=[Collections.Generic.List[string]]::new();$paths.Add($path)
    $player.LoadAudioFiles($paths)
    if($player.starts -ne 0){throw 'Inactive map started a coroutine.'}
    Write-Output 'PASS: Inactive map queues audio without starting a coroutine'
    $player.isActiveAndEnabled=$true
    $player.OnEnable()
    if($player.starts -ne 1){throw 'Audio did not start when the map became active.'}
    Write-Output 'PASS: Activating map starts the pending audio exactly once'
    $player.OnEnable()
    if($player.starts -ne 1){throw 'Map reactivation duplicated the pending load.'}
    Write-Output 'PASS: Reactivation does not duplicate the audio coroutine'
    $player.SetMapBgm([IO.Path]::GetFileName($path))
    while($player.routine.MoveNext()){}
    if(!$player.mapBgm[0] -or $player.mapBgm[0].name -ne [IO.Path]::GetFileName($path)) {throw 'Decoded audio was not assigned.'}
    Write-Output 'PASS: Asynchronous completion assigns all map BGM slots'
    if([UnityEngine.Networking.UnityWebRequestMultimedia]::LastUri -notmatch '%20') {throw 'Local-file URI was not escaped.'}
    Write-Output 'PASS: Audio requests escape spaces in local-file URIs'
} finally {Remove-Item -LiteralPath $path}
