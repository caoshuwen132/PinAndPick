param([string]$Managed='E:/SteamLibrary/steamapps/common/OxygenNotIncluded/OxygenNotIncluded_Data/Managed',[switch]$Install)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$refs='mscorlib','System','System.Core','netstandard','Assembly-CSharp','Assembly-CSharp-firstpass','0Harmony','UnityEngine','UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.InputLegacyModule' | ForEach-Object {"/reference:$Managed/$_.dll"}
& "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /noconfig /nostdlib /target:library /optimize+ /out:PinHover.dll $refs PinHover.cs
if($LASTEXITCODE){throw 'Compilation failed'}
if($Install){
 $path=Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Klei/OxygenNotIncluded/mods/Local/PinHover'
 New-Item -ItemType Directory -Force -Path $path | Out-Null
 Copy-Item PinHover.dll,mod.yaml,mod_info.yaml -Destination $path
 Get-ChildItem $path
}
