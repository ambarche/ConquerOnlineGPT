param([Parameter(Mandatory=$true)][string]$Root)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices;public static class CCEPrefsNative { [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result); [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h); [DllImport("user32.dll")] public static extern int GetDlgCtrlID(IntPtr h); }'
$r=(Resolve-Path -LiteralPath $Root).Path
$prefs="$r\launcher-preferences.txt"
$scope=[Windows.Automation.TreeScope]::Descendants
function Open-Launcher {
 $boot=Start-Process "$r\Start Classic Evolution.exe" -PassThru
 if(!$boot.WaitForExit(15000)){throw "Bootstrap timed out"}
 if($boot.ExitCode -ne 0){throw "Bootstrap GUI failed $($boot.ExitCode)"}
 $matches=@(Get-Process | Where-Object {$_.Path -eq "$r\Classic Evolution Launcher.exe"})
 if($matches.Count -ne 1){throw "Expected one verified launcher process"}
 $script:p=$matches[0]
 for($i=0;$i -lt 50;$i++){$p.Refresh();if($p.MainWindowHandle -ne 0){break};Start-Sleep -Milliseconds 200}
 if($p.MainWindowHandle -eq 0){throw 'No launcher window'}
 $script:w=[Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
 Start-Sleep -Milliseconds 1500
}
function Close-Launcher {if($script:p -and !$script:p.HasExited){$null=$script:p.CloseMainWindow();if(!$script:p.WaitForExit(5000)){throw 'Launcher failed to close'}}}
function Find-Control([string]$name){$cond=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty,$name);$a=$w.FindFirst($scope,$cond);if(!$a){throw "Missing control $name"};return $a}
function Msg([IntPtr]$h,[uint32]$m,[IntPtr]$wparam,[IntPtr]$lparam){$v=[IntPtr]::Zero;$rc=[CCEPrefsNative]::SendMessageTimeout($h,$m,$wparam,$lparam,2,5000,[ref]$v);if($rc -eq [IntPtr]::Zero){throw "Message failed $m"};return $v.ToInt64()}
function Click-Control([string]$name){$a=Find-Control $name;$null=Msg ([IntPtr]$a.Current.NativeWindowHandle) 0xF5 ([IntPtr]::Zero) ([IntPtr]::Zero);Start-Sleep -Milliseconds 150}
function Find-Realm {
 foreach($a in $w.FindAll($scope,[Windows.Automation.Condition]::TrueCondition)){if($a.Current.ClassName -like 'WindowsForms10.COMBOBOX*' -and $a.Current.IsEnabled){return $a}}
 throw 'No realm combo'
}
function Set-Realm([int]$index){$a=Find-Realm;$h=[IntPtr]$a.Current.NativeWindowHandle;$null=Msg $h 0x14E ([IntPtr]$index) ([IntPtr]::Zero);$id=[CCEPrefsNative]::GetDlgCtrlID($h);$null=Msg ([CCEPrefsNative]::GetParent($h)) 0x111 ([IntPtr](65536+($id -band 65535))) $h;Start-Sleep -Milliseconds 150}
function Assert-Prefs([string]$keep,[string]$realm,[string]$auto){$actual=([IO.File]::ReadAllLines($prefs) -join '|');$expected="format=1|keepOpen=$keep|realm=$realm|autoStatus=$auto";if($actual -ne $expected){throw "Preference mismatch $actual expected $expected"}}
function Assert-Ui([int]$realm){
 $b=Find-Realm
 $v=Msg ([IntPtr]$b.Current.NativeWindowHandle) 0x147 ([IntPtr]::Zero) ([IntPtr]::Zero)
 if($v -ne $realm){throw "UI realm mismatch $v expected $realm"}
 if((Find-Control 'Play').Current.IsEnabled){throw 'Fixture Play must remain disabled'}
}
try{
 Open-Launcher;Assert-Ui 0
 $null=Find-Control 'Test fixture only | Game launch disabled'
 Click-Control 'Reset preferences';Assert-Prefs 0 local 0
 Click-Control 'Keep launcher open after Play';Click-Control 'Check server status on startup';Assert-Prefs 1 local 1
 Click-Control 'Check server status'
 $labels=$w.FindAll($scope,[Windows.Automation.Condition]::TrueCondition)|ForEach-Object {$_.Current.Name}
 if(!($labels|Where-Object {$_ -like '*127.0.0.1*9959:*9960:*5816:*'})){throw 'Local status missing'}
 'GUI_SETTINGS_AND_STATUS PASS'
 Close-Launcher;Open-Launcher;Assert-Ui 0;Assert-Prefs 1 local 1
 $labels=$w.FindAll($scope,[Windows.Automation.Condition]::TrueCondition)|ForEach-Object {$_.Current.Name}
 if(!($labels|Where-Object {$_ -like '*127.0.0.1*9959:*9960:*5816:*'})){throw 'Automatic status missing'}
 Click-Control 'Keep launcher open after Play';Assert-Prefs 0 local 1
 Click-Control 'Keep launcher open after Play';Assert-Prefs 1 local 1
 'GUI_RESTART_AND_AUTO_STATUS PASS'
 Click-Control 'Reset preferences';Assert-Prefs 0 local 0
 if(Test-Path "$r\client-process.txt"){throw 'Unexpected client process marker'}
 'INTEGRATED_GUI PASS'
}finally{Close-Launcher}
