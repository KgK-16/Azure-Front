param([string]$Kit="$PSScriptRoot/../../Logs/SP2Kit")
$ErrorActionPreference="Stop"
if(Get-Process 'SimplePlanes 2' -ErrorAction SilentlyContinue){throw 'Close SP2 first'}
$root="$env:USERPROFILE/AppData/LocalLow/Jundroo/SimplePlanes 2"
$path="$root/Mods/Recorder.sp2-mod"
$settings="$root/AppSettings.xml"
$xml=[IO.File]::ReadAllText($settings)
$entry='<EnabledMod name="SP2 Flight Recorder" version="2.0" lastUpdated="2026-12-27T00:00:00Z" path="'+$path.Replace('/','\').ToLowerInvariant()+'"/>'
$backup=New-Item -ItemType Directory -Force "$Kit/Install-$(Get-Date -Format yyyyMMdd-HHmmssfff)"
Copy-Item $settings $backup.FullName
if(Test-Path $path){
    if(!$xml.Contains('name="SP2 Flight Recorder"')){throw "Unknown mod at $path"}
    Copy-Item $path $backup.FullName
}
if(!$xml.Contains('modSupportEnabled="true"')){throw "Mod support is disabled"}
if($xml.Contains('<EnabledMods />')){$xml=$xml.Replace('<EnabledMods />',"<EnabledMods>$entry</EnabledMods>")}
elseif($xml.Contains('</EnabledMods>')){
    $xml=$xml -replace '<EnabledMod name="SP2 Flight Recorder"[^>]*/>',''
    $xml=$xml.Replace('</EnabledMods>',"$entry</EnabledMods>")
}else{throw 'Unrecognized settings'}
[void]([xml]$xml)
Copy-Item "$Kit/Recorder.sp2-mod" $path
[IO.File]::WriteAllText($settings,$xml)
Write-Output $backup.FullName
