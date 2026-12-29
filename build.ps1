param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
 $fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
 $refs=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object {"/r:$fw\WPF\$_.dll"}
 $refs+=@('/r:System.Xaml.dll','/r:System.Runtime.Serialization.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
 $opts=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/win32icon:Resources/icon.ico','/win32manifest:app.manifest')
 $src=@('Display.cs','Model.cs','Shell.cs','Home.cs','Editor.cs','Settings.cs')
 if($Test){ & "$fw\csc.exe" @opts @refs /define:TEST /main:LightSteps.Check /out:Check.exe @src Check.cs }
 else{ & "$fw\csc.exe" @opts @refs /target:winexe /out:LightSteps.exe @src }
 if($LASTEXITCODE){throw 'Compilation failed'}
}finally{Pop-Location}

