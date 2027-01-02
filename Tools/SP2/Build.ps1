param([string]$Game="C:/Program Files (x86)/Steam/steamapps/common/SimplePlanes 2",
[string]$Editor="C:/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor",
[string]$Kit="$PSScriptRoot/../../Logs/SP2Kit")
$ErrorActionPreference="Stop"
$managed="$Game/SimplePlanes 2_Data/Managed"
$mono="$Editor/Data/MonoBleedingEdge"
New-Item -ItemType Directory -Force "$Kit/Assets/Editor","$Kit/ProjectSettings" | Out-Null
Copy-Item "$PSScriptRoot/Bundle.cs" "$Kit/Assets/Editor/"
$probe=Get-Content "$PSScriptRoot/../../Assets/AzureFront/Diagnostics/PairedProbe.cs" -Raw
$card=$probe.Substring($probe.IndexOf('using UnityEngine;')).Split([string[]]@('namespace AzureFront.Lab'),[StringSplitOptions]::None)[0]
Set-Content "$Kit/Card.cs" $card -Encoding UTF8
Push-Location $Kit
try {
    $refs=Get-ChildItem "$managed/*.dll" | ForEach-Object { "/r:$($_.FullName)" }
    foreach($name in 'Pack','Recorder') {
        $mode=if($name -eq 'Pack'){'exe'}else{'library'}
        $extra=@()
        if($name -eq 'Recorder'){ $extra+=@('Card.cs',"$PSScriptRoot/Profile.cs","$PSScriptRoot/GeometryExport.cs") }
        & "$mono/bin/mono.exe" "$mono/lib/mono/4.5/csc.exe" /nologo /noconfig /nostdlib /target:$mode "/out:$name.$(if($mode -eq 'exe'){'exe'}else{'dll'})" @refs @extra "$PSScriptRoot/$name.cs"
        if($LASTEXITCODE){throw 'Compile failed'}
    }
    $env:MONO_PATH=$managed
    & "$mono/bin/mono.exe" Pack.exe Recorder.dll
    if($LASTEXITCODE){throw 'Pack failed'}
    $env:MONO_PATH=$null
    $process=Start-Process "$Editor/Unity.exe" -WindowStyle Hidden -ArgumentList "-batchmode -quit -projectPath `"$pwd`" -executeMethod Bundle.Build -logFile `"$pwd/Bundle.log`"" -Wait -PassThru
    if($process.ExitCode){throw 'Check Bundle.log'}
    $env:MONO_PATH=$managed
    & "$mono/bin/mono.exe" Pack.exe Output/recorder Recorder.sp2-mod
    if($LASTEXITCODE){throw 'Header failed'}
} finally { $env:MONO_PATH=$null; Pop-Location }
